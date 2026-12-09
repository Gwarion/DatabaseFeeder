using DatabaseFeeder.Backend.Generation;
using DatabaseFeeder.Backend.Generation.Requests;
using DatabaseFeeder.Backend.Model;
using Microsoft.Data.SqlClient;
using System.Data;

namespace DatabaseFeeder.Backend.Execution;

internal static class SqlTableWriter
{
    private const int BatchSize = 5_000;
    private const SqlBulkCopyOptions CopyOptions = SqlBulkCopyOptions.TableLock | SqlBulkCopyOptions.KeepNulls;

    public static async Task WriteAsync(FeederModel model, RunRequest request, IReadOnlyList<TablePlan> plan, Action<int> onRowsWritten, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(model.GetDatabaseConnectionString(request.Database));
        await connection.OpenAsync(cancellationToken);

        foreach (var table in plan)
            await WriteTableAsync(connection, table, model.EnforceForeignKeys, onRowsWritten, cancellationToken);
    }

    private static async Task WriteTableAsync(SqlConnection connection, TablePlan table, bool checkConstraints, Action<int> onRowsWritten, CancellationToken cancellationToken)
    {
        var properties = table.Entity.WritableProperties.ToArray();
        var options = checkConstraints ? CopyOptions | SqlBulkCopyOptions.CheckConstraints : CopyOptions;

        using var bulkCopy = new SqlBulkCopy(connection, options, null)
        {
            DestinationTableName = (table.Entity.Schema, table.Entity.Table).ToQualifiedName(),
            BatchSize = BatchSize,
            BulkCopyTimeout = 0,
        };

        using var batch = new DataTable();

        foreach (var property in properties)
        {
            bulkCopy.ColumnMappings.Add(property.Column, property.Column);
            batch.Columns.Add(property.Column, typeof(object));
        }

        // for each property : fetch the generator delegate
        var columnGenerators = properties.Select(property => GetDatabaseValueGenerator(property, table, checkConstraints)).ToArray();

        // Reused for every row: DataTable.Rows.Add copies the values.
        var rowValues = new object[columnGenerators.Length];

        for (var batchStart = 0; batchStart < table.RowCount; batchStart += BatchSize)
        {
            var batchEnd = Math.Min(batchStart + BatchSize, table.RowCount);

            for (var row = batchStart; row < batchEnd; row++)
            {
                for (var column = 0; column < columnGenerators.Length; column++)
                    rowValues[column] = columnGenerators[column](row);

                batch.Rows.Add(rowValues);
            }

            await bulkCopy.WriteToServerAsync(batch, cancellationToken);
            onRowsWritten(batchEnd - batchStart);

            batch.Clear();
        }
    }

    /// <summary>Gets the value generator of the property, then converts its values to what the database column expects</summary>
    private static Func<int, object> GetDatabaseValueGenerator(PropertyMetadata property, TablePlan table, bool foreignKeysEnforced)
    {
        var generate = ColumnValueGenerator.For(property, table, foreignKeysEnforced);
        var converter = property.EfProperty.GetTypeMapping().Converter;

        return converter is null
            ? row => ToDatabaseValue(generate(row))
            : row => ToDatabaseValue(converter.ConvertToProvider(generate(row)));

        // SqlBulkCopy bypasses EF, so null and the types it cannot send are converted here.
        static object ToDatabaseValue(object value) => value switch
        {
            null => DBNull.Value,
            DateOnly date => date.ToDateTime(TimeOnly.MinValue),
            TimeOnly time => time.ToTimeSpan(),
            _ => value
        };
    }
}
