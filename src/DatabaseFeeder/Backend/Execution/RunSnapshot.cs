using DatabaseFeeder.Backend.Generation;

namespace DatabaseFeeder.Backend.Execution;

/// <summary>
/// What the UI polls while a run works in the background. Deletion and insertion are counted separately,
/// so each phase can show its own honest percentage. <see cref="RowsToDelete"/> is read from SQL Server's row counts when the delete starts.
/// </summary>
internal sealed record RunSnapshot(RunMode Mode)
{
    public RunStatus Status { get; init; } = RunStatus.Queued;
    public RunPhase Phase { get; init; }
    public string CurrentTable { get; init; }
    public long RowsDeleted { get; init; }
    public long RowsToDelete { get; init; }
    public long RowsInserted { get; init; }
    public long TotalRows { get; init; }
    public string Error { get; init; }
    public bool IsFinished => Status is RunStatus.Completed or RunStatus.Cancelled or RunStatus.Failed;
}
