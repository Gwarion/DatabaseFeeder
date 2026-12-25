using DatabaseFeeder.Backend.Enums;

namespace DatabaseFeeder.Backend.Execution;

///<summary>Used to snapshot the current progress and returns it to the UI for the loader</summary>
internal sealed record RunProgress
{
    /// <summary>Generate run with Empty tables first : the UI shows "then generate" while deleting</summary>
    public bool GenerateAfterEmptying { get; init; }
    public RunStatus Status { get; init; } = RunStatus.Running;
    public RunPhase Phase { get; init; }
    public string CurrentTable { get; init; }
    public long RowsDeleted { get; init; }
    public long RowsToDelete { get; init; }
    public long RowsInserted { get; init; }
    public long RowsToInsert { get; init; }
    public string Error { get; init; }
    public string StackTrace { get; init; }

    public bool IsFinished => Status is RunStatus.Completed or RunStatus.Cancelled or RunStatus.Failed;
}
