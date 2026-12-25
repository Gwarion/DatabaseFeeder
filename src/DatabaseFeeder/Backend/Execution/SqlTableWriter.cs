using DatabaseFeeder.Backend.Generation;
using DatabaseFeeder.Backend.Generation.Requests;
using DatabaseFeeder.Backend.Model;
using Microsoft.Data.SqlClient;
using System.Data;

namespace DatabaseFeeder.Backend.Execution;

/// <summary>Bulk inserts the planned tables</summary>
internal static class SqlTableWriter
{
    private const int BatchSize = 5_000;
    private const SqlBulkCopyOptions CopyOptions = SqlBulkCopyOptions.TableLock | SqlBulkCopyOptions.KeepNulls;

    public static async Task WriteAsync(FeederModel model, RunRequest request, IReadOnlyList<TablePlan> plan, Action<int> onRowsWritten, CancellationToken cancellationToken)
    {
        await using var connection = await model.OpenConnectionAsync(request.Database, cancellationToken);

        foreach (var table in plan)
        {
            try { await WriteTableAsync(connection, table, model.EnforceForeignKeys, onRowsWritten, cancellationToken); }
            catch (Exception exception) { throw new InvalidOperationException($"{table.Entity.Table} : {exception.Message}", exception); }
        }
    }

    private static async Task WriteTableAsync(SqlConnection connection, TablePlan table, bool checkConstraints, Action<int> onRowsWritten, CancellationToken cancellationToken)
    {
        var properties = table.Entity.WritableProperties.ToArray();

        // if enforcing the foreign key is requested, adds it to the bulk copy options
        var options = checkConstraints
            ? CopyOptions | SqlBulkCopyOptions.CheckConstraints
            : CopyOptions;

        using var bulkCopy = new SqlBulkCopy(connection, options, null)
        {
            DestinationTableName = table.Entity.QualifiedName(),
            BatchSize = BatchSize,
            BulkCopyTimeout = 0,
        };

        using var batch = new DataTable();

        foreach (var property in properties)
        {
            bulkCopy.ColumnMappings.Add(property.Column, property.Column);
            batch.Columns.Add(property.Column, typeof(object));
        }

        // for each property : fetch the random value generator delegate
        var generatorDelegates = properties.Select(property => GetDatabaseValueGenerator(property, table, checkConstraints)).ToArray();

        // array representing one row, filled with random values
        var rowValues = new object[generatorDelegates.Length];

        for (var count = 0; count < table.RowCount; count += BatchSize)
        {
            var batchEnd = Math.Min(count + BatchSize, table.RowCount);

            for (var rowIndex = count; rowIndex < batchEnd; rowIndex++)
            {
                for (var columnIndex = 0; columnIndex < generatorDelegates.Length; columnIndex++)
                    rowValues[columnIndex] = generatorDelegates[columnIndex](rowIndex); //generate the value for the cell using the matching delegate

                batch.Rows.Add(rowValues);
            }

            await bulkCopy.WriteToServerAsync(batch, cancellationToken);
            onRowsWritten(batchEnd - count);

            batch.Clear();
        }
    }

    private static Func<int, object> GetDatabaseValueGenerator(PropertyMetadata property, TablePlan table, bool foreignKeysEnforced)
    {
        var generate = ColumnValueGenerator.For(property, table, foreignKeysEnforced);
        var converter = property.EfProperty.GetTypeMapping().Converter;

        return converter is null
            ? row => ToDatabaseValue(generate(row))
            : row => ToDatabaseValue(converter.ConvertToProvider(generate(row)));

        // SqlBulkCopy bypasses EF conversion, so null and the types it cannot send are converted here
        static object ToDatabaseValue(object value) => value switch
        {
            null => DBNull.Value,
            DateOnly date => date.ToDateTime(TimeOnly.MinValue),
            TimeOnly time => time.ToTimeSpan(),
            _ => value
        };
    }
}
