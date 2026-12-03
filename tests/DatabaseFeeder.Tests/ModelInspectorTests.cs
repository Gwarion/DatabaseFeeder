using DatabaseFeeder.Mock;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Tests;

public sealed class ModelInspectorTests
{
    private static MockDbContext Context() => new(new DbContextOptionsBuilder<MockDbContext>()
        .UseSqlServer("Server=localhost;Database=metadata_only;Integrated Security=true;TrustServerCertificate=true").Options);

    [Fact]
    public void ModelCanBeSerializedForBrowserWithoutEfInternalMetadata()
    {
        using var context = Context();
        var json = System.Text.Json.JsonSerializer.Serialize(ModelInspector.Inspect(context.Model),
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        using var document = System.Text.Json.JsonDocument.Parse(json);
        var entities = document.RootElement.GetProperty("entities");
        Assert.Equal(4, entities.GetArrayLength());
        foreach (var entity in entities.EnumerateArray())
        {
            foreach (var property in entity.GetProperty("properties").EnumerateArray())
            {
                Assert.False(property.TryGetProperty("property", out _));
                Assert.True(property.TryGetProperty("column", out _));
            }
        }
    }

    [Fact]
    public void FinalizedModelPreservesInheritedAndConfiguredColumnMappings()
    {
        using var context = Context();
        var model = ModelInspector.Inspect(context.Model);

        Assert.Equal(4, model.Entities.Count);
        Assert.All(model.Entities, entity =>
        {
            Assert.Equal("sample", entity.Schema);
            var key = Assert.Single(entity.Properties, p => p.PrimaryKey);
            Assert.Equal("GUID", key.Column);
            Assert.False(key.Generated);
            Assert.True(Assert.Single(entity.Properties, p => p.Name == "InternalId").Generated);
            Assert.Contains(entity.Properties, p => p.Name == "CreatedAt");
        });
        var customer = Assert.Single(model.Entities, e => e.Name == "Customer");
        Assert.Equal("Customers", customer.Table);
        Assert.Equal("DisplayName", Assert.Single(customer.Properties, p => p.Name == "Name").Column);
    }

    [Fact]
    public void EnumIncludesDefinedValuesAndRetainsSqlProviderConversion()
    {
        using var context = Context();
        var order = ModelInspector.Inspect(context.Model).Entities.Single(e => e.Name == "Order");
        var status = order.Properties.Single(p => p.Name == "Status");

        Assert.Equal(["Pending", "Processing", "Complete"], status.EnumValues);
        Assert.Equal(typeof(byte), status.Property.GetTypeMapping().Converter!.ProviderClrType);
        Assert.Equal((byte)3, status.Property.GetTypeMapping().Converter!.ConvertToProvider(OrderStatus.Complete));
    }

    [Fact]
    public void BothConfiguredAndScalarNamingRelationshipsAreSuggested()
    {
        using var context = Context();
        var model = ModelInspector.Inspect(context.Model);
        string Id(string name) => model.Entities.Single(e => e.Name == name).Id;

        Assert.Contains(new RelationshipMetadata(Id("Order"), "CustomerId", Id("Customer")), model.Relationships);
        Assert.Contains(new RelationshipMetadata(Id("OrderLine"), "OrderId", Id("Order")), model.Relationships);
        Assert.Contains(new RelationshipMetadata(Id("OrderLine"), "ProductId", Id("Product")), model.Relationships);
    }
}
