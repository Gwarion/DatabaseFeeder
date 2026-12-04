namespace DatabaseFeeder.WebApp.Backend.Execution;

internal enum RunStatus
{
    Queued,
    Running,
    Completed,
    Cancelled,
    Failed
}
