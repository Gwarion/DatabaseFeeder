using DatabaseFeeder.Mock;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Tests;

public sealed class RandomValueGeneratorTests
{
    [Fact]
    public void KeysAreUniqueAcrossRowsTablesAndRuns()
    {
        using var context = Context();
        var model = ModelInspector.Inspect(context.Model);
        var keys = new HashSet<Guid>();
        foreach (var runId in new[] { Guid.NewGuid(), Guid.NewGuid() })
        {
            foreach (var entity in model.Entities)
            {
                var table = new PlannedTable(entity, new(entity.Id, 1000), 1000);
                var factory = RandomValueGenerator.CreateFactory(entity.Properties.Single(p => p.PrimaryKey), table, runId, new Random(42));
                for (var row = 0; row < 1000; row++)
                {
                    var key = Assert.IsType<Guid>(factory(row));
                    Assert.NotEqual(Guid.Empty, key);
                    Assert.True(keys.Add(key));
                    Assert.Equal(key, factory(row));
                }
            }
        }
    }

    [Fact]
    public void ChildKeysMatchGeneratedParentKeysForEveryGroup()
    {
        using var context = Context();
        var model = ModelInspector.Inspect(context.Model);
        var customer = model.Entities.Single(e => e.Name == "Customer");
        var order = model.Entities.Single(e => e.Name == "Order");
        var runId = Guid.NewGuid();
        var parent = new PlannedTable(customer, new(customer.Id, 10), 10);
        var child = new PlannedTable(order, new(order.Id, 1, new(customer.Id, "CustomerId", 4)), 40);
        var parentKey = RandomValueGenerator.CreateFactory(customer.Properties.Single(p => p.PrimaryKey), parent, runId, new Random(42));
        var foreignKey = RandomValueGenerator.CreateFactory(order.Properties.Single(p => p.Name == "CustomerId"), child, runId, new Random(42));

        for (var row = 0; row < 40; row++)
        {
            Assert.Equal(parentKey(row / 4), foreignKey(row));
        }
    }

    [Fact]
    public void RandomValuesRespectMappedBoundsAndDefinedEnums()
    {
        using var context = new BoundedContext();
        var entity = Assert.Single(ModelInspector.Inspect(context.Model).Entities);
        var table = new PlannedTable(entity, new(entity.Id, 1000), 1000);
        var runId = Guid.NewGuid();
        var factories = entity.Properties.ToDictionary(p => p.Name,
            p => RandomValueGenerator.CreateFactory(p, table, runId, new Random(42)));

        for (var row = 0; row < 1000; row++)
        {
            Assert.InRange(Assert.IsType<string>(factories["Name"](row)).Length, 1, 3);
            Assert.InRange(Assert.IsType<byte[]>(factories["Payload"](row)).Length, 1, 5);
            var amount = Assert.IsType<decimal>(factories["Amount"](row));
            Assert.InRange(amount, 0m, 0.99m);
            Assert.Equal(amount, decimal.Round(amount, 2));
            Assert.True(Enum.IsDefined(Assert.IsType<OrderStatus>(factories["Status"](row))));
        }
    }

    private static MockDbContext Context() => new(new DbContextOptionsBuilder<MockDbContext>()
        .UseSqlServer("Server=localhost;Database=metadata_only;Integrated Security=true").Options);

    private sealed class BoundedContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder options) =>
            options.UseSqlServer("Server=localhost;Database=metadata_only;Integrated Security=true");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var entity = modelBuilder.Entity<BoundedEntity>();
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(3);
            entity.Property(e => e.Payload).HasMaxLength(5);
            entity.Property(e => e.Amount).HasPrecision(2, 2);
            entity.Property(e => e.Status).HasConversion<byte>();
        }
    }

    private sealed class BoundedEntity
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public byte[] Payload { get; set; } = [];
        public decimal Amount { get; set; }
        public OrderStatus Status { get; set; }
    }
}
