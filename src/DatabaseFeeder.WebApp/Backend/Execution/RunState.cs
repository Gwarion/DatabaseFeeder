namespace DatabaseFeeder;

internal sealed class RunState(RunSnapshot snapshot, CancellationTokenSource cancellation)
{
    public RunSnapshot Snapshot { get; set; } = snapshot;
    public CancellationTokenSource Cancellation { get; } = cancellation;
}
