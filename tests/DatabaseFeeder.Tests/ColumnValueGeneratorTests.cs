using DatabaseFeeder.Backend.Generation;
using DatabaseFeeder.Backend.Model;
using DatabaseFeeder.Tests.Fixtures;
using DatabaseFeeder.Tests.Mock;

namespace DatabaseFeeder.Tests;

public sealed class ColumnValueGeneratorTests
{
    [Fact]
    public void KeysAreUniqueAcrossRowsTablesAndRunsAndStableForARow()
    {
        var model = TestModel.Create();
        var keys = new HashSet<Guid>();

        for (var run = 0; run < 2; run++)
            foreach (var entity in model.Entities)
            {
                var table = Assert.Single(GenerationPlanner.CreatePlan(model, new("target", [new(entity.Id, 1000)], [])));
                var primaryKey = entity.Properties.Single(property => property.IsPrimaryKey).Name;

                for (var row = 0; row < 1000; row++)
                {
                    var key = Assert.IsType<Guid>(TestModel.GenerateValue(table, primaryKey, row));
                    Assert.True(keys.Add(key));
                    Assert.Equal(key, TestModel.GenerateValue(table, primaryKey, row));
                }
            }
    }

    [Fact]
    public void RandomValuesRespectMappedBoundsAndDefinedEnums()
    {
        using var context = new BoundedContext();
        var model = FeederModel.FromContext(context);
        var table = Assert.Single(GenerationPlanner.CreatePlan(model, new("target", [new(model.Entities.Single().Id, 1000)], [])));

        for (var row = 0; row < 1000; row++)
        {
            Assert.InRange(Assert.IsType<string>(TestModel.GenerateValue(table, "Name", row)).Length, 1, 3);
            Assert.InRange(Assert.IsType<byte[]>(TestModel.GenerateValue(table, "Payload", row)).Length, 1, 5);
            var amount = Assert.IsType<decimal>(TestModel.GenerateValue(table, "Amount", row));
            Assert.InRange(amount, 0m, 0.99m);
            Assert.Equal(amount, decimal.Round(amount, 2));
            Assert.InRange(Assert.IsType<string>(TestModel.GenerateValue(table, "Code", row)).Length, 1, 10);
            Assert.InRange(Assert.IsType<decimal>(TestModel.GenerateValue(table, "Rate", row)), 0m, 999.99m);
            Assert.True(Enum.IsDefined(Assert.IsType<OrderStatus>(TestModel.GenerateValue(table, "Status", row))));
        }
    }
}
