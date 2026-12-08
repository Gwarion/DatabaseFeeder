using DatabaseFeeder;
using MockApi.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddMockInfrastructure(builder.Configuration);
builder.Services.AddDatabaseFeeder<MockDbContext>();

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
