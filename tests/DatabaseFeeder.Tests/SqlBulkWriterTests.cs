using DatabaseFeeder.Mock;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Tests;

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("FEEDER_TEST_CONNECTION_STRING")))
        {
            Skip = "Set FEEDER_TEST_CONNECTION_STRING to a SQL Server connection with CREATE DATABASE permission.";
        }
    }
}

public sealed class SqlBulkWriterTests
{
    [SqlServerFact]
    public async Task BulkInsertPreservesMappedValuesGeneratedIdentityAndParentLinksAcrossBatchesAndAppends()
    {
        // Never modify an existing database: each run creates and drops its own unique catalog.
        var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("FEEDER_TEST_CONNECTION_STRING")!)
        {
            InitialCatalog = "DatabaseFeederTests_" + Guid.NewGuid().ToString("N")
        };
        await using var context = new MockDbContext(new DbContextOptionsBuilder<MockDbContext>()
            .UseSqlServer(connection.ConnectionString).Options);
        var created = false;
        try
        {
            created = await context.Database.EnsureCreatedAsync();
            Assert.True(created);
            var model = ModelInspector.Inspect(context.Model);
            var customer = model.Entities.Single(e => e.Name == "Customer");
            var order = model.Entities.Single(e => e.Name == "Order");
            var plan = GenerationPlan.Create(model, new(connection.InitialCatalog, [
                new(order.Id, 1, new(customer.Id, "CustomerId")),
                new(customer.Id, 1700)]));
            var writer = new SqlBulkWriter(new Metadata(model, connection.ConnectionString));
            long written = 0;
            await writer.WriteAsync(Guid.NewGuid(), connection.InitialCatalog, plan, n => written += n, CancellationToken.None);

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

            var append = GenerationPlan.Create(model, new(connection.InitialCatalog, [new(customer.Id, 1)]));
            await writer.WriteAsync(Guid.NewGuid(), connection.InitialCatalog, append, _ => { }, CancellationToken.None);
            Assert.Equal(1701, await context.Customers.CountAsync());
            Assert.Equal(1701, await context.Customers.Select(c => c.InternalId).Distinct().CountAsync());
        }
        finally
        {
            if (created)
            {
                await context.Database.EnsureDeletedAsync();
            }
        }
    }

    private sealed record Metadata(FeederModel Model, string ConnectionString) : IFeederMetadata
    {
        public FeederModel GetModel() => Model;
        public string GetConnectionString() => ConnectionString;
    }
}
