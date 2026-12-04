using DatabaseFeeder.Backend.Generation;
using DatabaseFeeder.Backend.Model;

namespace DatabaseFeeder.Backend.Execution;

/// <summary>Runs one generation at a time in the background and keeps the latest runs in memory for progress polling.</summary>
internal sealed class RunCoordinator(FeederModel model)
{
    private const int MaxRunsKept = 20;

    private readonly Lock runsLock = new();
    private readonly Dictionary<Guid, Run> runs = [];
    private Task activeTask = Task.CompletedTask;

    /// <summary>Starts the run in the background, or returns null when another run is still active.</summary>
    public RunSnapshot Start(RunRequest request)
    {
        var plan = GenerationPlanner.CreatePlan(model, request);
        var snapshot = new RunSnapshot(Guid.NewGuid(), RunStatus.Queued, 0, plan.Sum(table => (long)table.RowCount), null, DateTimeOffset.UtcNow, null);
        var run = new Run { Snapshot = snapshot };

        lock (runsLock)
        {
            if (!activeTask.IsCompleted)
                return null;

            if (runs.Count >= MaxRunsKept)
                runs.Remove(runs.Values.MinBy(old => old.Snapshot.StartedAt).Snapshot.Id);

            runs.Add(snapshot.Id, run);
            activeTask = Task.Run(() => ExecuteAsync(run, model.ConnectionStringFor(request.Database), plan, request.EmptyTablesFirst));
        }

        return snapshot;
    }

    public RunSnapshot Find(Guid id)
    {
        lock (runsLock)
            return runs.GetValueOrDefault(id)?.Snapshot;
    }

    public bool Cancel(Guid id)
    {
        lock (runsLock)
        {
            if (!runs.TryGetValue(id, out var run))
                return false;

            run.Cancellation.Cancel();
            return true;
        }
    }

    private static async Task ExecuteAsync(Run run, string connectionString, IReadOnlyList<PlannedTable> plan, bool emptyTablesFirst)
    {
        var token = run.Cancellation.Token;

        try
        {
            run.Snapshot = run.Snapshot with { Status = RunStatus.Running };

            if (emptyTablesFirst)
                await SqlBulkWriter.DeleteAllRowsAsync(connectionString, plan, token);

            await SqlBulkWriter.WriteAsync(connectionString, plan, AddRowsWritten, token);
            Complete(RunStatus.Completed);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            Complete(RunStatus.Cancelled);
        }
        catch (Exception exception)
        {
            Complete(RunStatus.Failed, exception.Message);
        }

        void AddRowsWritten(int count) => run.Snapshot = run.Snapshot with { RowsInserted = run.Snapshot.RowsInserted + count };

        void Complete(RunStatus status, string error = null) =>
            run.Snapshot = run.Snapshot with { Status = status, Error = error, FinishedAt = DateTimeOffset.UtcNow };
    }

    /// <summary>Only the background task replaces <see cref="Snapshot"/>: swapping an immutable record is atomic, so readers need no lock.</summary>
    private sealed class Run
    {
        public RunSnapshot Snapshot { get; set; }
        public CancellationTokenSource Cancellation { get; } = new();
    }
}
