using Microsoft.Data.SqlClient;

namespace DatabaseFeeder.WebApp.Backend.Model;

internal static class DatabaseCatalog
{
    private const string MasterDatabase = "master";

    private const string WritableUserDatabasesQuery = """
        SELECT name FROM sys.databases
        WHERE database_id > 4 -- skips master, tempdb, model and msdb
          AND state = 0 AND is_read_only = 0 AND HAS_DBACCESS(name) = 1
        ORDER BY name
        """;

    public static async Task<IReadOnlyList<string>> ListWritableDatabasesAsync(FeederModel model, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(model.ConnectionStringFor(MasterDatabase));
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(WritableUserDatabasesQuery, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var databases = new List<string>();
        while (await reader.ReadAsync(cancellationToken))
            databases.Add(reader.GetString(0));

        return databases;
    }
}
