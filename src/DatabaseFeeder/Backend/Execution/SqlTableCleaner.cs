using DatabaseFeeder.Backend.Model;
using Microsoft.Data.SqlClient;

namespace DatabaseFeeder.Backend.Execution;

/// <summary>Rows deleted so far out of the rows the tables held when the delete started.</summary>
internal sealed record DeleteProgress(string Table, long RowsDeleted, long RowsToDelete);

/// <summary>Empties tables in batches, children before parents, and reports progress after every batch.</summary>
internal static class SqlTableCleaner
{
    private const int BatchSize = 50_000;
    private const int NoTimeout = 0;

    // sys.partitions needs no extra permission and is instant. Its count can be slightly off, so progress is clamped.
    private const string RowCountQuery = """
        SELECT COALESCE(SUM(rows), 0) FROM sys.partitions
        WHERE object_id = OBJECT_ID(@table) AND index_id IN (0, 1)
        """;

    public static async Task DeleteAllRowsAsync(
        string connectionString,
        IReadOnlyList<EntityMetadata> entities,
        Action<DeleteProgress> onProgress,
        CancellationToken cancellationToken)
    {
        var tables = DeletionOrder.For(entities);

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        long rowsToDelete = 0;
        foreach (var table in tables)
            rowsToDelete += await CountRowsAsync(connection, table.QualifiedName, cancellationToken);

        long rowsDeleted = 0;

        foreach (var table in tables)
        {
            onProgress(new(table.Name, rowsDeleted, rowsToDelete));

            // A self-referencing table is emptied in one statement: a batch could remove a row that rows of a later batch still reference.
            int? batchSize = table.IsSelfReferencing ? null : BatchSize;
            int deleted;
            do
            {
                cancellationToken.ThrowIfCancellationRequested();

                deleted = await DeleteAsync(connection, table.QualifiedName, batchSize, cancellationToken);
                rowsDeleted += deleted;
                rowsToDelete = Math.Max(rowsToDelete, rowsDeleted);

                onProgress(new(table.Name, rowsDeleted, rowsToDelete));
            }
            while (deleted == batchSize);
        }
    }

    private static async Task<long> CountRowsAsync(SqlConnection connection, string qualifiedName, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand(RowCountQuery, connection);
        command.Parameters.AddWithValue("@table", qualifiedName);

        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken));
    }

    /// <summary>Deletes up to <paramref name="batchSize"/> rows, or every row when it is null, and returns how many were deleted.</summary>
    private static async Task<int> DeleteAsync(SqlConnection connection, string qualifiedName, int? batchSize, CancellationToken cancellationToken)
    {
        var top = batchSize is { } size ? $"TOP ({size}) " : "";

        // @@ROWCOUNT counts only this DELETE, not rows touched by triggers or cascades.
        await using var command = new SqlCommand($"SET NOCOUNT ON; DELETE {top}FROM {qualifiedName}; SELECT @@ROWCOUNT;", connection)
        {
            CommandTimeout = NoTimeout
        };

        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
    }
}
