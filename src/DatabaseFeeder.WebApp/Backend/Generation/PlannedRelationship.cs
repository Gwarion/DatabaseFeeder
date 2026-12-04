namespace DatabaseFeeder;
internal sealed record PlannedRelationship(string ForeignKey, string ParentEntity, IReadOnlyList<ChildRowMap> Path)
{
    public long GetParentRow(long row)
    {
        foreach (var mapping in Path) row = mapping.GetParentRow(row);
        return row;
    }
}
