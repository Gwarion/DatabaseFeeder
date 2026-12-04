namespace DatabaseFeeder.WebApp.Backend.Execution;

internal sealed record RunSnapshot(Guid Id, RunStatus Status, long RowsInserted, long TotalRows, string Error, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt);
