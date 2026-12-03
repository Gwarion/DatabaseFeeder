using System.Text.Json;
using DatabaseFeeder.Mock;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Tests;

public sealed class RandomValueGeneratorTests
{
    private static PropertyMetadata Property(string entity, string property)
    {
        using var context = new MockDbContext(new DbContextOptionsBuilder<MockDbContext>()
            .UseSqlServer("Server=localhost;Database=metadata_only;Integrated Security=true;TrustServerCertificate=true").Options);
        return ModelInspector.Inspect(context.Model).Entities.Single(e => e.Name == entity).Properties.Single(p => p.Name == property);
    }

    [Fact]
    public void GuidDerivationIsStableAndSeparatesEntitiesRowsAndRuns()
    {
        var run = Guid.NewGuid();
        var first = RandomValueGenerator.GetGuid(run, "Customer", 0);
        Assert.Equal(first, RandomValueGenerator.GetGuid(run, "Customer", 0));
        Assert.NotEqual(first, RandomValueGenerator.GetGuid(run, "Customer", 1));
        Assert.NotEqual(first, RandomValueGenerator.GetGuid(run, "Order", 0));
        Assert.NotEqual(first, RandomValueGenerator.GetGuid(Guid.NewGuid(), "Customer", 0));
        Assert.Equal(10_000, Enumerable.Range(0, 10_000).Select(i => RandomValueGenerator.GetGuid(run, "Customer", i)).Distinct().Count());
    }

    [Theory]
    [InlineData("\"complete\"")]
    [InlineData("3")]
    public void DefinedEnumsCanBeFixedByNameOrNumber(string json)
    {
        Assert.Equal(OrderStatus.Complete,
            RandomValueGenerator.ParseFixed(Property("Order", "Status"), JsonSerializer.Deserialize<JsonElement>(json)));
    }

    [Theory]
    [InlineData("999")]
    [InlineData("4294967297")]
    [InlineData("\"Unknown\"")]
    public void UndefinedAndOverflowingEnumValuesAreRejected(string json)
    {
        Assert.Throws<ArgumentException>(() => RandomValueGenerator.ParseFixed(
            Property("Order", "Status"), JsonSerializer.Deserialize<JsonElement>(json)));
    }

    [Fact]
    public void FixedStringCannotExceedMappedLength()
    {
        var name = Property("Customer", "Name");
        Assert.Equal(new string('x', 120), RandomValueGenerator.ParseFixed(name, JsonSerializer.SerializeToElement(new string('x', 120))));
        Assert.Throws<ArgumentException>(() => RandomValueGenerator.ParseFixed(name, JsonSerializer.SerializeToElement(new string('x', 121))));
    }

    [Fact]
    public void RequiredValueCannotBeNull()
    {
        Assert.Throws<ArgumentException>(() => RandomValueGenerator.ParseFixed(
            Property("Customer", "Name"), JsonSerializer.SerializeToElement<object?>(null)));
    }
}
