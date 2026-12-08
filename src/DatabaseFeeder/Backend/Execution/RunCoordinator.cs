using DatabaseFeeder.Backend.Generation;
using DatabaseFeeder.Backend.Model;

namespace DatabaseFeeder.Backend.Execution;

/// <summary>Runs one generation or emptying at a time in the background and keeps its progress for the UI to poll.</summary>
internal sealed class RunCoordinator(FeederModel model)
{
    private readonly Lock startLock = new();
    private RunSnapshot snapshot;
    private CancellationTokenSource cancellation = new();

    /// <summary>The latest run's progress, or null before the first run. Swapping an immutable record is atomic, so readers need no lock.</summary>
    public RunSnapshot Current => snapshot;

    /// <summary>Starts the run in the background, or returns null when the previous run is still going (a double click or a second tab).</summary>
    public RunSnapshot Start(RunRequest request)
    {
        var plan = request.Mode is RunMode.Empty
            ? []
            : GenerationPlanner.CreatePlan(model, request);

        var tablesToEmpty = request.Mode is RunMode.Empty || request.EmptyTablesFirst
            ? request.Tables.Select(table => model.GetEntity(table.Entity)).ToArray()
            : [];
        var connectionString = model.ConnectionStringFor(request.Database);

        lock (startLock)
        {
            if (snapshot is { IsFinished: false })
                return null;

            cancellation = new();
            snapshot = new RunSnapshot(request.Mode)
            {
                Phase = tablesToEmpty.Length > 0 ? RunPhase.Deleting : RunPhase.Inserting,
                TotalRows = plan.Sum(table => (long)table.RowCount)
            };
        }

        _ = Task.Run(() => ExecuteAsync(connectionString, tablesToEmpty, plan, cancellation.Token));
        return snapshot;
    }

    public void Cancel() => cancellation.Cancel();

    private async Task ExecuteAsync(string connectionString, IReadOnlyList<EntityMetadata> tablesToEmpty, IReadOnlyList<PlannedTable> plan, CancellationToken token)
    {
        try
        {
            snapshot = snapshot with { Status = RunStatus.Running };

            if (tablesToEmpty.Count > 0)
                await SqlTableCleaner.DeleteAllRowsAsync(connectionString, tablesToEmpty, ShowDeleteProgress, token);

            if (plan.Count > 0)
            {
                snapshot = snapshot with { Phase = RunPhase.Inserting, CurrentTable = null };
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

        void ShowDeleteProgress(DeleteProgress progress) => snapshot = snapshot with
        {
            CurrentTable = progress.Table,
            RowsDeleted = progress.RowsDeleted,
            RowsToDelete = progress.RowsToDelete
        };

        void AddRowsWritten(int count) => snapshot = snapshot with { RowsInserted = snapshot.RowsInserted + count };

        void Complete(RunStatus status, string error = null) =>
            snapshot = snapshot with { Status = status, Error = error, CurrentTable = null };
    }
}
