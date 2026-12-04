namespace DatabaseFeeder.Backend.Generation;

internal sealed record RunRequest(string Database, List<TableRequest> Tables, List<RelationshipRequest> Relationships, bool EmptyTablesFirst = false);

internal sealed record TableRequest(string Entity, int RowCount);

internal sealed record RelationshipRequest(
    string Entity,
    string ForeignKey,
    string ParentEntity,
    RelationshipKind Kind,
    int MinChildren = RelationshipRequest.DefaultChildren,
    int MaxChildren = RelationshipRequest.DefaultChildren)
{
    public const int DefaultChildren = 3;
}
