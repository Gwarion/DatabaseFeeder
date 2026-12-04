namespace DatabaseFeeder;

internal sealed record RunSnapshot(Guid Id, string Status, long RowsInserted, long TotalRows, string? Error, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt);
