using DatabaseFeeder.Backend.Enums;

namespace DatabaseFeeder.Backend.Generation.Requests;

internal sealed record RunRequest(
    string Database,
    List<TableRequest> Tables,
    List<RelationshipRequest> Relationships,
    bool EmptyTablesFirst = false,
    RunMode Mode = RunMode.Generate)
{
    public bool Selects(string entity) => Tables.Any(table => table.Entity == entity);

    /// <summary>The applicable relationships whose parent rows are read from the database instead of generated.</summary>
    public IEnumerable<RelationshipRequest> ExistingParentLinks => Relationships
        .Where(relationship => relationship.Kind == RelationshipKind.Existing && relationship.AppliesTo(this));
}
