using DatabaseFeeder.Backend.Generation;
using DatabaseFeeder.Backend.Model;

namespace DatabaseFeeder.Backend.Execution;

/// <summary>Runs one generation or emptying at a time in the background and keeps the latest runs in memory for progress polling.</summary>
internal sealed class RunCoordinator(FeederModel model)
{
    private const int MaxRunsKept = 20;

    private readonly Lock runsLock = new();
    private readonly Dictionary<Guid, Run> runs = [];
    private Task activeTask = Task.CompletedTask;

    /// <summary>Starts the run in the background, or returns null when another run is still active.</summary>
    public RunSnapshot Start(RunRequest request)
    {
        var emptying = request.Mode == RunMode.Empty;
        var plan = emptying ? [] : GenerationPlanner.CreatePlan(model, request);
        var tablesToEmpty = emptying || request.EmptyTablesFirst
            ? request.Tables.Select(table => model.GetEntity(table.Entity)).ToArray()
            : [];

        var snapshot = new RunSnapshot(Guid.NewGuid(), request.Mode, DateTimeOffset.UtcNow)
        {
            Phase = tablesToEmpty.Length > 0 ? RunPhase.Deleting : RunPhase.Inserting,
            TotalRows = plan.Sum(table => (long)table.RowCount)
        };
        var run = new Run { Snapshot = snapshot };

        lock (runsLock)
        {
            if (!activeTask.IsCompleted)
                return null;

            if (runs.Count >= MaxRunsKept)
                runs.Remove(runs.Values.MinBy(old => old.Snapshot.StartedAt).Snapshot.Id);

            runs.Add(snapshot.Id, run);
            activeTask = Task.Run(() => ExecuteAsync(run, model.ConnectionStringFor(request.Database), tablesToEmpty, plan));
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

    private static async Task ExecuteAsync(Run run, string connectionString, IReadOnlyList<EntityMetadata> tablesToEmpty, IReadOnlyList<PlannedTable> plan)
    {
        var token = run.Cancellation.Token;

        try
        {
            run.Snapshot = run.Snapshot with { Status = RunStatus.Running };

            if (tablesToEmpty.Count > 0)
                await SqlTableCleaner.DeleteAllRowsAsync(connectionString, tablesToEmpty, ShowDeleteProgress, token);

            if (plan.Count > 0)
            {
                run.Snapshot = run.Snapshot with { Phase = RunPhase.Inserting, CurrentTable = null };
                await SqlBulkWriter.WriteAsync(connectionString, plan, AddRowsWritten, token);
            }

            Complete(RunStatus.Completed);
        }
        // SqlClient reports a cancelled command as a SqlException or an OperationCanceledException depending on timing.
        catch (Exception) when (token.IsCancellationRequested)
        {
            Complete(RunStatus.Cancelled);
        }
        catch (Exception exception)
        {
            Complete(RunStatus.Failed, exception.Message);
        }

        void ShowDeleteProgress(DeleteProgress progress) => run.Snapshot = run.Snapshot with
        {
            CurrentTable = progress.Table,
            RowsDeleted = progress.RowsDeleted,
            RowsToDelete = progress.RowsToDelete
        };

        void AddRowsWritten(int count) => run.Snapshot = run.Snapshot with { RowsInserted = run.Snapshot.RowsInserted + count };

        void Complete(RunStatus status, string error = null) =>
            run.Snapshot = run.Snapshot with { Status = status, Error = error, CurrentTable = null, FinishedAt = DateTimeOffset.UtcNow };
    }

    /// <summary>Only the background task replaces <see cref="Snapshot"/>: swapping an immutable record is atomic, so readers need no lock.</summary>
    private sealed class Run
    {
        public RunSnapshot Snapshot { get; set; }
        public CancellationTokenSource Cancellation { get; } = new();
    }
}
