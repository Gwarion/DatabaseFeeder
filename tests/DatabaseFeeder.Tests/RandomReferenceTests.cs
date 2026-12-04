namespace DatabaseFeeder.Tests;

public sealed class RandomReferenceTests
{
    [Fact]
    public void IndependentReferencesChooseGeneratedParentKeysWithoutChangingQuantity()
    {
        var model = TestModel.Create();
        var order = model.Entity("Order").Id;
        var product = model.Entity("Product").Id;
        var line = model.Entity("OrderLine").Id;
        var runId = Guid.NewGuid();
        var plan = GenerationPlan.Create(model, new("target", [new(line, 999), new(order, 25), new(product, 7)],
            [new(line, "OrderId", order, true, 3, 3), new(line, "ProductId", product, false, ReferenceMode: "random")]), runId);
        var child = plan.Single(table => table.Entity.Id == line);
        var parent = plan.Single(table => table.Entity.Id == product);
        Assert.Equal(75, child.RowCount);
        Assert.Equal(line, plan[^1].Entity.Id);
        var productKeys = Values(parent, "Guid", runId).ToHashSet();
        var references = Values(child, "ProductId", runId);
        Assert.All(references, key => Assert.Contains(key, productKeys));
        Assert.True(references.Distinct().Count() > 1);
        var orders = Values(plan.Single(table => table.Entity.Id == order), "Guid", runId);
        var orderReferences = Values(child, "OrderId", runId);
        for (var index = 0; index < orderReferences.Length; index++)
            Assert.Equal(orders[index / 3], orderReferences[index]);
    }

    [Fact]
    public void RandomReferenceWithoutQuantityParentUsesExplicitRowCount()
    {
        var model = TestModel.Create();
        var line = model.Entity("OrderLine").Id;
        var product = model.Entity("Product").Id;
        var runId = Guid.NewGuid();
        var plan = GenerationPlan.Create(model, new("target", [new(line, 31), new(product, 4)],
            [new(line, "ProductId", product, false, ReferenceMode: "random")]), runId);
        Assert.Equal([product, line], plan.Select(table => table.Entity.Id));
        Assert.Equal(31, plan[1].RowCount);
        var keys = Values(plan[0], "Guid", runId).ToHashSet();
        Assert.All(Values(plan[1], "ProductId", runId), value => Assert.Contains(value, keys));
    }

    [Fact]
    public void UnselectedRandomParentLeavesTheReferenceUnmapped()
    {
        var model = TestModel.Create();
        var line = model.Entity("OrderLine").Id;
        var product = model.Entity("Product").Id;
        var runId = Guid.NewGuid();
        var table = Assert.Single(GenerationPlan.Create(model, new("target", [new(line, 11)],
            [new(line, "ProductId", product, false, ReferenceMode: "random")]), runId));
        Assert.Equal(11, table.RowCount);
        Assert.Empty(table.Relationships);
        Assert.All(Values(table, "ProductId", runId), value => Assert.NotEqual(Guid.Empty, value));
    }

    [Fact]
    public void RandomReferenceCannotOverrideAnExistingOwnershipChain()
    {
        var model = TestModel.Create();
        var graph = TestModel.OwnershipGraph(model, 1, 1);
        graph[2] = graph[2] with { ReferenceMode = "random" };
        Assert.Throws<ArgumentException>(() => GenerationPlan.Create(model, new("target",
            [new(model.Entity("User").Id, 10), new(model.Entity("Account").Id, 1), new(model.Entity("Computer").Id, 1)], graph)));
    }

    [Fact]
    public void NonemptyChildCannotSampleAnEmptyIndependentParent()
    {
        var model = TestModel.Create();
        var user = model.Entity("User").Id;
        var account = model.Entity("Account").Id;
        var computer = model.Entity("Computer").Id;
        Assert.Throws<ArgumentException>(() => GenerationPlan.Create(model, new("target",
            [new(user, 10), new(account, 1), new(computer, 20)],
            [new(account, "UserId", user, true, 0, 0), new(computer, "AccountId", account, false, ReferenceMode: "random")])));
    }

    [Fact]
    public void EmptyChildAndEmptyIndependentParentProduceAValidEmptyMapping()
    {
        var model = TestModel.Create();
        var user = model.Entity("User").Id;
        var account = model.Entity("Account").Id;
        var computer = model.Entity("Computer").Id;
        var plan = GenerationPlan.Create(model, new("target", [new(user, 10), new(account, 1), new(computer, 20)],
            [new(account, "UserId", user, true, 0, 0), new(computer, "UserId", user, true, 0, 0),
             new(computer, "AccountId", account, false, ReferenceMode: "random")]));
        Assert.Equal(0, plan.Single(table => table.Entity.Id == account).RowCount);
        Assert.Equal(0, plan.Single(table => table.Entity.Id == computer).RowCount);
    }

    [Theory]
    [InlineData("unsupported")]
    [InlineData("")]
    public void UnknownReferenceModesAreRejected(string mode)
    {
        var model = TestModel.Create();
        var line = model.Entity("OrderLine").Id;
        var product = model.Entity("Product").Id;
        Assert.Throws<ArgumentException>(() => GenerationPlan.Create(model, new("target", [new(line, 1), new(product, 1)],
            [new(line, "ProductId", product, false, ReferenceMode: mode)])));
    }

    private static Guid[] Values(PlannedTable table, string property, Guid runId)
    {
        var factory = RandomValueGenerator.CreateFactory(table.Entity.Properties.Single(item => item.Name == property), table, runId, new Random(42));
        return Enumerable.Range(0, checked((int)table.RowCount)).Select(row => Assert.IsType<Guid>(factory(row))).ToArray();
    }
}
