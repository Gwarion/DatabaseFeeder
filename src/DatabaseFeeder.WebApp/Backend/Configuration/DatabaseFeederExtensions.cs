using DatabaseFeeder.WebApp.Backend.Execution;
using DatabaseFeeder.WebApp.Backend.Graph;
using DatabaseFeeder.WebApp.Backend.Model;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DatabaseFeeder.WebApp.Backend.Configuration;

internal static class DatabaseFeederExtensions
{
    public static IServiceCollection AddDatabaseFeeder<TContext>(this IServiceCollection services) where TContext : DbContext
    {
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

        services.AddProblemDetails(options =>
            options.CustomizeProblemDetails = context => context.ProblemDetails.Detail ??= context.Exception?.Message);

        services.AddSingleton(provider =>
        {
            using var scope = provider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<TContext>();
            return ModelInspector.Inspect(context.Model) with { ConnectionString = context.Database.GetConnectionString() };
        });

        services.AddSingleton<GraphStore>();
        services.AddSingleton<RunCoordinator>();

        return services;
    }
}
