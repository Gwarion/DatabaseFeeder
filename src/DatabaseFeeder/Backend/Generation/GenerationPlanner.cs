using DatabaseFeeder.Backend.Enums;
using DatabaseFeeder.Backend.Generation.Requests;
using DatabaseFeeder.Backend.Model;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Backend.Generation;

internal static class GenerationPlanner
{
    /// <summary>
    /// Plans every selected table parents first, so a child picks its FK values among its parents' generated PKs
    /// </summary>
    public static IReadOnlyList<TablePlan> CreatePlan(FeederModel model, RunRequest request, IReadOnlyDictionary<string, Guid[]> existingKeys = null)
    {
        // links used by this run : both tables selected, or only the child for Existing
        var selectedRelationships = request.Relationships.Where(relationship => relationship.AppliesTo(request)).ToArray();
        var tablesToPlan = request.Tables.ToList();
        var plan = new List<TablePlan>();

        while (tablesToPlan.Count > 0)
        {
            // none found = the remaining tables reference each other (circular reference)
            var nextTable = tablesToPlan.FirstOrDefault(AllParentsArePlanned)
                ?? throw new InvalidOperationException($"Relationships contain a circular reference between {string.Join(", ", tablesToPlan.Select(table => model.GetEntity(table.Entity).Name))}.");

            plan.Add(PlanTable(model.GetEntity(nextTable.Entity), nextTable.RowCount, selectedRelationships, plan, existingKeys));
            tablesToPlan.Remove(nextTable);
        }

        return plan;

        // Existing parents are read from DB, they are never planned. A self-link picks its keys in the table being planned
        bool AllParentsArePlanned(TableRequest table) => selectedRelationships
            .Where(relationship => relationship.Entity == table.Entity && relationship.Kind != RelationshipKind.Existing && !IsRandomSelfLink(relationship))
            .All(relationship => FindTablePlan(plan, relationship.ParentEntity) is not null);
    }

    public static void EnsureForeignKeysAreLinked(IReadOnlyList<TablePlan> plan)
    {
        var errors = new HashSet<string>();

        foreach (var table in plan)
        {
            var unlinkedRequiredColumns = table.Entity.WritableProperties
                .Where(property => !property.IsNullable && property.CustomGenerator is null && !table.ForeignKeys.ContainsKey(property.Name));

            foreach (var column in unlinkedRequiredColumns)
            {
                var foreignKeys = column.EfProperty.GetContainingForeignKeys();

                //error if an unlinked column is part of a foreign key constraint
                foreach (var foreignKey in foreignKeys)
                    errors.Add($"{table.Entity.Table}.{column.Column} needs a link to {foreignKey.PrincipalEntityType.GetTableName()}");
            }
        }

        if (errors.Count > 0)
            throw new InvalidOperationException($"FK are enabled. Following links are missing : {string.Join("; ", errors)}");
    }

    /// <summary>Generates the PKs of one table, then the FKs of every link to its already planned parents</summary>
    private static TablePlan PlanTable(EntityMetadata entity, int requestedRowCount, RelationshipRequest[] selectedRelationships, List<TablePlan> plan, IReadOnlyDictionary<string, Guid[]> existingKeys)
    {
        var parentRelationships = selectedRelationships.Where(relationship => relationship.Entity == entity.Id).ToArray();
        var quantityRelationships = parentRelationships.Where(relationship => relationship.Kind == RelationshipKind.Quantity).ToArray();

        // only one link can decide the row count : prevent invalid graph loaded with json
        if (quantityRelationships.Length > 1)
            throw new InvalidOperationException($"{entity.Table} has {quantityRelationships.Length} Quantity links, only one can set its row count");

        var quantityRelationship = quantityRelationships.SingleOrDefault();

        // Quantity link decides the row count : min-max children per owner row
        var table = quantityRelationship is null
            ? new TablePlan(entity, GeneratePrimaryKeys(requestedRowCount))
            : PlanQuantityChildTable(entity, quantityRelationship, FindTablePlan(plan, quantityRelationship.ParentEntity));

        // Foreign keys are added once the table exists: need its row count and, for a quantity child, its owner rows
        return table with
        {
            ForeignKeys = parentRelationships.ToDictionary(relationship => relationship.ForeignKey, PlanForeignKey)
        };

        // get the FK based on the relationship type
        Guid[] PlanForeignKey(RelationshipRequest relationship) => relationship.Kind switch
        {
            RelationshipKind.Quantity => OwnerKeys(table, ParentTable(relationship)),
            RelationshipKind.Ancestor => AncestorKeys(table, ParentTable(relationship)),
            RelationshipKind.Random when IsRandomSelfLink(relationship) => PickEarlierKeys(table.PrimaryKeys),
            RelationshipKind.Random => PickRandomKeys(ParentTable(relationship).PrimaryKeys, table.RowCount),
            RelationshipKind.Existing => PickRandomKeys(existingKeys[relationship.ParentEntity], table.RowCount),
            _ => throw new NotSupportedException($"Relationship kind {relationship.Kind} is not supported.")
        };

        TablePlan ParentTable(RelationshipRequest relationship) => FindTablePlan(plan, relationship.ParentEntity);
    }

    /// <summary>Generates min-max child rows per owner row. Keeps the owner row of each child</summary>
    private static TablePlan PlanQuantityChildTable(EntityMetadata entity, RelationshipRequest quantityRelationship, TablePlan ownerTable)
    {
        if (quantityRelationship.MinChildren > quantityRelationship.MaxChildren)
            throw new InvalidOperationException($"{entity.Table}.{quantityRelationship.ForeignKey} : Min ({quantityRelationship.MinChildren}) is greater than Max ({quantityRelationship.MaxChildren})");

        List<int> ownerRows = [];

        for (var ownerRow = 0; ownerRow < ownerTable.RowCount; ownerRow++)
        {
            var childCount = Random.Shared.Next(quantityRelationship.MinChildren, quantityRelationship.MaxChildren + 1);

            for (var child = 0; child < childCount; child++)
                ownerRows.Add(ownerRow);
        }

        return new(entity, GeneratePrimaryKeys(ownerRows.Count), ownerTable, [.. ownerRows]);
    }

    /// <summary>Follows OwnerRows up the OwnerTable chain (child → parent → grandparent ...) until it reaches the ancestor table</summary>
    private static int FindAncestorRow(TablePlan childTable, int row, TablePlan ancestorTable)
    {
        var currentTable = childTable;

        while (currentTable.Entity.Id != ancestorTable.Entity.Id)
        {
            // top of the Quantity chain reached without meeting the ancestor
            if (currentTable.OwnerTable is null)
                throw new InvalidOperationException($"{childTable.Entity.Name} has no quantity ancestor {ancestorTable.Entity.Name}. Use a random row link instead.");

            row = currentTable.OwnerRows[row];
            currentTable = currentTable.OwnerTable;
        }

        return row;
    }

    /// <summary>Returns the planned table of the entity, null when it's not yet planned</summary>
    private static TablePlan FindTablePlan(List<TablePlan> plan, string entity) => plan.SingleOrDefault(table => table.Entity.Id == entity);

    /// <summary>Generate an array with x Guids</summary>
    private static Guid[] GeneratePrimaryKeys(int count) => [.. Enumerable.Range(0, count).Select(_ => Guid.NewGuid())];

    /// <summary>Quantity : each row gets the PK of the owner (parent) row it was generated for</summary>
    private static Guid[] OwnerKeys(TablePlan table, TablePlan ownerTable)
        => table.OwnerRows
        .Select(ownerRow => ownerTable.PrimaryKeys[ownerRow])
        .ToArray();

    /// <summary>Gets the PK of the row its Quantity chain comes from</summary>
    private static Guid[] AncestorKeys(TablePlan table, TablePlan ancestorTable)
        => Enumerable.Range(0, table.RowCount)
        .Select(row => ancestorTable.PrimaryKeys[FindAncestorRow(table, row, ancestorTable)])
        .ToArray();

    private static Guid[] PickRandomKeys(Guid[] keys, int count) => Random.Shared.GetItems(keys, count);

    /// <summary>Table references itself (Like a User has a ManagerId that is the id of another User)</summary>
    private static bool IsRandomSelfLink(RelationshipRequest relationship)
        => relationship.Kind == RelationshipKind.Random && relationship.Entity == relationship.ParentEntity;

    /// <summary>Self-link : each row picks a row generated before it, so there is no loop and the parent is always inserted first. The first row points to itself</summary>
    private static Guid[] PickEarlierKeys(Guid[] keys)
        => Enumerable.Range(0, keys.Length)
        .Select(row => keys[Random.Shared.Next(Math.Max(row, 1))])
        .ToArray();
}
