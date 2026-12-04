using Microsoft.Extensions.Hosting;

namespace DatabaseFeeder;

internal sealed class RunCoordinator(IFeederMetadata metadata, DatabaseCatalog catalog, SqlBulkWriter writer, IHostApplicationLifetime lifetime) : IRunCoordinator, IHostedService
{
    private const int HistoryLimit = 20;
    private readonly object gate = new();
    private readonly Dictionary<Guid, RunState> runs = [];
    private Task activeTask = Task.CompletedTask;

    public RunSnapshot Start(RunRequest request)
    {
        lock (gate)
        {
            if (!activeTask.IsCompleted)
            {
                throw new RunAlreadyActiveException();
            }

            lifetime.ApplicationStopping.ThrowIfCancellationRequested();
            var id = Guid.NewGuid();
            var plan = GenerationPlan.Create(metadata.GetModel(), request, id, lifetime.ApplicationStopping);
            TrimHistory();
            var snapshot = new RunSnapshot(id, "queued", 0, plan.Sum(table => table.RowCount), null, DateTimeOffset.UtcNow, null);
            var state = new RunState(snapshot, CancellationTokenSource.CreateLinkedTokenSource(lifetime.ApplicationStopping));
            runs.Add(id, state);
            activeTask = Task.Run(() => ExecuteAsync(state, request.Database, plan));
            return snapshot;
        }
    }

    public RunSnapshot? Find(Guid id)
    {
        lock (gate)
        {
            return runs.GetValueOrDefault(id)?.Snapshot;
        }
    }

    public bool Cancel(Guid id)
    {
        lock (gate)
        {
            if (!runs.TryGetValue(id, out var state))
            {
                return false;
            }

            if (state.Snapshot.FinishedAt == null)
            {
                state.Cancellation.Cancel();
            }

            return true;
        }
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Task running;
        lock (gate)
        {
            running = activeTask;
        }
        await running.WaitAsync(cancellationToken);
    }

    private void TrimHistory()
    {
        foreach (var old in runs.Values.OrderBy(run => run.Snapshot.StartedAt).Take(Math.Max(0, runs.Count - HistoryLimit + 1)).ToArray())
        {
            runs.Remove(old.Snapshot.Id);
        }
    }

    private async Task ExecuteAsync(RunState state, string database, IReadOnlyList<PlannedTable> plan)
    {
        try
        {
            Update(state, snapshot => snapshot with { Status = "running" });
            var available = await catalog.GetDatabasesAsync(state.Cancellation.Token);
            if (!available.Contains(database, StringComparer.Ordinal))
            {
                throw new ArgumentException("The selected database is not an accessible, writable user database.");
            }

            await writer.WriteAsync(state.Snapshot.Id, database, plan,
                count => Update(state, snapshot => snapshot with { RowsInserted = snapshot.RowsInserted + count }), state.Cancellation.Token);
            Complete(state, "completed");
        }
        catch (OperationCanceledException) when (state.Cancellation.IsCancellationRequested)
        {
            Complete(state, "cancelled");
        }
        catch (Exception exception)
        {
            Complete(state, "failed", exception.Message);
        }
        finally
        {
            lock (gate)
            {
                state.Cancellation.Dispose();
            }
        }
    }

    private void Complete(RunState state, string status, string? error = null) =>
        Update(state, snapshot => snapshot with { Status = status, Error = error, FinishedAt = DateTimeOffset.UtcNow });

    private void Update(RunState state, Func<RunSnapshot, RunSnapshot> update)
    {
        lock (gate)
        {
            state.Snapshot = update(state.Snapshot);
        }
    }

}
