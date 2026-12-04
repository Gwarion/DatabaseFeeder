using DatabaseFeeder.Backend.Execution;
using DatabaseFeeder.Backend.Graph;
using DatabaseFeeder.Backend.Model;
using DatabaseFeeder.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DatabaseFeeder;

public static class DatabaseFeederExtensions
{
    public const string DefaultPath = "/database-feeder";

    /// <summary>
    /// Registers the feeder for <typeparamref name="TContext"/>, which the host app registers as usual.
    /// The connection string defaults to the one the context is configured with.
    /// </summary>
    public static IServiceCollection AddDatabaseFeeder<TContext>(this IServiceCollection services, string connectionString = null)
        where TContext : DbContext
    {
        services.AddSingleton(provider =>
        {
            using var scope = provider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<TContext>();
            return ModelInspector.Inspect(context.Model) with { ConnectionString = connectionString ?? context.Database.GetConnectionString() };
        });

        services.AddSingleton<GraphStore>();
        services.AddSingleton<RunCoordinator>();

        return services;
    }

    /// <summary>Serves the UI at <paramref name="path"/> and its API at <paramref name="path"/>/api.</summary>
    public static RouteGroupBuilder MapDatabaseFeeder(this IEndpointRouteBuilder endpoints, string path = DefaultPath)
    {
        var feeder = endpoints.MapGroup(path);

        feeder.MapFeederApi();
        feeder.MapFeederUi();

        return feeder;
    }
}
