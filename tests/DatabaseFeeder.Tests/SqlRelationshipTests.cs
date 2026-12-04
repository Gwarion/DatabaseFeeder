using DatabaseFeeder.Mock;
using DatabaseFeeder.Tests.Fixtures;
using DatabaseFeeder.WebApp.Backend.Execution;
using DatabaseFeeder.WebApp.Backend.Generation;
using DatabaseFeeder.WebApp.Backend.Model;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Tests;

public sealed class SqlRelationshipTests
{
    [SqlServerFact]
    public async Task VariableGraphPreservesOwnershipAcrossBatchesAndSupportsChildOnlyAppend()
    {
        await using var database = new SqlTestDatabase();
        var context = database.Context;
        await database.InitializeAsync();
        var model = ModelInspector.Inspect(context.Model);
        var graph = TestModel.OwnershipGraph(model, 1, 4);
        var plan = GenerationPlanner.CreatePlan(model, new(database.Name,
            [new(model.Named("Computer").Id, 1), new(model.Named("Account").Id, 1), new(model.Named("User").Id, 2200)], graph));
        long written = 0;
        await SqlBulkWriter.WriteAsync(database.ConnectionString, plan, count => written += count, CancellationToken.None);
        Assert.Equal(plan.Sum(t => t.RowCount), written);

        var users = await context.Set<User>().AsNoTracking().ToListAsync();
        var accounts = await context.Set<Account>().AsNoTracking().ToListAsync();
        var computers = await context.Set<Computer>().AsNoTracking().ToListAsync();
        Assert.Equal(2200, users.Count);
        Assert.Equal(plan.Single(t => t.Entity.Name == "Account").RowCount, accounts.Count);
        Assert.Equal(plan.Single(t => t.Entity.Name == "Computer").RowCount, computers.Count);
        Assert.True(computers.Count > 5000);
        var owners = accounts.ToDictionary(a => a.Guid, a => a.UserId);
        Assert.All(computers, c => Assert.Equal(owners[c.AccountId], c.UserId));
        Assert.All(users, u => Assert.InRange(accounts.Count(a => a.UserId == u.Guid), 1, 4));
        var counts = computers.GroupBy(c => c.AccountId).ToDictionary(g => g.Key, g => g.Count());
        Assert.All(accounts, a => Assert.InRange(counts.GetValueOrDefault(a.Guid), 1, 4));
        Assert.All(computers, c => Assert.True(c.InternalId > 0));

        var append = GenerationPlanner.CreatePlan(model, new(database.Name, [new(model.Named("Computer").Id, 17)], graph));
        await SqlBulkWriter.WriteAsync(database.ConnectionString, append, _ => { }, CancellationToken.None);
        Assert.Equal(users.Count, await context.Set<User>().CountAsync());
        Assert.Equal(accounts.Count, await context.Set<Account>().CountAsync());
        Assert.Equal(computers.Count + 17, await context.Set<Computer>().CountAsync());
        Assert.Equal(computers.Count + 17, await context.Set<Computer>().Select(c => c.InternalId).Distinct().CountAsync());
    }
}

