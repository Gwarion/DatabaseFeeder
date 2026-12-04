namespace DatabaseFeeder;

internal sealed record RunRequest(string Database, List<TableRequest> Tables, List<RelationshipRequest>? Relationships = null);
