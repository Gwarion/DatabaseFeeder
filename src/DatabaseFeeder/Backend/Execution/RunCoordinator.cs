using DatabaseFeeder.Backend.Enums;
using DatabaseFeeder.Backend.Generation;
using DatabaseFeeder.Backend.Generation.Requests;
using DatabaseFeeder.Backend.Model;

namespace DatabaseFeeder.Backend.Execution;

///<summary>Service that handles the run and can be polled for progress</summary>
internal sealed class RunCoordinator(FeederModel model)
{
    private readonly Lock _startLock = new();
    private CancellationTokenSource _cancellationToken = new();

    private RunProgress _progress;
    public RunProgress Current => _progress;

    public RunProgress Start(RunRequest request)
    {
        lock (_startLock)
        {
            if (_progress is { IsFinished: false })
                return null;

            _cancellationToken = new();

            _progress = new RunProgress
            {
                GenerateAfterEmptying = request.Mode is RunMode.Generate && request.EmptyTablesFirst,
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

    private async Task RunAsync(Func<Task> work, CancellationToken token)
    {
        try
        {
            await work();

            Complete(RunStatus.Completed);
        }
        catch (Exception) when (token.IsCancellationRequested) { Complete(RunStatus.Cancelled); }
        catch (Exception exception) { Complete(RunStatus.Failed, exception); }
    }

    private Task EmptyAsync(RunRequest request, CancellationToken token)
        => SqlTableCleaner.ExecuteDeleteAsync(model, request, OnDeleteProgress, token);

    /// <summary>Plans the whole run first (fails before touching the DB), then empties if asked and inserts</summary>
    private async Task FeedAsync(RunRequest request, CancellationToken token)
    {
        // Pre-load existing parent key if requested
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

    private void OnRowsWritten(int count)
        => _progress = _progress with { RowsInserted = _progress.RowsInserted + count };

    private void Complete(RunStatus status, Exception exception = null) => _progress = _progress with
    {
        Status = status,
        Error = exception?.Message,
        StackTrace = exception?.ToString(),
        CurrentTable = null
    };

    public void Cancel()
        => _cancellationToken.Cancel();

}
