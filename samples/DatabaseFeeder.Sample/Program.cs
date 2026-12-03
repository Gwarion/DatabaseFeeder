using DatabaseFeeder;
using DatabaseFeeder.Mock;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Database");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Configure ConnectionStrings:Database in appsettings.json or environment variables before starting DatabaseFeeder.");

builder.Services.AddDbContextPool<MockDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddDatabaseFeeder<MockDbContext>();
var app = builder.Build();

// Only the sample host may create its disposable demonstration database.
if (builder.Configuration.GetValue<bool>("Sample:InitializeDatabase"))
{
    using var scope = app.Services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<MockDbContext>();
    await context.Database.EnsureCreatedAsync();
    await context.Database.ExecuteSqlRawAsync("""
        IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Orders_Customers_CustomerId'
                   AND parent_object_id = OBJECT_ID(N'[sample].[Orders]'))
            ALTER TABLE [sample].[Orders] DROP CONSTRAINT [FK_Orders_Customers_CustomerId];
        """);
}
app.MapDatabaseFeeder();
app.Run();

