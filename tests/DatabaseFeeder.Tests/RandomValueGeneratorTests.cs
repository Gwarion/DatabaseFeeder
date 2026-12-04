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
                var table = Assert.Single(GenerationPlan.Create(model, new("target", [new(entity.Id, 1000)])));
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
        var plan = GenerationPlan.Create(model, new("target", [new(customer.Id, 10), new(order.Id, 1)],
            [new(order.Id, "CustomerId", customer.Id, true, 4, 4)]), runId);
        var parent = plan[0];
        var child = plan[1];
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
        var model = ModelInspector.Inspect(context.Model);
        var entity = Assert.Single(model.Entities);
        var table = Assert.Single(GenerationPlan.Create(model, new("target", [new(entity.Id, 1000)])));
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
}

