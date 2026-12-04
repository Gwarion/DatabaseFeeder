namespace DatabaseFeeder;
internal sealed record PlannedRelationship(string ForeignKey, string ParentEntity, IReadOnlyList<ChildRowMap> Path, long? RandomParentCount = null)
{
    public long GetParentRow(long row)
    {
        foreach (var mapping in Path) row = mapping.GetParentRow(row);
        return row;
    }
}
