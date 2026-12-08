using DatabaseFeeder.Backend.Enums;
using DatabaseFeeder.Backend.Generation;
using DatabaseFeeder.Backend.Generation.Requests;
using DatabaseFeeder.Backend.Model;
using DatabaseFeeder.Tests.Fixtures;
using static DatabaseFeeder.Tests.Fixtures.TestModel;

namespace DatabaseFeeder.Tests;

public sealed class ReferenceGenerationTests
{
    private readonly FeederModel model = Create();

    [Fact]
    public void QuantityForeignKeysMatchTheirParentKeys()
    {
        var customer = model.Named("Customer").Id;
        var order = model.Named("Order").Id;
        var plan = GenerationPlanner.CreatePlan(model, new("target", [new(customer, 10), new(order, 1)],
            [new(order, "CustomerId", customer, RelationshipKind.Quantity, 4, 4)]));

        var customers = GenerateGuidColumn(plan[0], "Guid");
        var references = GenerateGuidColumn(plan[1], "CustomerId");

        for (var row = 0; row < references.Length; row++)
            Assert.Equal(customers[row / 4], references[row]);
    }

    [Fact]
    public void AncestorReferenceFollowsTheQuantityChain()
    {
        var request = new RunRequest("target",
            [new(model.Named("User").Id, 2049), new(model.Named("Account").Id, 1), new(model.Named("Computer").Id, 1)],
            OwnershipGraph(model));
        var plan = GenerationPlanner.CreatePlan(model, request);

        var users = GenerateGuidColumn(plan[0], "Guid").ToHashSet();
        var accountOwners = GenerateGuidColumn(plan[1], "Guid").Zip(GenerateGuidColumn(plan[1], "UserId")).ToDictionary(pair => pair.First, pair => pair.Second);
        var computerAccounts = GenerateGuidColumn(plan[2], "AccountId");
        var computerUsers = GenerateGuidColumn(plan[2], "UserId");

        Assert.All(accountOwners.Values, user => Assert.Contains(user, users));
        for (var row = 0; row < computerAccounts.Length; row++)
            Assert.Equal(accountOwners[computerAccounts[row]], computerUsers[row]);
    }

    [Fact]
    public void AncestorReferenceStaysConsistentUnderRandomAccess()
    {
        var plan = GenerationPlanner.CreatePlan(model, new("target",
            [new(model.Named("User").Id, 2049), new(model.Named("Account").Id, 1), new(model.Named("Computer").Id, 1)],
            OwnershipGraph(model)));
        var account = plan.Single(table => table.Entity.Name == "Account");
        var computer = plan.Single(table => table.Entity.Name == "Computer");
        var accountRows = GenerateGuidColumn(account, "Guid").Select((key, row) => (key, row)).ToDictionary(item => item.key, item => item.row);
        var rows = Enumerable.Range(0, computer.RowCount).ToArray();
        new Random(42).Shuffle(rows);

        foreach (var row in rows)
            Assert.Equal(
                GenerateValue(account, "UserId", accountRows[(Guid)GenerateValue(computer, "AccountId", row)]),
                GenerateValue(computer, "UserId", row));
    }

    [Fact]
    public void RandomReferencePicksGeneratedParentsWithoutChangingQuantity()
    {
        var order = model.Named("Order").Id;
        var product = model.Named("Product").Id;
        var line = model.Named("OrderLine").Id;
        var plan = GenerationPlanner.CreatePlan(model, new("target", [new(line, 999), new(order, 25), new(product, 7)],
            [new(line, "OrderId", order, RelationshipKind.Quantity, 3, 3), new(line, "ProductId", product, RelationshipKind.Random)]));

        var lines = plan.Single(table => table.Entity.Id == line);
        var products = GenerateGuidColumn(plan.Single(table => table.Entity.Id == product), "Guid").ToHashSet();
        var references = GenerateGuidColumn(lines, "ProductId");

        Assert.Equal(75, lines.RowCount);
        Assert.All(references, key => Assert.Contains(key, products));
        Assert.True(references.Distinct().Count() > 1);
    }
}
