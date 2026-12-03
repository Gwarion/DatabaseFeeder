using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Data.SqlClient;

namespace DatabaseFeeder;

public interface IFeederMetadata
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
        if (!context.Database.IsSqlServer()) throw new InvalidOperationException("DatabaseFeeder requires a DbContext configured with UseSqlServer.");
        var connection = context.Database.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("DatabaseFeeder requires a SQL Server connection string. Configure the registered DbContext from appsettings.json.");
        return new SqlConnectionStringBuilder(connection).ConnectionString;
    }

    private static TContext GetContext(IServiceScope scope) => scope.ServiceProvider.GetService<TContext>() ??
        throw new InvalidOperationException($"Register {typeof(TContext).Name} using AddDbContext or AddDbContextPool before AddDatabaseFeeder<{typeof(TContext).Name}>.");
}

internal sealed class DatabaseCatalog(IFeederMetadata metadata)
{
    public async Task<string[]> GetDatabasesAsync(CancellationToken cancellationToken)
    {
        var builder = new SqlConnectionStringBuilder(metadata.GetConnectionString()) { InitialCatalog = "master" };
        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sys.databases WHERE database_id > 4 AND state = 0 AND is_read_only = 0 AND HAS_DBACCESS(name) = 1 ORDER BY name";
        var databases = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken)) databases.Add(reader.GetString(0));
        return databases.ToArray();
    }
}
