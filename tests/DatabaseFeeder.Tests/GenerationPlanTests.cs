using System.Text.Json;
using DatabaseFeeder.Mock;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Tests;

public sealed class GenerationPlanTests
{
    private static FeederModel Model()
    {
        using var context = new MockDbContext(new DbContextOptionsBuilder<MockDbContext>()
            .UseSqlServer("Server=localhost;Database=metadata_only;Integrated Security=true;TrustServerCertificate=true").Options);
        return ModelInspector.Inspect(context.Model);
    }

    [Fact]
    public void ChildFirstRequestIsOrderedAndUsesThreeChildrenPerParent()
    {
        var model = Model();
        var parent = model.Entities.Single(e => e.Name == "Customer");
        var child = model.Entities.Single(e => e.Name == "Order");
        var plan = GenerationPlan.Create(model, new("target", [
            new(child.Id, 999, Parent: new(parent.Id, "CustomerId")), new(parent.Id, 7)]));

        Assert.Equal([parent.Id, child.Id], plan.Select(p => p.Entity.Id));
        Assert.Equal([7L, 21L], plan.Select(p => p.RowCount));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonPositiveRowCountIsRejected(long count)
    {
        var model = Model();
        Assert.Throws<ArgumentException>(() => GenerationPlan.Create(model,
            new("target", [new(model.Entities[0].Id, count)])));
    }

    [Fact]
    public void DuplicateAndUnknownEntitiesAreRejected()
    {
        var model = Model();
        var table = new TableRequest(model.Entities[0].Id, 1);
        Assert.Throws<ArgumentException>(() => GenerationPlan.Create(model, new("target", [table, table])));
        Assert.Throws<ArgumentException>(() => GenerationPlan.Create(model, new("target", [new("missing", 1)])));
    }

    [Fact]
    public void UnselectedParentIsRejected()
    {
        var model = Model();
        var child = model.Entities.Single(e => e.Name == "Order");
        var parent = model.Entities.Single(e => e.Name == "Customer");
        Assert.Throws<ArgumentException>(() => GenerationPlan.Create(model,
            new("target", [new(child.Id, 1, Parent: new(parent.Id, "CustomerId"))])));
    }

    [Fact]
    public void FixedValuesCannotOverrideIdentityOrPrimaryKey()
    {
        var model = Model();
        var entity = model.Entities.Single(e => e.Name == "Customer");
        foreach (var property in entity.Properties.Where(p => p.Generated || p.PrimaryKey))
        {
            Assert.Throws<ArgumentException>(() => GenerationPlan.Create(model,
                new("target", [new(entity.Id, 1, new() { [property.Name] = JsonSerializer.SerializeToElement(1) })])));
        }
    }

    [Fact]
    public void ChildCountOverflowIsRejectedBeforeExecution()
    {
        var model = Model();
        var parent = model.Entities.Single(e => e.Name == "Customer");
        var child = model.Entities.Single(e => e.Name == "Order");
        Assert.Throws<OverflowException>(() => GenerationPlan.Create(model, new("target", [
            new(parent.Id, long.MaxValue), new(child.Id, 1, Parent: new(parent.Id, "CustomerId"))])));
    }
}
