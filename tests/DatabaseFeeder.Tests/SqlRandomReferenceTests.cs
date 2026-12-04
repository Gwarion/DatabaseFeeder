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
        var model = ModelInspector.Inspect(context.Model);
        var customer = model.Entity("Customer").Id;
        var order = model.Entity("Order").Id;
        var product = model.Entity("Product").Id;
        var line = model.Entity("OrderLine").Id;
        var runId = Guid.NewGuid();
        var plan = GenerationPlan.Create(model, new(database.Name,
            [new(line, 1), new(order, 1), new(product, 17), new(customer, 1000)],
            [new(order, "CustomerId", customer, true, 2, 2), new(line, "OrderId", order, true, 3, 3),
             new(line, "ProductId", product, false, ReferenceMode: "random")]), runId);
        var writer = new SqlBulkWriter(new StubFeederMetadata(model, database.ConnectionString));
        await writer.WriteAsync(runId, database.Name, plan, _ => { }, CancellationToken.None);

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
