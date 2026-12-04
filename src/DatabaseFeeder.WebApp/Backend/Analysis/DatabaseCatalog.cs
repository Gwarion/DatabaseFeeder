using Microsoft.Data.SqlClient;

namespace DatabaseFeeder;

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
        while (await reader.ReadAsync(cancellationToken))
        {
            databases.Add(reader.GetString(0));
        }

        return databases.ToArray();
    }
}
