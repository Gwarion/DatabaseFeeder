using DatabaseFeeder.Backend.Enums;
using DatabaseFeeder.Backend.Generation.Requests;
using DatabaseFeeder.Backend.Model;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Backend.Generation;

/// <summary>Orders the selected tables parents-first and generates every primary key and foreign key of the run</summary>
internal static class GenerationPlanner
{
    /// <param name="existingKeys">Primary keys already in the database, by parent entity, for the relationships of kind Existing</param>
    public static IReadOnlyList<TablePlan> CreatePlan(FeederModel model, RunRequest request, IReadOnlyDictionary<string, Guid[]> existingKeys = null)
    {
        var selectedRelationships = request.Relationships.Where(relationship => relationship.AppliesTo(request)).ToArray();
        var tablesToPlan = request.Tables.ToList();
        var plan = new List<TablePlan>();

        while (tablesToPlan.Count > 0)
        {
            var nextTable = tablesToPlan.FirstOrDefault(AllParentsArePlanned)
                ?? throw new InvalidOperationException($"Relationships contain a circular reference between {string.Join(", ", tablesToPlan.Select(table => model.GetEntity(table.Entity).Name))}.");

            plan.Add(PlanTable(model.GetEntity(nextTable.Entity), nextTable.RowCount, selectedRelationships, plan, existingKeys));
            tablesToPlan.Remove(nextTable);
        }

        return plan;

        bool AllParentsArePlanned(TableRequest table) => selectedRelationships
            .Where(relationship => relationship.Entity == table.Entity && relationship.Kind != RelationshipKind.Existing)
            .All(relationship => FindTablePlan(plan, relationship.ParentEntity) is not null);
    }

    /// <summary>
    /// Fail early if FK are enforced and some relations are detected missing in the graph based on EF metadata
    /// </summary>
    public static void EnsureForeignKeysAreLinked(IReadOnlyList<TablePlan> plan)
    {
        var missingLinks = plan
            .SelectMany(table => table.Entity.WritableProperties
                .Where(property => !property.IsNullable && property.CustomGenerator is null && !table.ForeignKeys.ContainsKey(property.Name))
                .SelectMany(property => property.EfProperty.GetContainingForeignKeys()
                    .Select(foreignKey => $"{table.Entity.Table}.{property.Column} needs a link to {foreignKey.PrincipalEntityType.GetTableName()}")))
            .Distinct()
            .ToArray();

        if (missingLinks.Length > 0)
            throw new InvalidOperationException($"FK are enabled. Following links are missing : {string.Join("; ", missingLinks)}");
    }

    private static TablePlan PlanTable(EntityMetadata entity, int requestedRowCount, RelationshipRequest[] selectedRelationships, List<TablePlan> plan, IReadOnlyDictionary<string, Guid[]> existingKeys)
    {
        var parentRelationships = selectedRelationships.Where(relationship => relationship.Entity == entity.Id).ToArray();
        var quantityRelationship = parentRelationships.SingleOrDefault(relationship => relationship.Kind == RelationshipKind.Quantity);

        var table = quantityRelationship is null
            ? new TablePlan(entity, GeneratePrimaryKeys(requestedRowCount))
            : PlanQuantityChildTable(entity, quantityRelationship, FindTablePlan(plan, quantityRelationship.ParentEntity));

        // Foreign keys are added once the table exists: need its row count and, for a quantity child, its owner rows
        return table with
        {
            ForeignKeys = parentRelationships.ToDictionary(relationship => relationship.ForeignKey, PlanForeignKey)
        };

        Guid[] PlanForeignKey(RelationshipRequest relationship) => relationship.Kind switch
        {
            RelationshipKind.Quantity => OwnerKeys(table, ParentTable(relationship)),
            RelationshipKind.Ancestor => AncestorKeys(table, ParentTable(relationship)),
            RelationshipKind.Random => PickRandomKeys(ParentTable(relationship).PrimaryKeys, table.RowCount),
            RelationshipKind.Existing => PickRandomKeys(existingKeys[relationship.ParentEntity], table.RowCount),
            _ => throw new NotSupportedException($"Relationship kind {relationship.Kind} is not supported.")
        };

        TablePlan ParentTable(RelationshipRequest relationship) => FindTablePlan(plan, relationship.ParentEntity);
    }

    private static TablePlan PlanQuantityChildTable(EntityMetadata entity, RelationshipRequest quantityRelationship, TablePlan ownerTable)
    {
        List<int> ownerRows = [];

        for (var ownerRow = 0; ownerRow < ownerTable.RowCount; ownerRow++)
        {
            var childCount = Random.Shared.Next(quantityRelationship.MinChildren, quantityRelationship.MaxChildren + 1);

            for (var child = 0; child < childCount; child++)
                ownerRows.Add(ownerRow);
        }

        return new(entity, GeneratePrimaryKeys(ownerRows.Count), ownerTable, [.. ownerRows]);
    }

    /// <summary>Follows OwnerRows up the OwnerTable chain (child → parent → grandparent ...) until it reaches the ancestor table.</summary>
    private static int FindAncestorRow(TablePlan childTable, int row, TablePlan ancestorTable)
    {
        var currentTable = childTable;

        while (currentTable.Entity.Id != ancestorTable.Entity.Id)
        {
            if (currentTable.OwnerTable is null)
                throw new InvalidOperationException($"{childTable.Entity.Name} has no quantity ancestor {ancestorTable.Entity.Name}. Use a random reference instead.");

            row = currentTable.OwnerRows[row];
            currentTable = currentTable.OwnerTable;
        }

        return row;
    }

    /// <summary>Returns the planned table of the entity, null when it's not yet planned</summary>
    private static TablePlan FindTablePlan(List<TablePlan> plan, string entity) => plan.SingleOrDefault(table => table.Entity.Id == entity);

    /// <summary>Generate an array with x Guids</summary>
    private static Guid[] GeneratePrimaryKeys(int count) => [.. Enumerable.Range(0, count).Select(_ => Guid.NewGuid())];

    private static Guid[] OwnerKeys(TablePlan table, TablePlan ownerTable)
    => [.. table.OwnerRows.Select(ownerRow => ownerTable.PrimaryKeys[ownerRow])];

    private static Guid[] AncestorKeys(TablePlan table, TablePlan ancestorTable)
        => [.. Enumerable.Range(0, table.RowCount).Select(row => ancestorTable.PrimaryKeys[FindAncestorRow(table, row, ancestorTable)])];

    private static Guid[] PickRandomKeys(Guid[] keys, int count) => Random.Shared.GetItems(keys, count);
}
