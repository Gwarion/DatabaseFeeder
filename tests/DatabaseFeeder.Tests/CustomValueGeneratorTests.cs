using DatabaseFeeder.Backend.Enums;
using DatabaseFeeder.Backend.Execution;
using DatabaseFeeder.Backend.Generation;
using DatabaseFeeder.Backend.Model;
using DatabaseFeeder.Tests.Fixtures;
using DatabaseFeeder.Tests.Mock;

namespace DatabaseFeeder.Tests;

public sealed class CustomValueGeneratorTests
{
    [Fact]
    public void ConfiguredPropertiesUseTheirGeneratorAndEveryOtherPropertyStaysRandom()
    {
        var model = TestModel.Create(feeder => feeder
            .Entity<Customer>(customer => customer.Property(c => c.Name, value => $"customer-{value.Row}-of-{value.RowCount}"))
            .Entity<Product>(product => product.Property(p => p.Price, () => 42.5m)));
        var customer = model.Named("Customer");
        var table = Assert.Single(GenerationPlanner.CreatePlan(model, new("target", [new(customer.Id, 3)], [])));

        Assert.Equal(["customer-0-of-3", "customer-1-of-3", "customer-2-of-3"], Enumerable.Range(0, 3).Select(row => TestModel.GenerateValue(table, "Name", row)));
        Assert.IsType<DateTime>(TestModel.GenerateValue(table, "CreatedAt", 0));
        Assert.Null(customer.Properties.Single(property => property.Name == "CreatedAt").CustomGenerator);

        var product = Assert.Single(GenerationPlanner.CreatePlan(model, new("target", [new(model.Named("Product").Id, 2)], [])));
        Assert.Equal(42.5m, TestModel.GenerateValue(product, "Price", 1));
        Assert.IsType<string>(TestModel.GenerateValue(product, "Name", 1));
    }

    [Fact]
    public void GeneratorOnABaseClassAppliesToEveryDerivedEntityAndADerivedOneWins()
    {
        var fixedDate = new DateTime(2020, 1, 1);
        var model = TestModel.Create(feeder => feeder
            .Entity<EntityBase>(entity => entity.Property(e => e.CreatedAt, () => fixedDate))
            .Entity<Order>(order => order.Property(o => o.CreatedAt, () => fixedDate.AddDays(1))));

        foreach (var entity in model.Entities)
        {
            var table = Assert.Single(GenerationPlanner.CreatePlan(model, new("target", [new(entity.Id, 1)], [])));
            Assert.Equal(entity.Name == "Order" ? fixedDate.AddDays(1) : fixedDate, TestModel.GenerateValue(table, "CreatedAt", 0));
        }
    }

    [Fact]
    public void ForeignKeyGeneratorIsUsedOnlyWhenTheRunDoesNotLinkIt()
    {
        var known = Guid.NewGuid();
        var model = TestModel.Create(feeder => feeder.Entity<Order>(order => order.Property(o => o.CustomerId, () => known)));
        var order = model.Named("Order");
        var customer = model.Named("Customer");

        var alone = Assert.Single(GenerationPlanner.CreatePlan(model, new("target", [new(order.Id, 5)], [])));
        Assert.All(TestModel.GenerateGuidColumn(alone, "CustomerId"), key => Assert.Equal(known, key));

        var linked = GenerationPlanner.CreatePlan(model, new("target", [new(customer.Id, 2), new(order.Id, 1)],
            [new(order.Id, "CustomerId", customer.Id, RelationshipKind.Quantity)]));
        var customers = linked.Single(table => table.Entity.Id == customer.Id).PrimaryKeys;
        Assert.All(TestModel.GenerateGuidColumn(linked.Single(table => table.Entity.Id == order.Id), "CustomerId"), key => Assert.Contains(key, customers));
    }

    [Fact]
    public void ShadowOrNamedPropertiesCanBeConfiguredByName()
    {
        var model = TestModel.Create(feeder => feeder.Entity<User>(user => user.Property("Name", value => $"named-{value.Row}")));
        var table = Assert.Single(GenerationPlanner.CreatePlan(model, new("target", [new(model.Named("User").Id, 1)], [])));

        Assert.Equal("named-0", TestModel.GenerateValue(table, "Name", 0));
    }

    [Fact]
    public void MisconfiguredGeneratorsFailWithEveryProblemListed()
    {
        var error = Assert.Throws<InvalidOperationException>(() => TestModel.Create(feeder => feeder
            .Entity<Customer>(customer => customer
                .Property(c => c.Guid, Guid.NewGuid)
                .Property(c => c.InternalId, () => 1)
                .Property("Missing", _ => 1))));

        Assert.Contains("Customer.Guid", error.Message);
        Assert.Contains("Customer.InternalId", error.Message);
        Assert.Contains("Customer.Missing", error.Message);
    }

    [Fact]
    public void SelectorMustBeADirectProperty()
    {
        Assert.Throws<ArgumentException>(() => TestModel.Create(feeder => feeder
            .Entity<Customer>(customer => customer.Property(c => c.Name.Length, () => 1))));
    }

    [Fact]
    public void NullForANonNullableColumnIsReportedWithThePropertyName()
    {
        var model = TestModel.Create(feeder => feeder.Entity<Customer>(customer => customer.Property(c => c.Name, () => null!)));
        var table = Assert.Single(GenerationPlanner.CreatePlan(model, new("target", [new(model.Named("Customer").Id, 1)], [])));

        Assert.Contains("Customer.Name", Assert.Throws<InvalidOperationException>(() => TestModel.GenerateValue(table, "Name", 0)).Message);
    }

    [Fact]
    public void TablesAreEmptiedChildrenFirstFromTheEfForeignKeysWhateverTheSelectionOrder()
    {
        var model = TestModel.Create();
        var order = DeletionOrder.For([model.Named("Customer"), model.Named("Product"), model.Named("Order")])
            .Select(step => step.Name)
            .ToList();

        Assert.Equal(3, order.Count);
        Assert.True(order.IndexOf("Orders") < order.IndexOf("Customers"));
    }

    [Fact]
    public void ReferenceCycleIsBrokenOnItsNullableSide()
    {
        var departments = new EntityMetadata("Department", "Department", "dbo", "Departments", []) { Parents = [new("User", IsRequired: false)] };
        var users = new EntityMetadata("User", "User", "dbo", "Users", []) { Parents = [new("Department", IsRequired: true)], IsSelfReferencing = true };

        var order = DeletionOrder.For([departments, users]);

        Assert.Equal(["Users", "Departments"], order.Select(step => step.Name));
        Assert.True(order[0].IsSelfReferencing);
    }
}
