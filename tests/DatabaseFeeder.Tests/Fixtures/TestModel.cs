using DatabaseFeeder.Backend.Enums;
using DatabaseFeeder.Backend.Generation;
using DatabaseFeeder.Backend.Generation.Requests;
using DatabaseFeeder.Backend.Model;
using DatabaseFeeder.DependencyInjection;
using DatabaseFeeder.Tests.Mock;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Tests.Fixtures;

internal static class TestModel
{
    public const string MetadataOnlyConnection = "Server=localhost;Database=metadata_only;Integrated Security=true";

    public static FeederModel Create(Action<DatabaseFeederOptions<MockDbContext>>? configure = null)
    {
        var options = new DatabaseFeederOptions<MockDbContext>();
        configure?.Invoke(options);

        using var context = new MockDbContext(new DbContextOptionsBuilder<MockDbContext>().UseSqlServer(MetadataOnlyConnection).Options);
        return ValueGeneratorBinder.Bind(FeederModel.FromContext(context), options.Generators);
    }

    public static EntityMetadata Named(this FeederModel model, string name) => model.Entities.Single(entity => entity.Name == name);

    public static List<RelationshipRequest> OwnershipGraph(FeederModel model, int minimum = 0, int maximum = 5) =>
    [
        new(model.Named("Account").Id, "UserId", model.Named("User").Id, RelationshipKind.Quantity, minimum, maximum),
        new(model.Named("Computer").Id, "AccountId", model.Named("Account").Id, RelationshipKind.Quantity, minimum, maximum),
        new(model.Named("Computer").Id, "UserId", model.Named("User").Id, RelationshipKind.Ancestor)
    ];

    public static object GenerateValue(TablePlan table, string property, int row, bool foreignKeysEnforced = false) =>
        ColumnValueGenerator.For(table.Entity.Properties.Single(item => item.Name == property), table, foreignKeysEnforced)(row);

    public static Guid[] GenerateGuidColumn(TablePlan table, string property) =>
        [.. Enumerable.Range(0, table.RowCount).Select(row => Assert.IsType<Guid>(GenerateValue(table, property, row)))];
}
