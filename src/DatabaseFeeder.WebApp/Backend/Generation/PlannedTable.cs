using DatabaseFeeder.WebApp.Backend.Model;

namespace DatabaseFeeder.WebApp.Backend.Generation;

/// <summary>For a quantity child, ParentRows[row] is the row of <see cref="QuantityParent"/> that owns that row.</summary>
internal sealed record PlannedTable(
    EntityMetadata Entity,
    Guid[] PrimaryKeys,
    PlannedTable QuantityParent,
    int[] ParentRows,
    IReadOnlyList<PlannedForeignKey> ForeignKeys)
{
    public int RowCount => PrimaryKeys.Length;
}
