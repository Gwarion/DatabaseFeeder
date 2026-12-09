using DatabaseFeeder.Backend.Enums;
using DatabaseFeeder.Backend.Generation;
using DatabaseFeeder.Backend.Generation.Requests;
using DatabaseFeeder.Backend.Model;

namespace DatabaseFeeder.Backend.Execution;

///<summary>Runs one generation or emptying at a time in the background and keeps its progress for the UI to poll.</summary>
internal sealed class RunCoordinator(FeederModel model)
{
    private readonly Lock _startLock = new();

    private RunProgress _progress;
    public RunProgress Current => _progress;

    private CancellationTokenSource _cancellationToken = new();

    /// <summary>Starts the run in the background, or returns null when the previous run is still going (a double click or a second tab).</summary>
    public RunProgress Start(RunRequest request)
    {
        lock (_startLock)
        {
            if (_progress is { IsFinished: false })
                return null;

            _cancellationToken = new();

            _progress = new RunProgress(request.Mode)
            {
                Phase = request.Mode is RunMode.Empty || request.EmptyTablesFirst
                    ? RunPhase.Deleting
                    : RunPhase.Inserting
            };
        }

        var token = _cancellationToken.Token;

        _ = Task.Run(() => RunAsync(request.Mode is RunMode.Empty
            ? () => EmptyAsync(request, token)
            : () => FeedAsync(request, token),
            token));

        return _progress;
    }

    public void Cancel() => _cancellationToken.Cancel();

    private async Task RunAsync(Func<Task> work, CancellationToken token)
    {
        try
        {
            _progress = _progress with { Status = RunStatus.Running };

            await work();

            Complete(RunStatus.Completed);
        }
        catch (Exception) when (token.IsCancellationRequested) { Complete(RunStatus.Cancelled); }
        catch (Exception exception) { Complete(RunStatus.Failed, exception.Message); }
    }

    private Task EmptyAsync(RunRequest request, CancellationToken token)
        => SqlTableCleaner.DeleteAllRowsAsync(model, request, OnDeleteProgress, token);

    private async Task FeedAsync(RunRequest request, CancellationToken token)
    {
        var existingKeys = request.ExistingParentLinks.Any()
            ? await SqlExistingKeyReader.ReadAsync(model, request, token)
            : null;

        var plan = GenerationPlanner.CreatePlan(model, request, existingKeys);

        if (model.EnforceForeignKeys)
            GenerationPlanner.EnsureForeignKeysAreLinked(plan);

        _progress = _progress with { RowsToInsert = plan.Sum(table => (long)table.RowCount) };

        if (request.EmptyTablesFirst)
            await EmptyAsync(request, token);

        _progress = _progress with { Phase = RunPhase.Inserting, CurrentTable = null };

        await SqlTableWriter.WriteAsync(model, request, plan, OnRowsWritten, token);
    }

    private void OnDeleteProgress(DeleteProgress progress) => _progress = _progress with
    {
        CurrentTable = progress.Table,
        RowsDeleted = progress.RowsDeleted,
        RowsToDelete = progress.RowsToDelete
    };

    private void OnRowsWritten(int count) => _progress = _progress with
    {
        RowsInserted = _progress.RowsInserted + count
    };

    private void Complete(RunStatus status, string error = null)
        => _progress = _progress with { Status = status, Error = error, CurrentTable = null };
}
