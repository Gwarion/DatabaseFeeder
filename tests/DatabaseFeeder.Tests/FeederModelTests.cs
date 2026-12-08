using DatabaseFeeder.Tests.Fixtures;
using DatabaseFeeder.Tests.Mock;

namespace DatabaseFeeder.Tests;

public sealed class FeederModelTests
{
    [Fact]
    public void FinalizedModelPreservesInheritedAndConfiguredColumnMappings()
    {
        var model = TestModel.Create();

        Assert.Equal(7, model.Entities.Count);
        Assert.All(model.Entities, entity =>
        {
            Assert.Equal("sample", entity.Schema);
            var key = Assert.Single(entity.Properties, property => property.IsPrimaryKey);
            Assert.Equal("GUID", key.Column);
            Assert.False(key.IsDatabaseGenerated);
            Assert.True(Assert.Single(entity.Properties, property => property.Name == "InternalId").IsDatabaseGenerated);
            Assert.Contains(entity.Properties, property => property.Name == "CreatedAt");
        });

        var customer = model.Named("Customer");
        Assert.Equal("Customers", customer.Table);
        Assert.Equal("DisplayName", Assert.Single(customer.Properties, property => property.Name == "Name").Column);
    }

    [Fact]
    public void EnumIncludesDefinedValuesAndRetainsSqlProviderConversion()
    {
        var status = TestModel.Create().Named("Order").Properties.Single(property => property.Name == "Status");

        Assert.Equal(["Pending", "Processing", "Complete"], status.EnumValues);
        Assert.Equal(typeof(byte), status.EfProperty.GetTypeMapping().Converter!.ProviderClrType);
        Assert.Equal((byte)3, status.EfProperty.GetTypeMapping().Converter!.ConvertToProvider(OrderStatus.Complete));
    }
}
