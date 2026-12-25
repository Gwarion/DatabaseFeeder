using DatabaseFeeder.Backend.Enums;
using DatabaseFeeder.Backend.Execution;
using DatabaseFeeder.Backend.Generation;
using DatabaseFeeder.Backend.Generation.Requests;
using DatabaseFeeder.Backend.Model;
using DatabaseFeeder.Tests.Fixtures;
using DatabaseFeeder.Tests.Mock;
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
        var model = FeederModel.FromContext(context);
        var customer = model.Named("Customer");
        var order = model.Named("Order");
        var plan = GenerationPlanner.CreatePlan(model, new(database.Name, [
            new(order.Id, 1),
            new(customer.Id, 1700)], [new(order.Id, "CustomerId", customer.Id, RelationshipKind.Quantity, 3, 3)]));
        long written = 0;
        await SqlTableWriter.WriteAsync(model, new(database.Name, [], []), plan, n => written += n, CancellationToken.None);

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
        await SqlTableWriter.WriteAsync(model, new(database.Name, [], []), append, _ => { }, CancellationToken.None);
        Assert.Equal(1701, await context.Customers.CountAsync());
        Assert.Equal(1701, await context.Customers.Select(c => c.InternalId).Distinct().CountAsync());
    }

    [SqlServerFact]
    public async Task EnforcedForeignKeysFailBeforeInsertingWhenUnlinkedAndInsertWhenLinked()
    {
        await using var database = new SqlTestDatabase();
        await database.InitializeAsync();
        var context = database.Context;
        var model = FeederModel.FromContext(context, database.ConnectionString) with { EnforceForeignKeys = true };
        var customer = model.Named("Customer");
        var order = model.Named("Order");

        var unlinked = await RunAsync(new(database.Name, [new(order.Id, 5)], []));
        Assert.Equal(RunStatus.Failed, unlinked.Status);
        Assert.Contains("Orders.CustomerId needs a link to Customers", unlinked.Error);
        Assert.Equal(0, await context.Orders.CountAsync());

        var linked = await RunAsync(new(database.Name, [new(order.Id, 5), new(customer.Id, 2)],
            [new(order.Id, "CustomerId", customer.Id, RelationshipKind.Random)]));
        Assert.Equal(RunStatus.Completed, linked.Status);
        Assert.Equal(5, await context.Orders.CountAsync());
        Assert.Equal(2, await context.Customers.CountAsync(c => c.ReferredById == null));

        async Task<RunProgress> RunAsync(RunRequest request)
        {
            var coordinator = new RunCoordinator(model);
            coordinator.Start(request);
            while (!coordinator.Current.IsFinished)
                await Task.Delay(50);
            return coordinator.Current;
        }
    }

    [SqlServerFact]
    public async Task ExistingRowsLinkReferencesRowsAlreadyInTheUnselectedParent()
    {
        await using var database = new SqlTestDatabase();
        await database.InitializeAsync();
        var context = database.Context;
        var model = FeederModel.FromContext(context, database.ConnectionString) with { EnforceForeignKeys = true };
        var customer = model.Named("Customer");
        var order = model.Named("Order");
        List<RelationshipRequest> relationships = [new(order.Id, "CustomerId", customer.Id, RelationshipKind.Existing)];

        var emptyParent = await RunAsync(model, new(database.Name, [new(order.Id, 5)], relationships));
        Assert.Equal(RunStatus.Failed, emptyParent.Status);
        Assert.Contains("Customers is empty", emptyParent.Error);

        Assert.Equal(RunStatus.Completed, (await RunAsync(model, new(database.Name, [new(customer.Id, 3)], []))).Status);
        Assert.Equal(RunStatus.Completed, (await RunAsync(model, new(database.Name, [new(order.Id, 40)], relationships))).Status);

        Assert.Equal(40, await context.Orders.CountAsync());
        Assert.Equal(40, await context.Orders.Join(context.Customers, o => o.CustomerId, c => c.Guid, (o, c) => o.Guid).CountAsync());
        Assert.Equal(3, await context.Customers.CountAsync());
    }

    [SqlServerFact]
    public async Task SelfLinkSatisfiesTheForeignKeyAcrossBatches()
    {
        await using var database = new SqlTestDatabase();
        await database.InitializeAsync();
        var context = database.Context;
        var model = FeederModel.FromContext(context, database.ConnectionString) with { EnforceForeignKeys = true };
        var customer = model.Named("Customer");

        var run = await RunAsync(model, new(database.Name, [new(customer.Id, 12_000)],
            [new(customer.Id, "ReferredById", customer.Id, RelationshipKind.Random)]));

        Assert.Equal(RunStatus.Completed, run.Status);
        Assert.Equal(12_000, await context.Customers.Join(context.Customers, c => c.ReferredById, r => r.Guid, (c, r) => c.Guid).CountAsync());
    }

    private static async Task<RunProgress> RunAsync(FeederModel model, RunRequest request)
    {
        var coordinator = new RunCoordinator(model);
        coordinator.Start(request);
        while (!coordinator.Current.IsFinished)
            await Task.Delay(50);
        return coordinator.Current;
    }

    [SqlServerFact]
    public async Task CustomGeneratorsAreWrittenThroughValueConvertersAndOtherColumnsStayRandom()
    {
        await using var database = new SqlTestDatabase();
        await database.InitializeAsync();
        var context = database.Context;
        var model = TestModel.Create(feeder => feeder
            .UsePropertyValueGenerator((Order o) => o.Status, value => value.Row % 2 == 0 ? OrderStatus.Complete : OrderStatus.Pending)
            .UsePropertyValueGenerator((Order o) => o.Total, () => 12.34m)) with { ConnectionString = database.ConnectionString };
        var order = model.Named("Order");
        var plan = GenerationPlanner.CreatePlan(model, new(database.Name, [new(order.Id, 10)], []));

        await SqlTableWriter.WriteAsync(model, new(database.Name, [], []), plan, _ => { }, CancellationToken.None);

        Assert.Equal(5, await context.Orders.CountAsync(o => o.Status == OrderStatus.Complete));
        Assert.Equal(5, await context.Orders.CountAsync(o => o.Status == OrderStatus.Pending));
        Assert.Equal(10, await context.Orders.CountAsync(o => o.Total == 12.34m));
        Assert.Equal(10, await context.Orders.Select(o => o.CreatedAt).Distinct().CountAsync());
    }

    [SqlServerFact]
    public async Task EmptyRunDeletesOnlyAndReportsDeletedRows()
    {
        await using var database = new SqlTestDatabase();
        await database.InitializeAsync();
        var context = database.Context;
        var model = FeederModel.FromContext(context, database.ConnectionString);
        var customer = model.Named("Customer");
        var order = model.Named("Order");
        var relationships = new List<RelationshipRequest> { new(order.Id, "CustomerId", customer.Id, RelationshipKind.Quantity, 3, 3) };
        await SqlTableWriter.WriteAsync(model, new(database.Name, [], []),
            GenerationPlanner.CreatePlan(model, new(database.Name, [new(customer.Id, 20), new(order.Id, 1)], relationships)), _ => { }, CancellationToken.None);

        var coordinator = new RunCoordinator(model);
        Assert.NotNull(coordinator.Start(new(database.Name, [new(order.Id, 999), new(customer.Id, 999)], [], Mode: RunMode.Empty)));
        while (!coordinator.Current!.IsFinished)
            await Task.Delay(50);

        var finished = coordinator.Current;
        Assert.Equal(RunStatus.Completed, finished.Status);
        Assert.Equal(RunPhase.Deleting, finished.Phase);
        Assert.Equal(80, finished.RowsDeleted);
        Assert.Equal(80, finished.RowsToDelete);
        Assert.Equal(0, finished.RowsInserted);
        Assert.Equal(0, finished.RowsToInsert);
        Assert.Equal(0, await context.Orders.CountAsync());
        Assert.Equal(0, await context.Customers.CountAsync());
    }

    [SqlServerFact]
    public async Task EmptyingAParentIgnoresTheUnselectedTablesThatStillReferenceIt()
    {
        await using var database = new SqlTestDatabase();
        await database.InitializeAsync();
        var context = database.Context;
        var model = FeederModel.FromContext(context, database.ConnectionString) with { EnforceForeignKeys = true };
        var customer = model.Named("Customer");
        var order = model.Named("Order");
        Assert.Equal(RunStatus.Completed, (await RunAsync(model, new(database.Name, [new(customer.Id, 2), new(order.Id, 1)],
            [new(order.Id, "CustomerId", customer.Id, RelationshipKind.Quantity, 3, 3)]))).Status);

        var emptied = await RunAsync(model, new(database.Name, [new(customer.Id, 1)], [], Mode: RunMode.Empty));

        Assert.Equal(RunStatus.Completed, emptied.Status);
        Assert.Equal(0, await context.Customers.CountAsync());
        Assert.Equal(6, await context.Orders.CountAsync());
        Assert.Equal(0, await context.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.foreign_keys WHERE is_disabled = 1").SingleAsync());
    }

    [SqlServerFact]
    public async Task ReferenceCycleIsEmptiedWhateverTheOrder()
    {
        await using var database = new SqlTestDatabase();
        await database.InitializeAsync();
        var context = database.Context;
        var model = FeederModel.FromContext(context, database.ConnectionString) with { EnforceForeignKeys = true };
        var customer = model.Named("Customer");
        var order = model.Named("Order");
        Assert.Equal(RunStatus.Completed, (await RunAsync(model, new(database.Name, [new(customer.Id, 4), new(order.Id, 1)],
            [new(order.Id, "CustomerId", customer.Id, RelationshipKind.Quantity, 3, 3)]))).Status);
        await context.Database.ExecuteSqlRawAsync("UPDATE sample.Customers SET FavoriteOrderId = (SELECT TOP 1 Guid FROM sample.Orders o WHERE o.CustomerId = Customers.Guid)");
        Assert.Equal(4, await context.Customers.CountAsync(c => c.FavoriteOrderId != null));

        var emptied = await RunAsync(model, new(database.Name, [new(customer.Id, 1), new(order.Id, 1)], [], Mode: RunMode.Empty));

        Assert.Equal(RunStatus.Completed, emptied.Status);
        Assert.Equal(0, await context.Orders.CountAsync());
        Assert.Equal(0, await context.Customers.CountAsync());
    }

    [SqlServerFact]
    public async Task DeleteAllRowsEmptiesTheSelectedTablesInRequestOrderAndReportsProgress()
    {
        await using var database = new SqlTestDatabase();
        await database.InitializeAsync();
        var context = database.Context;
        var model = FeederModel.FromContext(context);
        var customer = model.Named("Customer");
        var order = model.Named("Order");
        var plan = GenerationPlanner.CreatePlan(model, new(database.Name, [new(customer.Id, 10), new(order.Id, 1)],
            [new(order.Id, "CustomerId", customer.Id, RelationshipKind.Quantity, 3, 3)]));
        await SqlTableWriter.WriteAsync(model, new(database.Name, [], []), plan, _ => { }, CancellationToken.None);

        var progress = new List<DeleteProgress>();
        var request = new RunRequest(database.Name, [new(customer.Id, 0), new(order.Id, 0)], [], Mode: RunMode.Empty);
        await SqlTableCleaner.ExecuteDeleteAsync(model, request, progress.Add, CancellationToken.None);

        Assert.Equal(0, await context.Customers.CountAsync());
        Assert.Equal(0, await context.Orders.CountAsync());
        Assert.Equal(["Customers", "Customers", "Orders", "Orders"], progress.Select(step => step.Table));
        Assert.Equal(40, progress[^1].RowsDeleted);
        Assert.All(progress, step => Assert.Equal(40, step.RowsToDelete));
    }
}
