using DatabaseFeeder.Backend.Model;
using System.Collections.ObjectModel;

namespace DatabaseFeeder.Backend.Generation;

/// <summary>The keys generated for one table before writing. Other columns are generated row by row while writing.</summary>
/// <param name="Entity">The entity whose table is filled</param>
/// <param name="PrimaryKeys">One key per row : length is the table's row count</param>
/// <param name="OwnerTable">Parent for which Min–Max rows range was set, or null</param>
/// <param name="OwnerRows">Index of the parent row : OwnerRows[3] = 1 means row n°3 belongs to row n°1 of OwnerTable</param>
internal sealed record TablePlan(
    EntityMetadata Entity,
    Guid[] PrimaryKeys,
    TablePlan OwnerTable = null,
    int[] OwnerRows = null)
{
    /// <summary>
    /// For each foreign key : the parent key of every row.
    /// Collections is empty until the planner adds them
    /// </summary>
    public IReadOnlyDictionary<string, Guid[]> ForeignKeys { get; init; } = ReadOnlyDictionary<string, Guid[]>.Empty;

    public int RowCount => PrimaryKeys.Length;
}
