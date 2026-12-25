using DatabaseFeeder.Backend.Enums;
using DatabaseFeeder.Backend.Generation;
using DatabaseFeeder.Backend.Generation.Requests;
using DatabaseFeeder.Backend.Model;
using DatabaseFeeder.Tests.Fixtures;

namespace DatabaseFeeder.Tests;

public sealed class GenerationPlannerTests
{
    private readonly FeederModel model = TestModel.Create();

    [Fact]
    public void ChildFirstRequestIsOrderedAndUsesThreeChildrenPerParent()
    {
        var parent = model.Named("Customer");
        var child = model.Named("Order");

        var plan = GenerationPlanner.CreatePlan(model, new("target", [new(child.Id, 999), new(parent.Id, 7)],
            [new(child.Id, "CustomerId", parent.Id, RelationshipKind.Quantity, 3, 3)]));

        Assert.Equal([parent.Id, child.Id], plan.Select(table => table.Entity.Id));
        Assert.Equal([7, 21], plan.Select(table => table.RowCount));
    }

    [Fact]
    public void InvalidQuantityLinksFailWithTheTableName()
    {
        var parent = model.Named("Customer");
        var child = model.Named("Order");

        var reversed = Assert.Throws<InvalidOperationException>(() => GenerationPlanner.CreatePlan(model, new("target", [new(parent.Id, 2), new(child.Id, 1)],
            [new(child.Id, "CustomerId", parent.Id, RelationshipKind.Quantity, 5, 2)])));
        Assert.Equal("Orders.CustomerId : Min (5) is greater than Max (2)", reversed.Message);

        var twice = Assert.Throws<InvalidOperationException>(() => GenerationPlanner.CreatePlan(model, new("target", [new(parent.Id, 2), new(child.Id, 1)],
            [new(child.Id, "CustomerId", parent.Id, RelationshipKind.Quantity, 1, 1), new(child.Id, "CustomerId", parent.Id, RelationshipKind.Quantity, 1, 1)])));
        Assert.Equal("Orders has 2 Quantity links, only one can set its row count", twice.Message);
    }

    [Fact]
    public void EnforcedForeignKeysMustBeLinkedToAParentTable()
    {
        var parent = model.Named("Customer");
        var child = model.Named("Order");

        var unlinked = GenerationPlanner.CreatePlan(model, new("target", [new(child.Id, 3)], []));
        var error = Assert.Throws<InvalidOperationException>(() => GenerationPlanner.EnsureForeignKeysAreLinked(unlinked));
        Assert.Contains("Orders.CustomerId needs a link to Customers", error.Message);

        var linked = GenerationPlanner.CreatePlan(model, new("target", [new(child.Id, 3), new(parent.Id, 1)],
            [new(child.Id, "CustomerId", parent.Id, RelationshipKind.Random)]));
        GenerationPlanner.EnsureForeignKeysAreLinked(linked);
    }

    [Fact]
    public void UnlinkedNullableForeignKeyIsNullOnlyWhenForeignKeysAreEnforced()
    {
        var table = Assert.Single(GenerationPlanner.CreatePlan(model, new("target", [new(model.Named("Customer").Id, 2)], [])));

        GenerationPlanner.EnsureForeignKeysAreLinked([table]);
        Assert.Null(TestModel.GenerateValue(table, "ReferredById", 0, foreignKeysEnforced: true));
        Assert.IsType<Guid>(TestModel.GenerateValue(table, "ReferredById", 0));
    }

    [Fact]
    public void SelfLinkPicksARowGeneratedBefore()
    {
        var customer = model.Named("Customer");

        var table = Assert.Single(GenerationPlanner.CreatePlan(model, new("target", [new(customer.Id, 500)],
            [new(customer.Id, "ReferredById", customer.Id, RelationshipKind.Random)])));

        var referrers = table.ForeignKeys["ReferredById"].Select(key => Array.IndexOf(table.PrimaryKeys, key)).ToArray();
        Assert.Equal(0, referrers[0]);
        Assert.All(Enumerable.Range(1, 499), row => Assert.InRange(referrers[row], 0, row - 1));
    }

    [Fact]
    public void ExistingRowsLinkPicksFromTheExistingKeysOnlyWhileTheParentIsUnselected()
    {
        var parent = model.Named("Customer");
        var child = model.Named("Order");
        Guid[] existing = [Guid.NewGuid(), Guid.NewGuid()];
        List<RelationshipRequest> relationships = [new(child.Id, "CustomerId", parent.Id, RelationshipKind.Existing)];

        var table = Assert.Single(GenerationPlanner.CreatePlan(model, new("target", [new(child.Id, 50)], relationships),
            new Dictionary<string, Guid[]> { [parent.Id] = existing }));
        Assert.Equal(50, table.RowCount);
        Assert.All(table.ForeignKeys["CustomerId"], key => Assert.Contains(key, existing));

        var bothSelected = GenerationPlanner.CreatePlan(model, new("target", [new(child.Id, 5), new(parent.Id, 2)], relationships));
        Assert.Empty(bothSelected.Single(plan => plan.Entity.Id == child.Id).ForeignKeys);
    }

    [Fact]
    public void ChildOnlySelectionUsesItsOwnRowCount()
    {
        var table = Assert.Single(GenerationPlanner.CreatePlan(model, new("target", [new(model.Named("Computer").Id, 17)], TestModel.OwnershipGraph(model))));
        Assert.Equal(17, table.RowCount);
        Assert.Empty(table.ForeignKeys);
    }

    [Fact]
    public void SelectedIntermediateBecomesRootWhenItsParentIsUnselected()
    {
        var plan = GenerationPlanner.CreatePlan(model, new("target", [new(model.Named("Computer").Id, 999), new(model.Named("Account").Id, 11)],
            TestModel.OwnershipGraph(model, 2, 2)));

        Assert.Equal([11, 22], plan.Select(table => table.RowCount));
    }

    [Fact]
    public void ZeroChildrenProducesEmptyDescendants()
    {
        var plan = GenerationPlanner.CreatePlan(model, OwnershipRequest(TestModel.OwnershipGraph(model, 0, 0)));
        Assert.Equal([10, 0, 0], plan.Select(table => table.RowCount));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 7)]
    [InlineData(3, 3)]
    public void ChildrenAreContiguousPerParentAndWithinRange(int minimum, int maximum)
    {
        const int parentCount = 4097;
        var account = GenerationPlanner.CreatePlan(model, new("target", [new(model.Named("User").Id, parentCount), new(model.Named("Account").Id, 1)],
            TestModel.OwnershipGraph(model, minimum, maximum))).Single(table => table.Entity.Name == "Account");

        Assert.Equal(account.OwnerRows.Order(), account.OwnerRows);
        var counts = account.OwnerRows.CountBy(row => row).ToDictionary();
        for (var parent = 0; parent < parentCount; parent++)
            Assert.InRange(counts.GetValueOrDefault(parent), minimum, maximum);
    }

    [Fact]
    public void CyclesAreReported()
    {
        var graph = TestModel.OwnershipGraph(model);
        graph[0] = graph[0] with { ParentEntity = model.Named("Computer").Id };

        Assert.Throws<InvalidOperationException>(() => GenerationPlanner.CreatePlan(model, OwnershipRequest(graph)));
    }

    private RunRequest OwnershipRequest(List<RelationshipRequest> graph) => new("target",
        [new(model.Named("Computer").Id, 10), new(model.Named("Account").Id, 10), new(model.Named("User").Id, 10)], graph);
}
