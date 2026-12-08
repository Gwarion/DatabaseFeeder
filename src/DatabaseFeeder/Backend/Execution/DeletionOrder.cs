using DatabaseFeeder.Backend.Model;

namespace DatabaseFeeder.Backend.Execution;

internal static class DeletionOrder
{
    /// <summary>
    /// Orders the tables so that no table is emptied while another selected table still references it through an EF foreign key
    /// Entities sharing one table (inheritance) are emptied once
    /// </summary>
    public static IReadOnlyList<TableToEmpty> For(IReadOnlyList<EntityMetadata> entities)
    {
        var tableByEntity = entities.ToDictionary(entity => entity.Id, entity => (entity.Schema, entity.Table).ToQualifiedName());
        var entitiesByTable = entities.GroupBy(entity => tableByEntity[entity.Id]).ToDictionary(group => group.Key, group => group.ToArray());

        var allParents = ParentTables(requiredOnly: false);
        var requiredParents = ParentTables(requiredOnly: true);

        var tablesToEmpty = entitiesByTable.Keys.ToList();
        var deletionOrder = new List<TableToEmpty>();

        while (tablesToEmpty.Count > 0)
        {
            var nextTable = tablesToEmpty.FirstOrDefault(table => !HasPendingChildren(table, allParents))
                ?? tablesToEmpty.FirstOrDefault(table => !HasPendingChildren(table, requiredParents))
                ?? tablesToEmpty[0];

            var tableEntities = entitiesByTable[nextTable];

            deletionOrder.Add(new(nextTable, tableEntities[0].Table, tableEntities.Any(entity => entity.IsSelfReferencing)));
            tablesToEmpty.Remove(nextTable);
        }

        return deletionOrder;

        bool HasPendingChildren(string table, Dictionary<string, HashSet<string>> parentsByTable) =>
            tablesToEmpty.Any(other => other != table && parentsByTable[other].Contains(table));

        Dictionary<string, HashSet<string>> ParentTables(bool requiredOnly) => entitiesByTable.ToDictionary(
            pair => pair.Key,
            pair => pair.Value
                .SelectMany(entity => entity.Parents)
                .Where(parent => (parent.IsRequired || !requiredOnly) && tableByEntity.ContainsKey(parent.EntityId))
                .Select(parent => tableByEntity[parent.EntityId])
                .ToHashSet());
    }
}

internal sealed record TableToEmpty(string QualifiedName, string Name, bool IsSelfReferencing);
