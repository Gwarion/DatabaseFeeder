using DatabaseFeeder.Mock;
using DatabaseFeeder.WebApp.Models;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Tests;

public sealed class FeederModelResponseTests
{
    [Fact]
    public void ModelCanBeSerializedForBrowserWithoutEfInternalMetadata()
    {
        using var context = new MockDbContext(new DbContextOptionsBuilder<MockDbContext>()
            .UseSqlServer("Server=localhost;Database=metadata_only;Integrated Security=true").Options);
        var json = System.Text.Json.JsonSerializer.Serialize(FeederModelResponse.FromModel(ModelInspector.Inspect(context.Model)),
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        using var document = System.Text.Json.JsonDocument.Parse(json);
        var entities = document.RootElement.GetProperty("entities");
        Assert.Equal(7, entities.GetArrayLength());
        foreach (var entity in entities.EnumerateArray())
        {
            Assert.False(entity.TryGetProperty("hasUnsupportedMapping", out _));
            foreach (var property in entity.GetProperty("properties").EnumerateArray())
            {
                Assert.False(property.TryGetProperty("property", out _));
                Assert.True(property.TryGetProperty("column", out _));
            }
        }
    }
}

