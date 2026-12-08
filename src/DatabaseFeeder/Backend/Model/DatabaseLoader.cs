using Microsoft.Data.SqlClient;

namespace DatabaseFeeder.Backend.Model;

internal static class DatabaseLoader
{
    public static async Task<IReadOnlyList<string>> FetchCatalogsAsync(FeederModel model, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(model.GetDatabaseConnectionString("master"));
        await connection.OpenAsync(cancellationToken);

        // id > 4 skips master, tempdb, model and msdb : https://learn.microsoft.com/en-us/sql/relational-databases/databases/system-databases?view=sql-server-ver17
        const string sql = """
            SELECT name FROM sys.databases
            WHERE database_id > 4
              AND state = 0 AND is_read_only = 0 AND HAS_DBACCESS(name) = 1
            ORDER BY name;
            """;

        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var availableDatabases = new List<string>();

        while (await reader.ReadAsync(cancellationToken))
            availableDatabases.Add(reader.GetString(0));

        return availableDatabases;
    }
}
