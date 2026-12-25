using DatabaseFeeder.Backend.Enums;
using DatabaseFeeder.Backend.Execution;
using DatabaseFeeder.Backend.Generation;
using DatabaseFeeder.Backend.Model;
using DatabaseFeeder.DependencyInjection;
using DatabaseFeeder.Tests.Fixtures;
using DatabaseFeeder.Tests.Mock;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Tests;

public sealed class CustomValueGeneratorTests
{
    [Fact]
    public void ConfiguredPropertiesUseTheirGeneratorAndEveryOtherPropertyStaysRandom()
    {
        var model = TestModel.Create(feeder => feeder
            .UsePropertyValueGenerator((Customer c) => c.Name, value => $"customer-{value.Row}-of-{value.RowCount}")
            .UsePropertyValueGenerator((Product p) => p.Price, () => 42.5m));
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
            .UsePropertyValueGenerator((EntityBase e) => e.CreatedAt, () => fixedDate)
            .UsePropertyValueGenerator((Order o) => o.CreatedAt, () => fixedDate.AddDays(1)));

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
        var model = TestModel.Create(feeder => feeder.UsePropertyValueGenerator((Order o) => o.CustomerId, () => known));
        var order = model.Named("Order");
        var customer = model.Named("Customer");

        var alone = Assert.Single(GenerationPlanner.CreatePlan(model, new("target", [new(order.Id, 5)], [])));
        Assert.All(TestModel.GenerateGuidColumn(alone, "CustomerId"), key => Assert.Equal(known, key));

        var linked = GenerationPlanner.CreatePlan(model, new("target", [new(customer.Id, 2), new(order.Id, 1)],
            [new(order.Id, "CustomerId", customer.Id, RelationshipKind.Quantity, 3, 3)]));
        var customers = linked.Single(table => table.Entity.Id == customer.Id).PrimaryKeys;
        Assert.All(TestModel.GenerateGuidColumn(linked.Single(table => table.Entity.Id == order.Id), "CustomerId"), key => Assert.Contains(key, customers));
    }

    [Fact]
    public void GeneratorReplacesASqlDefaultButNotAComputedColumn()
    {
        using var context = new BoundedContext();
        var model = FeederModel.FromContext(context);
        Assert.DoesNotContain(model.Entities.Single().WritableProperties, property => property.Name is "Active" or "UpdatedAt" or "Doubled");

        var options = new DatabaseFeederOptions<BoundedContext>().UsePropertyValueGenerator((BoundedEntity e) => e.Active, value => value.Row % 2 == 0);
        var writable = ValueGeneratorBinder.Bind(model, options.Generators).Entities.Single().WritableProperties.ToArray();
        Assert.Contains(writable, property => property.Name == "Active");
        Assert.DoesNotContain(writable, property => property.Name == "UpdatedAt");

        var computed = new DatabaseFeederOptions<BoundedContext>().UsePropertyValueGenerator((BoundedEntity e) => e.Doubled, () => 1);
        Assert.Throws<InvalidOperationException>(() => ValueGeneratorBinder.Bind(model, computed.Generators));
    }

    [SqlServerFact]
    public async Task ColumnSizesAndSqlDefaultsAreAcceptedBySqlServer()
    {
        var name = "DatabaseFeederTests_" + Guid.NewGuid().ToString("N");
        var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("FEEDER_TEST_CONNECTION_STRING")) { InitialCatalog = name }.ConnectionString;
        await using var context = new BoundedContext(connection);
        await context.Database.EnsureCreatedAsync();

        try
        {
            var options = new DatabaseFeederOptions<BoundedContext>().UsePropertyValueGenerator((BoundedEntity e) => e.Active, value => value.Row % 2 == 0);
            var model = ValueGeneratorBinder.Bind(FeederModel.FromContext(context, connection), options.Generators);
            var plan = GenerationPlanner.CreatePlan(model, new(name, [new(model.Entities.Single().Id, 1000)], []));
            await SqlTableWriter.WriteAsync(model, new(name, [], []), plan, _ => { }, CancellationToken.None);

            Assert.Equal(500, await context.Set<BoundedEntity>().CountAsync(e => e.Active));
            Assert.Equal(1000, await context.Set<BoundedEntity>().CountAsync(e => e.UpdatedAt > DateTime.UtcNow.AddHours(-1)));
        }
        finally { await context.Database.EnsureDeletedAsync(); }
    }

    [Fact]
    public void SelectorMustBeADirectProperty()
    {
        Assert.Throws<ArgumentException>(() => TestModel.Create(feeder => feeder
            .UsePropertyValueGenerator((Customer c) => c.Name.Length, () => 1)));
    }

    [Fact]
    public void NullForANonNullableColumnIsReportedWithThePropertyName()
    {
        var model = TestModel.Create(feeder => feeder.UsePropertyValueGenerator((Customer c) => c.Name, () => null!));
        var table = Assert.Single(GenerationPlanner.CreatePlan(model, new("target", [new(model.Named("Customer").Id, 1)], [])));

        Assert.Contains("Customer.Name", Assert.Throws<InvalidOperationException>(() => TestModel.GenerateValue(table, "Name", 0)).Message);
    }
}
