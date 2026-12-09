using DatabaseFeeder.DependencyInjection;
using MockApi.Infrastructure;
using MockApi.Infrastructure.Entities;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddMockInfrastructure(builder.Configuration);
// Every property keeps the feeder's random value unless a generator is set here. Primary keys and database-generated columns cannot have one.
builder.Services.AddDatabaseFeeder<MockDbContext>(feeder => feeder
    .Entity<User>(user => user
        .Property(u => u.FirstName, value => FirstNames[value.Random.Next(FirstNames.Length)])
        .Property(u => u.LastName, value => LastNames[value.Random.Next(LastNames.Length)])
        .Property(u => u.Email, value => $"user{value.Row}@mock.local"))
    .Entity<Computer>(computer => computer
        .Property(c => c.Hostname, value => $"PC-{value.Row:D5}")));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapDatabaseFeeder();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program
{
    private static readonly string[] FirstNames = ["Alice", "Bruno", "Chloé", "David", "Emma", "Farid", "Gabriel", "Hugo", "Inès", "Jules"];
    private static readonly string[] LastNames = ["Martin", "Bernard", "Dubois", "Thomas", "Robert", "Richard", "Petit", "Durand", "Leroy", "Moreau"];
}
