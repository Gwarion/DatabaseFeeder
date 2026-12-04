namespace DatabaseFeeder;
internal sealed record PlannedTable(EntityMetadata Entity, TableRequest Request, long RowCount)
{
    public PlannedTable? QuantityParent { get; init; }
    public ChildRowMap? ParentRows { get; init; }
    public IReadOnlyList<PlannedRelationship> Relationships { get; init; } = [];
}
