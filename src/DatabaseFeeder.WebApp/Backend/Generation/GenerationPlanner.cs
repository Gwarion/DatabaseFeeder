using DatabaseFeeder.WebApp.Backend.Model;

namespace DatabaseFeeder.WebApp.Backend.Generation;

/// <summary>Orders the selected tables parents-first and generates every primary key and foreign key of the run.</summary>
internal static class GenerationPlanner
{
    public static IReadOnlyList<PlannedTable> CreatePlan(FeederModel model, RunRequest request)
    {
        var selected = request.Tables.Select(table => table.Entity).ToHashSet();
        var relationships = request.Relationships.Where(BothTablesSelected).ToArray();
        var pending = request.Tables.ToList();
        var plan = new List<PlannedTable>();

        while (pending.Count > 0)
        {
            var next = pending.FirstOrDefault(ParentsArePlanned) ?? throw new InvalidOperationException("Relationships contain a cycle.");
            plan.Add(PlanTable(model.GetEntity(next.Entity), next.RowCount, relationships, plan));
            pending.Remove(next);
        }

        return plan;

        bool BothTablesSelected(RelationshipRequest relationship) =>
            selected.Contains(relationship.Entity) && selected.Contains(relationship.ParentEntity);

        bool ParentsArePlanned(TableRequest table) =>
            relationships.Where(relationship => relationship.Entity == table.Entity).All(relationship => IsPlanned(relationship.ParentEntity));

        bool IsPlanned(string entity) => plan.Any(table => table.Entity.Id == entity);
    }

    private static PlannedTable PlanTable(EntityMetadata entity, int rowCount, RelationshipRequest[] relationships, List<PlannedTable> plan)
    {
        var incoming = relationships.Where(relationship => relationship.Entity == entity.Id).ToArray();
        var quantity = incoming.SingleOrDefault(relationship => relationship.Kind == RelationshipKind.Quantity);

        var table = quantity is null
            ? new PlannedTable(entity, NewKeys(rowCount), null, null, [])
            : PlanChildTable(entity, quantity, FindPlannedTable(plan, quantity.ParentEntity));

        return table with { ForeignKeys = [.. incoming.Select(relationship => PlanForeignKey(table, relationship, FindPlannedTable(plan, relationship.ParentEntity)))] };
    }

    private static PlannedTable PlanChildTable(EntityMetadata entity, RelationshipRequest quantity, PlannedTable parent)
    {
        List<int> parentRows = [];

        for (var parentRow = 0; parentRow < parent.RowCount; parentRow++)
        {
            var childCount = Random.Shared.Next(quantity.MinChildren, quantity.MaxChildren + 1);

            for (var child = 0; child < childCount; child++)
                parentRows.Add(parentRow);
        }

        return new(entity, NewKeys(parentRows.Count), parent, [.. parentRows], []);
    }

    private static Guid[] NewKeys(int count) => [.. Enumerable.Range(0, count).Select(_ => Guid.NewGuid())];

    private static PlannedForeignKey PlanForeignKey(PlannedTable table, RelationshipRequest relationship, PlannedTable parent)
    {
        var parentKeys = relationship.Kind == RelationshipKind.Random
            ? Random.Shared.GetItems(parent.PrimaryKeys, table.RowCount)
            : [.. Enumerable.Range(0, table.RowCount).Select(row => parent.PrimaryKeys[FindAncestorRow(table, row, parent)])];

        return new(relationship.ForeignKey, parentKeys);
    }

    /// <summary>Follows ParentRows up the quantity chain (child → parent → grandparent …) until it reaches the ancestor table.</summary>
    private static int FindAncestorRow(PlannedTable table, int row, PlannedTable ancestor)
    {
        var current = table;

        while (current.Entity.Id != ancestor.Entity.Id)
        {
            if (current.QuantityParent is null)
                throw new InvalidOperationException($"{table.Entity.Name} has no quantity ancestor {ancestor.Entity.Name}. Use a random reference instead.");

            row = current.ParentRows[row];
            current = current.QuantityParent;
        }

        return row;
    }

    private static PlannedTable FindPlannedTable(List<PlannedTable> plan, string entity) => plan.Single(table => table.Entity.Id == entity);
}
