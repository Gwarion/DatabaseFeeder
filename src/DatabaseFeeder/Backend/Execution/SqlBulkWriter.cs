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

        var columns = properties.Select(property => CreateDatabaseColumn(property, table)).ToArray();
        var values = new object[columns.Length];

        foreach (var rows in Enumerable.Range(0, table.RowCount).Chunk(BatchSize))
        {
            using var batch = new DataTable();

            foreach (var property in properties)
                batch.Columns.Add(property.Column, typeof(object));

            foreach (var row in rows)
            {
                for (var column = 0; column < columns.Length; column++)
                    values[column] = columns[column](row);

                batch.Rows.Add(values);
            }

            await bulk.WriteToServerAsync(batch, cancellationToken);
            onRowsWritten(rows.Length);
        }
    }

    /// <summary>Resolves the value source and the EF value converter once per column, not once per value.</summary>
    private static Func<int, object> CreateDatabaseColumn(PropertyMetadata property, PlannedTable table)
    {
        var generate = ColumnValueGenerator.CreateColumn(property, table);
        var converter = property.EfProperty.GetTypeMapping().Converter;

        return row =>
        {
            var value = generate(row);

            return (converter is null ? value : converter.ConvertToProvider(value)) switch
            {
                null => DBNull.Value,
                DateOnly date => date.ToDateTime(TimeOnly.MinValue),
                TimeOnly time => time.ToTimeSpan(),
                Enum enumeration => Convert.ChangeType(enumeration, Enum.GetUnderlyingType(enumeration.GetType())),
                var converted => converted
            };
        };
    }

    private static string QualifiedName(PlannedTable table) => new SqlTable(table.Entity.Schema, table.Entity.Table).QualifiedName;
}
