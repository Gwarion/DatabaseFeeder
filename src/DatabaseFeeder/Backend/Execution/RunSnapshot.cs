using DatabaseFeeder.Backend.Generation;

namespace DatabaseFeeder.Backend.Execution;

/// <summary>
/// A run's progress. Deletion and insertion are counted separately, so each phase can show its own honest percentage.
/// <see cref="RowsToDelete"/> is read from SQL Server's row counts when the delete starts.
/// </summary>
internal sealed record RunSnapshot(Guid Id, RunMode Mode, DateTimeOffset StartedAt)
{
    public RunStatus Status { get; init; } = RunStatus.Queued;
    public RunPhase Phase { get; init; }
    public string CurrentTable { get; init; }
    public long RowsDeleted { get; init; }
    public long RowsToDelete { get; init; }
    public long RowsInserted { get; init; }
    public long TotalRows { get; init; }
    public string Error { get; init; }
    public DateTimeOffset? FinishedAt { get; init; }
}
