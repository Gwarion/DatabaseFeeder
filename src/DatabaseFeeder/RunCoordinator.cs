using Microsoft.Extensions.Hosting;

namespace DatabaseFeeder;

public sealed record RunSnapshot(Guid Id, string Status, long RowsInserted, long TotalRows, string? Error, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt);

internal sealed class RunCoordinator(IFeederMetadata metadata, DatabaseCatalog catalog, SqlBulkWriter writer, IHostApplicationLifetime lifetime)
{
    private readonly object gate = new();
    private readonly Dictionary<Guid, RunState> runs = [];

    public RunSnapshot Start(RunRequest request)
    {
        var plan = GenerationPlan.Create(metadata.GetModel(), request);
        lock (gate)
        {
            if (runs.Values.Any(r => r.Snapshot.Status is "queued" or "running")) throw new InvalidOperationException("A run is already active. Wait for it to finish or cancel it.");
            // Bound retained history as well as generation memory.
            foreach (var old in runs.Values.OrderBy(r => r.Snapshot.StartedAt).Take(Math.Max(0, runs.Count - 19)).ToArray())
            {
                runs.Remove(old.Snapshot.Id);
                old.Cancellation.Dispose();
            }
            var id = Guid.NewGuid();
            var state = new RunState(new(id, "queued", 0, plan.Sum(p => p.RowCount), null, DateTimeOffset.UtcNow, null), CancellationTokenSource.CreateLinkedTokenSource(lifetime.ApplicationStopping));
            runs.Add(id, state);
            _ = Task.Run(() => ExecuteAsync(state, request.Database, plan));
            return state.Snapshot;
        }
    }

    public RunSnapshot? Find(Guid id) { lock (gate) return runs.GetValueOrDefault(id)?.Snapshot; }
    public bool Cancel(Guid id)
    {
        lock (gate)
        {
            if (!runs.TryGetValue(id, out var state)) return false;
            state.Cancellation.Cancel();
            return true;
        }
    }

    private async Task ExecuteAsync(RunState state, string database, IReadOnlyList<PlannedTable> plan)
    {
        try
        {
            Update(state, s => s with { Status = "running" });
            var available = await catalog.GetDatabasesAsync(state.Cancellation.Token);
            if (!available.Contains(database, StringComparer.Ordinal)) throw new ArgumentException("The selected database is not an accessible, writable user database.");
            await writer.WriteAsync(state.Snapshot.Id, database, plan, count => Update(state, s => s with { RowsInserted = s.RowsInserted + count }), state.Cancellation.Token);
            Update(state, s => s with { Status = "completed", FinishedAt = DateTimeOffset.UtcNow });
        }
        catch (OperationCanceledException) { Update(state, s => s with { Status = "cancelled", FinishedAt = DateTimeOffset.UtcNow }); }
        catch (Exception ex) { Update(state, s => s with { Status = "failed", Error = ex.Message, FinishedAt = DateTimeOffset.UtcNow }); }
    }

    private void Update(RunState state, Func<RunSnapshot, RunSnapshot> update) { lock (gate) state.Snapshot = update(state.Snapshot); }
    private sealed class RunState(RunSnapshot snapshot, CancellationTokenSource cancellation)
    {
        public RunSnapshot Snapshot { get; set; } = snapshot;
        public CancellationTokenSource Cancellation { get; } = cancellation;
    }
}
