using Microsoft.EntityFrameworkCore;

namespace MockApi.Infrastructure;

public static class InfrastructureExtensions
{
    public const string ConnectionStringName = "Mock";

    /// <summary>Registers <see cref="MockDbContext"/> on SQL Server with the "Mock" connection string.</summary>
    public static IServiceCollection AddMockInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is missing.");

        services.AddDbContext<MockDbContext>(options => options.UseSqlServer(connectionString));

        return services;
    }
}
