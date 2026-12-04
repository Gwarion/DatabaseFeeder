using DatabaseFeeder.Backend.Generation;
using DatabaseFeeder.Backend.Model;
using Microsoft.Data.SqlClient;
using System.Data;

namespace DatabaseFeeder.Backend.Execution;

internal static class SqlBulkWriter
{
    private const int BatchSize = 5_000;
    private const int NoTimeout = 0;
    private const SqlBulkCopyOptions CopyOptions = SqlBulkCopyOptions.TableLock | SqlBulkCopyOptions.KeepNulls;

    public static async Task WriteAsync(string connectionString, IReadOnlyList<PlannedTable> plan, Action<int> onRowsWritten, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        foreach (var table in plan)
            await WriteTableAsync(connection, table, onRowsWritten, cancellationToken);
    }

    /// <summary>Deletes children before parents, so enforced foreign keys between the selected tables do not block the delete.</summary>
    public static async Task DeleteAllRowsAsync(string connectionString, IReadOnlyList<PlannedTable> plan, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        foreach (var table in plan.Reverse())
        {
            await using var command = new SqlCommand($"DELETE FROM {QualifiedName(table)}", connection) { CommandTimeout = NoTimeout };
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static async Task WriteTableAsync(SqlConnection connection, PlannedTable table, Action<int> onRowsWritten, CancellationToken cancellationToken)
    {
        var properties = table.Entity.WritableProperties.ToArray();

        using var bulk = new SqlBulkCopy(connection, CopyOptions, null)
        {
            DestinationTableName = QualifiedName(table),
            BatchSize = BatchSize,
            BulkCopyTimeout = NoTimeout
        };

        foreach (var property in properties)
            bulk.ColumnMappings.Add(property.Column, property.Column);

        foreach (var rows in Enumerable.Range(0, table.RowCount).Chunk(BatchSize))
        {
            using var batch = new DataTable();

            foreach (var property in properties)
                batch.Columns.Add(property.Column, typeof(object));

            foreach (var row in rows)
                batch.Rows.Add([.. properties.Select(property => ToDatabaseValue(property, table, row))]);

            await bulk.WriteToServerAsync(batch, cancellationToken);
            onRowsWritten(rows.Length);
        }
    }

    private static object ToDatabaseValue(PropertyMetadata property, PlannedTable table, int row)
    {
        var value = ColumnValueGenerator.Generate(property, table, row);
        var converter = property.EfProperty.GetTypeMapping().Converter;

        return (converter is null ? value : converter.ConvertToProvider(value)) switch
        {
            null => DBNull.Value,
            DateOnly date => date.ToDateTime(TimeOnly.MinValue),
            TimeOnly time => time.ToTimeSpan(),
            Enum enumeration => Convert.ChangeType(enumeration, Enum.GetUnderlyingType(enumeration.GetType())),
            var converted => converted
        };
    }

    private static string QualifiedName(PlannedTable table) => $"{QuoteIdentifier(table.Entity.Schema)}.{QuoteIdentifier(table.Entity.Table)}";

    private static string QuoteIdentifier(string identifier) => $"[{identifier.Replace("]", "]]")}]";
}
