using DatabaseFeeder.Backend.Generation.Requests;
using DatabaseFeeder.Backend.Model;
using Microsoft.Data.SqlClient;

namespace DatabaseFeeder.Backend.Execution;

/// <summary>Empties tables in batches, children before parents, and reports progress after every batch.</summary>
internal static class SqlTableCleaner
{
    private const int DefaultBatchSize = 50_000;

    /// <summary>Empties the tables of the request in its database.</summary>
    public static async Task DeleteAllRowsAsync(FeederModel model, RunRequest request, Action<DeleteProgress> onProgress, CancellationToken cancellationToken)
    {
        var tables = DeletionOrder.For([.. request.Tables.Select(table => model.GetEntity(table.Entity))]);

        await using var connection = new SqlConnection(model.GetDatabaseConnectionString(request.Database));
        await connection.OpenAsync(cancellationToken);

        long rowsToDelete = 0;

        foreach (var table in tables)
            rowsToDelete += await CountRowsAsync(connection, table.QualifiedName, cancellationToken);

        long rowsDeleted = 0;

        foreach (var table in tables)
        {
            onProgress(new(table.Name, rowsDeleted, rowsToDelete));

            // A self-referencing table is emptied in one statement: a batch could remove a row that rows of a later batch still reference.
            var batchSize = table.IsSelfReferencing ? int.MaxValue : DefaultBatchSize;
            int deletedCount = 0;

            do
            {
                cancellationToken.ThrowIfCancellationRequested();

                deletedCount = await DeleteAsync(connection, table.QualifiedName, batchSize, cancellationToken);

                rowsDeleted += deletedCount;
                rowsToDelete = Math.Max(rowsToDelete, rowsDeleted);

                onProgress(new(table.Name, rowsDeleted, rowsToDelete));
            }
            while (deletedCount == batchSize);
        }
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

    private static async Task<int> DeleteAsync(SqlConnection connection, string qualifiedName, int batchSize, CancellationToken cancellationToken)
    {
        var sql = $"""
            SET NOCOUNT ON;
            DELETE TOP (@batchSize) FROM {qualifiedName};
            SELECT @@ROWCOUNT;
            """;

        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 0 };
        command.Parameters.AddWithValue("@batchSize", batchSize);

        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
    }
}

internal sealed record DeleteProgress(string Table, long RowsDeleted, long RowsToDelete);
