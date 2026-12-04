using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DatabaseFeeder;

internal static class DatabaseFeederExtensions
{
    public static IServiceCollection AddDatabaseFeeder<TContext>(this IServiceCollection services) where TContext : DbContext
    {
        services.AddSingleton<IFeederMetadata, FeederMetadata<TContext>>();
        services.AddSingleton<DatabaseCatalog>();
        services.AddSingleton<SqlBulkWriter>();
        services.AddSingleton<RunCoordinator>();
        services.AddSingleton<IRunCoordinator>(provider => provider.GetRequiredService<RunCoordinator>());
        services.AddHostedService(provider => provider.GetRequiredService<RunCoordinator>());
        services.AddHostedService<ConfigurationCheck>();
        return services;
    }
}
