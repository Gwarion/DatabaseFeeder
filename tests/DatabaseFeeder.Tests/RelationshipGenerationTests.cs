namespace DatabaseFeeder.Tests;

public sealed class RelationshipGenerationTests
{
    [Fact]
    public void VariableCountsPreserveOwnershipAcrossCheckpointBoundariesAndRepeatedPlans()
    {
        var model = TestModel.Create();
        var runId = Guid.Parse("d3de42f3-d353-4534-82cc-25a4fd260a3b");
        var request = new RunRequest("target",
            [new(model.Entity("User").Id, 2049), new(model.Entity("Account").Id, 1), new(model.Entity("Computer").Id, 1)],
            TestModel.OwnershipGraph(model));
        var plan = GenerationPlan.Create(model, request, runId);
        var repeat = GenerationPlan.Create(model, request, runId);
        Assert.Equal(plan.Select(t => t.RowCount), repeat.Select(t => t.RowCount));
        var users = Keys(plan[0], "Guid", runId).ToHashSet();
        var accountKeys = Keys(plan[1], "Guid", runId);
        var accountUsers = Keys(plan[1], "UserId", runId);
        var ownership = accountKeys.Zip(accountUsers).ToDictionary(p => p.First, p => p.Second);
        var computerAccounts = Keys(plan[2], "AccountId", runId);
        var computerUsers = Keys(plan[2], "UserId", runId);

        Assert.Equal(computerUsers, Keys(repeat[2], "UserId", runId));
        Assert.Equal(computerAccounts, Keys(repeat[2], "AccountId", runId));
        Assert.All(accountUsers, user => Assert.Contains(user, users));
        for (var index = 0; index < computerAccounts.Length; index++)
            Assert.Equal(ownership[computerAccounts[index]], computerUsers[index]);

        AssertCountsIncludeBounds(users, accountUsers);
        AssertCountsIncludeBounds(accountKeys, computerAccounts);
    }

    [Fact]
    public void InterleavedReferenceLookupsKeepTheSameAncestorAfterRandomAccess()
    {
        var model = TestModel.Create();
        var runId = Guid.Parse("54ea6e0d-f06f-47b6-870b-4010378d5037");
        var plan = GenerationPlan.Create(model, new("target",
            [new(model.Entity("User").Id, 2049), new(model.Entity("Account").Id, 1), new(model.Entity("Computer").Id, 1)],
            TestModel.OwnershipGraph(model)), runId);
        var account = plan.Single(table => table.Entity.Name == "Account");
        var computer = plan.Single(table => table.Entity.Name == "Computer");
        var accountKeys = Keys(account, "Guid", runId);
        var accountRows = accountKeys.Select((key, row) => (key, row)).ToDictionary(item => item.key, item => item.row);
        var computerAccount = Factory(computer, "AccountId", runId);
        var computerUser = Factory(computer, "UserId", runId);
        var accountUser = Factory(account, "UserId", runId);
        var rows = Enumerable.Range(0, checked((int)computer.RowCount)).ToArray();
        new Random(42).Shuffle(rows);

        foreach (var row in rows)
        {
            var parentKey = Assert.IsType<Guid>(computerAccount(row));
            var expectedUser = accountUser(accountRows[parentKey]);
            Assert.Equal(expectedUser, computerUser(row));
            Assert.Equal(parentKey, computerAccount(row));
        }
    }

    private static Func<long, object?> Factory(PlannedTable table, string property, Guid runId) =>
        RandomValueGenerator.CreateFactory(table.Entity.Properties.Single(item => item.Name == property), table, runId, new Random(42));

    private static void AssertCountsIncludeBounds(IEnumerable<Guid> parents, IEnumerable<Guid> children)
    {
        var counts = children.GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
        var distribution = parents.Select(id => counts.GetValueOrDefault(id)).ToArray();
        Assert.All(distribution, count => Assert.InRange(count, 0, 5));
        Assert.Contains(0, distribution);
        Assert.Contains(5, distribution);
    }

    private static Guid[] Keys(PlannedTable table, string property, Guid runId)
    {
        var factory = RandomValueGenerator.CreateFactory(table.Entity.Properties.Single(p => p.Name == property), table, runId, new Random(42));
        return Enumerable.Range(0, checked((int)table.RowCount)).Select(row => Assert.IsType<Guid>(factory(row))).ToArray();
    }
}
