namespace DatabaseFeeder;

public sealed record TableRequest(string Entity, long RowCount, ParentRequest? Parent = null);
