using DatabaseFeeder.Mock;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.WebApp.Initialization;

internal static class SampleDatabase
{
    public const string InitializeSetting = "Sample:InitializeDatabase";

    public static async Task InitializeAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<MockDbContext>();
        await context.Database.EnsureCreatedAsync();
        await context.Database.ExecuteSqlRawAsync("""
            IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Orders_Customers_CustomerId'
                       AND parent_object_id = OBJECT_ID(N'[sample].[Orders]'))
                ALTER TABLE [sample].[Orders] DROP CONSTRAINT [FK_Orders_Customers_CustomerId];
            """);
    }
}
