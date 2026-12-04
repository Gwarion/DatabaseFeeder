using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder;

internal sealed class SqlBulkWriter(IFeederMetadata metadata)
{
    private const int BatchSize = 5000;

    public async Task WriteAsync(Guid runId, string database, IReadOnlyList<PlannedTable> plan, Action<long> progress, CancellationToken cancellationToken)
    {
        var builder = new SqlConnectionStringBuilder(metadata.GetConnectionString()) { InitialCatalog = database };
        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        foreach (var table in plan)
        {
            await SqlSchemaValidator.ValidateAsync(connection, table.Entity, cancellationToken);
        }
        var random = new Random();
        foreach (var table in plan)
        {
            await WriteTableAsync(connection, table, runId, random, progress, cancellationToken);
        }
    }

    private static async Task WriteTableAsync(SqlConnection connection, PlannedTable table, Guid runId, Random random, Action<long> progress, CancellationToken cancellationToken)
    {
        var properties = table.Entity.Properties.Where(property => !property.Generated).ToArray();
        var factories = properties.Select(property => CreateProviderFactory(property, table, runId, random)).ToArray();
        using var batch = CreateBatch(properties);
        using var bulk = new SqlBulkCopy(connection, SqlBulkCopyOptions.TableLock | SqlBulkCopyOptions.KeepNulls, null)
        {
            DestinationTableName = $"{Quote(table.Entity.Schema)}.{Quote(table.Entity.Table)}",
            BatchSize = BatchSize,
            BulkCopyTimeout = 0
        };
        foreach (var property in properties)
        {
            bulk.ColumnMappings.Add(property.Column, property.Column);
        }
        for (long offset = 0; offset < table.RowCount;)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = (int)Math.Min(BatchSize, table.RowCount - offset);
            FillBatch(batch, factories, offset, count, cancellationToken);
            await bulk.WriteToServerAsync(batch, cancellationToken);
            progress(count);
            offset += count;
        }
    }

    private static DataTable CreateBatch(IEnumerable<PropertyMetadata> properties)
    {
        var batch = new DataTable();
        foreach (var property in properties)
        {
            var type = property.Property.GetTypeMapping().Converter?.ProviderClrType ?? property.Property.ClrType;
            type = Nullable.GetUnderlyingType(type) ?? type;
            if (type.IsEnum)
            {
                type = Enum.GetUnderlyingType(type);
            }

            if (type == typeof(DateOnly))
            {
                type = typeof(DateTime);
            }

            if (type == typeof(TimeOnly))
            {
                type = typeof(TimeSpan);
            }

            batch.Columns.Add(property.Column, type);
        }
        return batch;
    }

    private static Func<long, object> CreateProviderFactory(PropertyMetadata property, PlannedTable table, Guid runId, Random random)
    {
        var generate = RandomValueGenerator.CreateFactory(property, table, runId, random);
        var converter = property.Property.GetTypeMapping().Converter;
        return index =>
        {
            var value = generate(index);
            if (converter != null)
            {
                value = converter.ConvertToProvider(value);
            }

            return value switch
            {
                null => DBNull.Value,
                DateOnly date => date.ToDateTime(TimeOnly.MinValue),
                TimeOnly time => time.ToTimeSpan(),
                Enum enumeration => Convert.ChangeType(enumeration, Enum.GetUnderlyingType(enumeration.GetType())),
                _ => value
            };
        };
    }

    private static void FillBatch(DataTable batch, Func<long, object>[] factories, long offset, int count, CancellationToken cancellationToken)
    {
        batch.Clear();
        for (var index = 0; index < count; index++)
        {
            if (index % 256 == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var values = new object[factories.Length];
            for (var column = 0; column < factories.Length; column++)
            {
                values[column] = factories[column](offset + index);
            }
            batch.Rows.Add(values);
        }
    }

    private static string Quote(string value) => "[" + value.Replace("]", "]]", StringComparison.Ordinal) + "]";
}
