using DatabaseFeeder.Backend.Execution;
using DatabaseFeeder.Backend.Graph;
using DatabaseFeeder.Backend.Model;
using DatabaseFeeder.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace DatabaseFeeder.DependencyInjection;

public static class IServiceCollectionExtension
{
    public const string DefaultPath = "/database-feeder";

    /// <summary>
    /// Registers the feeder for <typeparamref name="TContext"/>, which the host app registers as usual
    /// The connection string defaults to the one the context is configured with
    /// </summary>
    public static IServiceCollection AddDatabaseFeeder<TContext>(this IServiceCollection services, string connectionString = null)
        where TContext : DbContext =>
        services.AddDatabaseFeeder<TContext>(options => options.UseConnectionString(connectionString));

    /// <summary>
    /// Registers the feeder for <typeparamref name="TContext"/> with custom value generators and other options
    /// The EF model is read and the generators are checked once at startup
    /// </summary>
    public static IServiceCollection AddDatabaseFeeder<TContext>(this IServiceCollection services, Action<DatabaseFeederOptions<TContext>> configure)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(configure);

        var options = new DatabaseFeederOptions<TContext>();
        configure(options);

        services.AddSingleton(provider =>
        {
            using var scope = provider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<TContext>();

            return ValueGeneratorBinder.Bind(FeederModel.FromContext(context, options.ConnectionString), options.Generators, provider) with
            {
                EnforceForeignKeys = options.ForeignKeyConstraintsEnabled
            };
        });

        services.AddSingleton<GraphStore>();
        services.AddSingleton<RunCoordinator>();
        services.AddHostedService<FeederModelPreloader>();

        return services;
    }

    /// <summary>Serves the UI at <paramref name="path"/> and its API at <paramref name="path"/>/api</summary>
    public static RouteGroupBuilder MapDatabaseFeeder(this IEndpointRouteBuilder endpoints, string path = DefaultPath)
    {
        var feeder = endpoints.MapGroup(path);

        feeder.MapFeederApi();
        feeder.MapFeederUi();

        return feeder;
    }

    /// <summary>
    /// Reads the EF model when the app starts
    /// - The first request is fast
    /// - Misconfigured generator fails at startup
    /// </summary>
    private sealed class FeederModelPreloader(IServiceProvider services) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            services.GetRequiredService<FeederModel>();
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
