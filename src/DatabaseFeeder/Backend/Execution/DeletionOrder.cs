using DatabaseFeeder.Backend.Model;

namespace DatabaseFeeder.Backend.Execution;

/// <param name="QualifiedName">[schema].[table], ready for SQL.</param>
/// <param name="Name">The table name shown in progress.</param>
/// <param name="IsSelfReferencing">True when a foreign key of the table points back at the same table.</param>
internal sealed record TableToEmpty(string QualifiedName, string Name, bool IsSelfReferencing);

internal static class DeletionOrder
{
    /// <summary>
    /// Orders the tables so that no table is emptied while another selected table still references it through an EF foreign key.
    /// Entities sharing one table (inheritance) are emptied once.
    /// A reference cycle (Users.DepartmentId ↔ Departments.HeadUserId) is broken on its optional side, else falls back to the selection order.
    /// </summary>
    public static IReadOnlyList<TableToEmpty> For(IReadOnlyList<EntityMetadata> entities)
    {
        var tableOf = entities.ToDictionary(entity => entity.Id, entity => (entity.Schema, entity.Table).ToQualifiedName());
        var entitiesByTable = entities.GroupBy(entity => tableOf[entity.Id]).ToDictionary(group => group.Key, group => group.ToArray());

        var parents = ParentTables(requiredOnly: false);
        var requiredParents = ParentTables(requiredOnly: true);
        var pending = entitiesByTable.Keys.ToList();
        var order = new List<TableToEmpty>();

        while (pending.Count > 0)
        {
            var next = pending.FirstOrDefault(table => !IsReferenced(table, parents))
                ?? pending.FirstOrDefault(table => !IsReferenced(table, requiredParents))
                ?? pending[0];

            var tableEntities = entitiesByTable[next];
            order.Add(new(next, tableEntities[0].Table, tableEntities.Any(entity => entity.IsSelfReferencing)));
            pending.Remove(next);
        }

        return order;

        bool IsReferenced(string table, Dictionary<string, HashSet<string>> references) =>
            pending.Any(other => other != table && references[other].Contains(table));

        Dictionary<string, HashSet<string>> ParentTables(bool requiredOnly) => entitiesByTable.ToDictionary(
            pair => pair.Key,
            pair => pair.Value
                .SelectMany(entity => entity.Parents)
                .Where(parent => (parent.IsRequired || !requiredOnly) && tableOf.ContainsKey(parent.EntityId))
                .Select(parent => tableOf[parent.EntityId])
                .ToHashSet());
    }
}
