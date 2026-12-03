using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Data.SqlClient;

namespace DatabaseFeeder;

internal interface IFeederMetadata
{
    FeederModel GetModel();
    string GetConnectionString();
}

internal sealed class FeederMetadata<TContext>(IServiceScopeFactory scopes) : IFeederMetadata where TContext : DbContext
{
    public FeederModel GetModel()
    {
        using var scope = scopes.CreateScope();
        return ModelInspector.Inspect(GetContext(scope).Model);
    }

    public string GetConnectionString()
    {
        using var scope = scopes.CreateScope();
        var context = GetContext(scope);
        if (!context.Database.IsSqlServer())
        {
            throw new InvalidOperationException("DatabaseFeeder requires a DbContext configured with UseSqlServer.");
        }

        var connection = context.Database.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connection))
        {
            throw new InvalidOperationException("DatabaseFeeder requires a SQL Server connection string. Configure the registered DbContext from appsettings.json.");
        }

        return new SqlConnectionStringBuilder(connection).ConnectionString;
    }

    private static TContext GetContext(IServiceScope scope) => scope.ServiceProvider.GetService<TContext>() ??
        throw new InvalidOperationException($"Register {typeof(TContext).Name} using AddDbContext or AddDbContextPool before AddDatabaseFeeder<{typeof(TContext).Name}>.");
}
