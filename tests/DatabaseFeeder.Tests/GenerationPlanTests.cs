namespace DatabaseFeeder.Tests;

public sealed class GenerationPlanTests
{
    [Fact]
    public void ChildFirstRequestIsOrderedAndUsesThreeChildrenPerParent()
    {
        var model = TestModel.Create();
        var parent = model.Entity("Customer");
        var child = model.Entity("Order");
        var plan = GenerationPlan.Create(model, new("target", [new(child.Id, 999), new(parent.Id, 7)],
            [new(child.Id, "CustomerId", parent.Id, true)]));
        Assert.Equal([parent.Id, child.Id], plan.Select(p => p.Entity.Id));
        Assert.Equal([7L, 21L], plan.Select(p => p.RowCount));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonPositiveRootCountIsRejected(long count)
    {
        var model = TestModel.Create();
        Assert.Throws<ArgumentException>(() => GenerationPlan.Create(model, new("target", [new(model.Entities[0].Id, count)])));
    }

    [Fact]
    public void MalformedRequestsAreRejected()
    {
        var model = TestModel.Create();
        var table = new TableRequest(model.Entities[0].Id, 1);
        Assert.ThrowsAny<ArgumentException>(() => GenerationPlan.Create(model, null!));
        foreach (var request in new RunRequest[] {
            new("", [table]), new("target", null!), new("target", []), new("target", [null!]),
            new("target", [table, table]), new("target", [new("missing", 1)]) })
            Assert.Throws<ArgumentException>(() => GenerationPlan.Create(model, request));
    }

    [Fact]
    public void ChildOnlySelectionUsesRootCountWithoutActivatingGraph()
    {
        var model = TestModel.Create();
        var computer = model.Entity("Computer");
        var table = Assert.Single(GenerationPlan.Create(model, new("target", [new(computer.Id, 17)], TestModel.OwnershipGraph(model))));
        Assert.Equal(17, table.RowCount);
    }

    [Fact]
    public void SelectedIntermediateBecomesRootWhenItsParentIsUnselected()
    {
        var model = TestModel.Create();
        var plan = GenerationPlan.Create(model, new("target", [new(model.Entity("Computer").Id, 999), new(model.Entity("Account").Id, 11)],
            TestModel.OwnershipGraph(model, 2, 2)));
        Assert.Equal([11L, 22L], plan.Select(t => t.RowCount));
    }

    [Theory]
    [InlineData(-1, 3)]
    [InlineData(3, 2)]
    public void InvalidRangesAreRejected(int minimum, int maximum)
    {
        var model = TestModel.Create();
        Assert.Throws<ArgumentException>(() => GenerationPlan.Create(model, OwnershipRequest(model, TestModel.OwnershipGraph(model, minimum, maximum))));
    }

    [Fact]
    public void ZeroChildrenProducesEmptyDescendants()
    {
        var model = TestModel.Create();
        var plan = GenerationPlan.Create(model, OwnershipRequest(model, TestModel.OwnershipGraph(model, 0, 0)));
        Assert.Equal([10L, 0L, 0L], plan.Select(t => t.RowCount));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("Guid")]
    [InlineData("InternalId")]
    [InlineData("Status")]
    public void MappingRequiresWritableGuidForeignKey(string foreignKey)
    {
        var model = TestModel.Create();
        var order = model.Entity("Order").Id;
        var customer = model.Entity("Customer").Id;
        Assert.Throws<ArgumentException>(() => GenerationPlan.Create(model,
            new("target", [new(order, 1), new(customer, 1)], [new(order, foreignKey, customer, true)])));
    }

    [Fact]
    public void DuplicateMappingsAndCompetingQuantityParentsAreRejected()
    {
        var model = TestModel.Create();
        var graph = TestModel.OwnershipGraph(model);
        Assert.Throws<ArgumentException>(() => GenerationPlan.Create(model, OwnershipRequest(model, [.. graph, graph[0]])));
        graph[2] = graph[2] with { ControlsQuantity = true };
        Assert.Throws<ArgumentException>(() => GenerationPlan.Create(model, OwnershipRequest(model, graph)));
    }

    [Fact]
    public void CyclesAndUnrelatedReferenceParentsAreRejected()
    {
        var model = TestModel.Create();
        var graph = TestModel.OwnershipGraph(model);
        graph[0] = graph[0] with { ParentEntity = model.Entity("Computer").Id };
        Assert.Throws<ArgumentException>(() => GenerationPlan.Create(model, OwnershipRequest(model, graph)));
        graph = TestModel.OwnershipGraph(model);
        graph[1] = graph[1] with { ControlsQuantity = false };
        Assert.Throws<ArgumentException>(() => GenerationPlan.Create(model, OwnershipRequest(model, graph)));
    }

    [Fact]
    public void RowCountOverflowIsRejectedBeforeExecution()
    {
        var model = TestModel.Create();
        var user = model.Entity("User").Id;
        var account = model.Entity("Account").Id;
        Assert.Throws<OverflowException>(() => GenerationPlan.Create(model,
            new("target", [new(user, long.MaxValue), new(account, 1)], [new(account, "UserId", user, true)])));
        Assert.Throws<OverflowException>(() => GenerationPlan.Create(model,
            new("target", [new(user, long.MaxValue), new(account, 1)])));
    }

    [Fact]
    public void InvalidSavedRelationshipsAreRejectedEvenWhenTheirTablesAreUnselected()
    {
        var model = TestModel.Create();
        var selected = new TableRequest(model.Entity("Product").Id, 10);
        var relationship = TestModel.OwnershipGraph(model)[0];
        foreach (var invalid in new RelationshipRequest[]
        {
            null!,
            relationship with { Entity = "missing" },
            relationship with { ParentEntity = "missing" },
            relationship with { ForeignKey = "missing" }
        })
        {
            Assert.Throws<ArgumentException>(() => GenerationPlan.Create(model, new("target", [selected], [invalid])));
        }
    }

    [Fact]
    public void CancelledPlanningStopsBeforeInspectingOrAllocatingTheGraph()
    {
        var model = TestModel.Create();
        var request = new RunRequest("target", [new(model.Entity("User").Id, 1000)]);
        Assert.Throws<OperationCanceledException>(() => GenerationPlan.Create(model, request,
            cancellationToken: new CancellationToken(canceled: true)));
    }

    [Fact]
    public void VariableRangeOverflowIsRejectedBeforeEnumeratingParents()
    {
        var model = TestModel.Create();
        var user = model.Entity("User").Id;
        var account = model.Entity("Account").Id;
        Assert.Throws<OverflowException>(() => GenerationPlan.Create(model,
            new("target", [new(user, long.MaxValue), new(account, 1)], [new(account, "UserId", user, true, 0, 2)])));
    }

    private static RunRequest OwnershipRequest(FeederModel model, List<RelationshipRequest> graph) => new("target",
        [new(model.Entity("Computer").Id, 10), new(model.Entity("Account").Id, 10), new(model.Entity("User").Id, 10)], graph);
}
