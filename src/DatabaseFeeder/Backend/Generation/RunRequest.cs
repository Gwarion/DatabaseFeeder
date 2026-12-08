namespace DatabaseFeeder.Backend.Generation;

/// <param name="Mode">Generate inserts rows (after emptying the tables when <paramref name="EmptyTablesFirst"/> is set). Empty only deletes.</param>
internal sealed record RunRequest(
    string Database,
    List<TableRequest> Tables,
    List<RelationshipRequest> Relationships,
    bool EmptyTablesFirst = false,
    RunMode Mode = RunMode.Generate);

internal enum RunMode
{
    Generate,
    Empty
}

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
