using DatabaseFeeder.Mock;
using DatabaseFeeder.WebApp.Backend.Configuration;
using DatabaseFeeder.WebApp.Endpoints;
using DatabaseFeeder.WebApp.Initialization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContextPool<MockDbContext>(options => options.UseSqlServer(builder.Configuration.GetConnectionString("Database")));
builder.Services.AddDatabaseFeeder<MockDbContext>();

var app = builder.Build();

if (builder.Configuration.GetValue<bool>(SampleDatabase.InitializeSetting))
    await SampleDatabase.InitializeAsync(app.Services);

app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapDatabaseFeeder();
app.Run();
