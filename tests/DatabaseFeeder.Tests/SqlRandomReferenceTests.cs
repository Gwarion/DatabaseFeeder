using DatabaseFeeder.Backend.Enums;
using DatabaseFeeder.Backend.Execution;
using DatabaseFeeder.Backend.Generation;
using DatabaseFeeder.Backend.Model;
using DatabaseFeeder.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Tests;

public sealed class SqlRandomReferenceTests
{
    [SqlServerFact]
    public async Task OrderLinesReferenceGeneratedOrdersAndIndependentProductsAcrossBatches()
    {
        await using var database = new SqlTestDatabase();
        await database.InitializeAsync();
        var context = database.Context;
        var model = FeederModel.FromContext(context);
        var customer = model.Named("Customer").Id;
        var order = model.Named("Order").Id;
        var product = model.Named("Product").Id;
        var line = model.Named("OrderLine").Id;
        var plan = GenerationPlanner.CreatePlan(model, new(database.Name,
            [new(line, 1), new(order, 1), new(product, 17), new(customer, 1000)],
            [new(order, "CustomerId", customer, RelationshipKind.Quantity, 2, 2), new(line, "OrderId", order, RelationshipKind.Quantity, 3, 3),
             new(line, "ProductId", product, RelationshipKind.Random)]));
        await SqlTableWriter.WriteAsync(model, new(database.Name, [], []), plan, _ => { }, CancellationToken.None);

        Assert.Equal(6000, await context.OrderLines.CountAsync());
        Assert.Equal(6000, await context.OrderLines.Join(context.Orders,
            child => child.OrderId, parent => parent.Guid, (child, parent) => child.Guid).CountAsync());
        Assert.Equal(6000, await context.OrderLines.Join(context.Products,
            child => child.ProductId, parent => parent.Guid, (child, parent) => child.Guid).CountAsync());
        Assert.Equal(17, await context.Products.CountAsync());
        Assert.All(await context.OrderLines.GroupBy(child => child.OrderId).Select(group => group.Count()).ToListAsync(), count => Assert.Equal(3, count));
        Assert.True(await context.OrderLines.Select(child => child.ProductId).Distinct().CountAsync() > 1);
    }
}
