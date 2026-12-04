using Microsoft.EntityFrameworkCore;
namespace DatabaseFeeder.Tests;

internal static class TestModel
{
    public static FeederModel Create()
    {
        using var context = new DatabaseFeeder.Mock.MockDbContext(new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<DatabaseFeeder.Mock.MockDbContext>()
            .UseSqlServer("Server=localhost;Database=metadata_only;Integrated Security=true").Options);
        return ModelInspector.Inspect(context.Model);
    }

    public static EntityMetadata Entity(this FeederModel model, string name) => model.Entities.Single(e => e.Name == name);

    public static List<RelationshipRequest> OwnershipGraph(FeederModel model, int minimum = 0, int maximum = 5) =>
    [
        new(model.Entity("Account").Id, "UserId", model.Entity("User").Id, true, minimum, maximum),
        new(model.Entity("Computer").Id, "AccountId", model.Entity("Account").Id, true, minimum, maximum),
        new(model.Entity("Computer").Id, "UserId", model.Entity("User").Id, false)
    ];
}

