using DatabaseFeeder;
using DatabaseFeeder.Mock;
using DatabaseFeeder.WebApp.Endpoints;
using DatabaseFeeder.WebApp.Initialization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Database");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Configure ConnectionStrings:Database in appsettings.json or environment variables before starting DatabaseFeeder.");
}

builder.Services.AddDbContextPool<MockDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddDatabaseFeeder<MockDbContext>();

var app = builder.Build();

if (builder.Configuration.GetValue<bool>("Sample:InitializeDatabase"))
{
    await SampleDatabase.InitializeAsync(app.Services);
}

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapDatabaseFeeder();
app.Run();
