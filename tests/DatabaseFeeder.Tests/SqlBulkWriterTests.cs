using DatabaseFeeder.Tests.Mock;
using DatabaseFeeder.Tests.Fixtures;
using DatabaseFeeder.Backend.Execution;
using DatabaseFeeder.Backend.Generation;
using DatabaseFeeder.Backend.Model;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Tests;

public sealed class SqlBulkWriterTests
{
    [SqlServerFact]
    public async Task BulkInsertPreservesMappedValuesGeneratedIdentityAndParentLinksAcrossBatchesAndAppends()
    {
        await using var database = new SqlTestDatabase();
        await database.InitializeAsync();
        var context = database.Context;
        var model = ModelInspector.Inspect(context.Model);
        var customer = model.Named("Customer");
        var order = model.Named("Order");
        var plan = GenerationPlanner.CreatePlan(model, new(database.Name, [
            new(order.Id, 1),
            new(customer.Id, 1700)], [new(order.Id, "CustomerId", customer.Id, RelationshipKind.Quantity)]));
        long written = 0;
        await SqlBulkWriter.WriteAsync(database.ConnectionString, plan, n => written += n, CancellationToken.None);

        Assert.Equal(6800, written);
        Assert.Equal(1700, await context.Customers.CountAsync());
        Assert.Equal(5100, await context.Orders.CountAsync());
        Assert.Equal(1700, await context.Customers.CountAsync(c => c.Name.Length > 0 && c.Name.Length <= 120 && c.InternalId > 0));
        Assert.Equal(5100, await context.Orders.CountAsync(o => o.InternalId > 0));
        var statuses = Enum.GetValues<OrderStatus>();
        Assert.Equal(5100, await context.Orders.CountAsync(o => statuses.Contains(o.Status)));
        Assert.All(await context.Orders.Select(o => o.Total).ToListAsync(), value => Assert.Equal(value, decimal.Round(value, 2)));
        Assert.Equal(5100, await context.Orders.Join(context.Customers, o => o.CustomerId, c => c.Guid, (o, c) => o.Guid).CountAsync());
        Assert.All(await context.Orders.GroupBy(o => o.CustomerId).Select(g => g.Count()).ToListAsync(), count => Assert.Equal(3, count));

        var append = GenerationPlanner.CreatePlan(model, new(database.Name, [new(customer.Id, 1)], []));
        await SqlBulkWriter.WriteAsync(database.ConnectionString, append, _ => { }, CancellationToken.None);
        Assert.Equal(1701, await context.Customers.CountAsync());
        Assert.Equal(1701, await context.Customers.Select(c => c.InternalId).Distinct().CountAsync());
    }

    [SqlServerFact]
    public async Task DeleteAllRowsEmptiesChildrenBeforeTheirEnforcedParents()
    {
        await using var database = new SqlTestDatabase();
        await database.InitializeAsync();
        var context = database.Context;
        var model = ModelInspector.Inspect(context.Model);
        var customer = model.Named("Customer");
        var order = model.Named("Order");
        var plan = GenerationPlanner.CreatePlan(model, new(database.Name, [new(customer.Id, 10), new(order.Id, 1)],
            [new(order.Id, "CustomerId", customer.Id, RelationshipKind.Quantity)]));
        await SqlBulkWriter.WriteAsync(database.ConnectionString, plan, _ => { }, CancellationToken.None);

        await SqlBulkWriter.DeleteAllRowsAsync(database.ConnectionString, plan, CancellationToken.None);

        Assert.Equal(0, await context.Customers.CountAsync());
        Assert.Equal(0, await context.Orders.CountAsync());
    }
}
