using DatabaseFeeder.Backend.Generation.Requests;
using DatabaseFeeder.Backend.Model;
using Microsoft.Data.SqlClient;

namespace DatabaseFeeder.Backend.Execution;

/// <summary>
/// Empties tables in batches and reports progress after every batch.
/// Foreign keys pointing at the emptied tables are turned off during the delete, so the order does not matter,
/// then turned back on without checking the rows left behind (like the insert): rows of other tables may still point at deleted rows.
/// </summary>
internal static class SqlTableCleaner
{
    private const int BatchSize = 50_000;

    /// <summary>Empties the tables of the request in its database.</summary>
    public static async Task DeleteAllRowsAsync(FeederModel model, RunRequest request, Action<DeleteProgress> onProgress, CancellationToken cancellationToken)
    {
        // Entities sharing one table (inheritance) are emptied once
        var tables = request.Tables
            .Select(table => model.GetEntity(table.Entity))
            .DistinctBy(entity => entity.QualifiedName())
            .ToArray();

        await using var connection = new SqlConnection(model.GetDatabaseConnectionString(request.Database));
        await connection.OpenAsync(cancellationToken);

        var disabledForeignKeys = await DisableForeignKeysAsync(connection, tables, cancellationToken);

        try { await DeleteTablesAsync(connection, tables, onProgress, cancellationToken); }
        finally { await EnableForeignKeysAsync(connection, disabledForeignKeys); }
    }

    private static async Task DeleteTablesAsync(SqlConnection connection, EntityMetadata[] tables, Action<DeleteProgress> onProgress, CancellationToken cancellationToken)
    {
        long rowsToDelete = 0;

        foreach (var table in tables)
            rowsToDelete += await CountRowsAsync(connection, table.QualifiedName(), cancellationToken);

        long totalDeleted = 0;

        foreach (var table in tables)
        {
            onProgress(new(table.Table, totalDeleted, rowsToDelete));

            int lastDeleteCount = 0;

            do
            {
                cancellationToken.ThrowIfCancellationRequested();

                lastDeleteCount = await DeleteBatchAsync(connection, table.QualifiedName(), cancellationToken);

                totalDeleted += lastDeleteCount;
                rowsToDelete = Math.Max(rowsToDelete, totalDeleted);

                onProgress(new(table.Table, totalDeleted, rowsToDelete));
            }
            while (lastDeleteCount == BatchSize);
        }
    }

    /// <summary>Turns off the enabled foreign keys that point at the tables, and returns them to be turned back on.</summary>
    private static async Task<IReadOnlyList<ForeignKeyConstraint>> DisableForeignKeysAsync(SqlConnection connection, EntityMetadata[] tables, CancellationToken cancellationToken)
    {
        var sql = """
            SELECT QUOTENAME(OBJECT_SCHEMA_NAME(parent_object_id)) + '.' + QUOTENAME(OBJECT_NAME(parent_object_id)), QUOTENAME(name)
            FROM sys.foreign_keys
            WHERE referenced_object_id = OBJECT_ID(@table) AND is_disabled = 0;
            """;

        var foreignKeys = new HashSet<ForeignKeyConstraint>();

        foreach (var table in tables)
        {
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@table", table.QualifiedName());
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
                foreignKeys.Add(new(reader.GetString(0), reader.GetString(1)));
        }

        foreach (var foreignKey in foreignKeys)
            await ExecuteAsync(connection, $"ALTER TABLE {foreignKey.Table} NOCHECK CONSTRAINT {foreignKey.Name};", cancellationToken);

        return [.. foreignKeys];
    }

    private static async Task EnableForeignKeysAsync(SqlConnection connection, IReadOnlyList<ForeignKeyConstraint> foreignKeys)
    {
        foreach (var foreignKey in foreignKeys)
            await ExecuteAsync(connection, $"ALTER TABLE {foreignKey.Table} WITH NOCHECK CHECK CONSTRAINT {foreignKey.Name};", CancellationToken.None);
    }

    private static async Task<long> CountRowsAsync(SqlConnection connection, string qualifiedName, CancellationToken cancellationToken)
    {
        var sql = """
            SELECT COALESCE(SUM(rows), 0) FROM sys.partitions
            WHERE object_id = OBJECT_ID(@table) AND index_id IN (0, 1);
            """;

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@table", qualifiedName);

        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static async Task<int> DeleteBatchAsync(SqlConnection connection, string qualifiedName, CancellationToken cancellationToken)
    {
        var sql = $"""
            SET NOCOUNT ON;
            DELETE TOP (@batchSize) FROM {qualifiedName};
            SELECT @@ROWCOUNT;
            """;

        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 0 };
        command.Parameters.AddWithValue("@batchSize", BatchSize);

        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static async Task ExecuteAsync(SqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 0 };
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

internal sealed record DeleteProgress(string Table, long RowsDeleted, long RowsToDelete);
internal sealed record ForeignKeyConstraint(string Table, string Name);
