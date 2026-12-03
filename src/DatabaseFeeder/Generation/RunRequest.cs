namespace DatabaseFeeder;

public sealed record RunRequest(string Database, List<TableRequest> Tables);
