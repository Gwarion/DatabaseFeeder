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
        // Validate every selected table before the first write.
        foreach (var table in plan) await ValidateSchemaAsync(connection, table.Entity, cancellationToken);
        var random = new Random();
        foreach (var table in plan)
        {
            var properties = table.Entity.Properties.Where(p => !p.Generated).ToArray();
            var factories = properties.Select(p => RandomValueGenerator.CreateFactory(p, table, runId, random)).ToArray();
            var converters = properties.Select(p => p.Property.GetTypeMapping().Converter).ToArray();
            using var batch = new DataTable();
            foreach (var property in properties)
            {
                var type = property.Property.GetTypeMapping().Converter?.ProviderClrType ?? property.Property.ClrType;
                type = Nullable.GetUnderlyingType(type) ?? type;
                if (type.IsEnum) type = Enum.GetUnderlyingType(type);
                if (type == typeof(DateOnly)) type = typeof(DateTime);
                if (type == typeof(TimeOnly)) type = typeof(TimeSpan);
                batch.Columns.Add(property.Column, type);
            }
            using var bulk = new SqlBulkCopy(connection, SqlBulkCopyOptions.TableLock | SqlBulkCopyOptions.KeepNulls, null)
            {
                DestinationTableName = $"{Quote(table.Entity.Schema)}.{Quote(table.Entity.Table)}",
                BatchSize = BatchSize,
                BulkCopyTimeout = 0,
                EnableStreaming = true
            };
            foreach (var property in properties) bulk.ColumnMappings.Add(property.Column, property.Column);
            for (long offset = 0; offset < table.RowCount;)
            {
                cancellationToken.ThrowIfCancellationRequested();
                batch.Clear();
                var count = (int)Math.Min(BatchSize, table.RowCount - offset);
                for (var index = 0; index < count; index++)
                {
                    if (index % 256 == 0) cancellationToken.ThrowIfCancellationRequested();
                    var values = new object[properties.Length];
                    for (var column = 0; column < properties.Length; column++)
                    {
                        var property = properties[column];
                        var value = factories[column](offset + index);
                        var converter = converters[column];
                        if (converter != null) value = converter.ConvertToProvider(value);
                        if (value is DateOnly date) value = date.ToDateTime(TimeOnly.MinValue);
                        if (value is TimeOnly time) value = time.ToTimeSpan();
                        if (value?.GetType().IsEnum == true) value = Convert.ChangeType(value, Enum.GetUnderlyingType(value.GetType()));
                        values[column] = value ?? DBNull.Value;
                    }
                    batch.Rows.Add(values);
                }
                await bulk.WriteToServerAsync(batch, cancellationToken);
                progress(count);
                offset += count;
            }
        }
    }

    private static string Quote(string value) => "[" + value.Replace("]", "]]", StringComparison.Ordinal) + "]";

    private static async Task ValidateSchemaAsync(SqlConnection connection, EntityMetadata entity, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT c.name, TYPE_NAME(c.system_type_id), c.max_length, c.precision, c.scale,
                   c.is_nullable, c.is_identity, c.is_computed, c.default_object_id
            FROM sys.columns c
            JOIN sys.tables t ON t.object_id = c.object_id
            JOIN sys.schemas s ON s.schema_id = t.schema_id
            WHERE s.name = @schema AND t.name = @table
            """;
        command.Parameters.AddWithValue("@schema", entity.Schema);
        command.Parameters.AddWithValue("@table", entity.Table);
        var columns = new Dictionary<string, SqlColumn>(StringComparer.Ordinal);
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
                columns.Add(reader.GetString(0), new(reader.GetString(1), reader.GetInt16(2), reader.GetByte(3), reader.GetByte(4), reader.GetBoolean(5), reader.GetBoolean(6), reader.GetBoolean(7), reader.GetInt32(8) != 0));
        if (columns.Count == 0) throw new InvalidOperationException($"Table {entity.Schema}.{entity.Table} does not exist in the selected database.");
        foreach (var property in entity.Properties)
        {
            if (!columns.TryGetValue(property.Column, out var column)) throw new InvalidOperationException($"Missing column {entity.Schema}.{entity.Table}.{property.Column}.");
            var storeType = property.Property.GetColumnType() ?? property.Property.GetRelationalTypeMapping().StoreType;
            var typeName = storeType.Split('(')[0].Trim();
            if (!typeName.Equals(column.Type, StringComparison.OrdinalIgnoreCase) && !(typeName.Equals("rowversion", StringComparison.OrdinalIgnoreCase) && column.Type == "timestamp"))
                throw new InvalidOperationException($"Column {entity.Table}.{property.Column} has SQL type {column.Type}; EF expects {storeType}.");
            if (property.Nullable != column.Nullable) throw new InvalidOperationException($"Nullability mismatch on {entity.Table}.{property.Column}.");
            if (!property.Generated && (column.Identity || column.Computed || column.Type == "timestamp")) throw new InvalidOperationException($"Column {entity.Table}.{property.Column} is generated by SQL Server but not configured that way in EF.");
            if (property.Generated && !column.Identity && !column.Computed && !column.Default && !column.Nullable && column.Type != "timestamp") throw new InvalidOperationException($"Column {entity.Table}.{property.Column} is omitted by EF but has no database generator/default.");
            var max = property.Property.GetMaxLength();
            if (max.HasValue && column.Length != -1 && max.Value > column.Length / (column.Type is "nvarchar" or "nchar" ? 2 : 1))
                throw new InvalidOperationException($"Column {entity.Table}.{property.Column} is shorter than its EF mapping.");
            if (column.Type is "decimal" or "numeric" && (property.Property.GetPrecision() is int precision && precision != column.Precision || property.Property.GetScale() is int scale && scale != column.Scale))
                throw new InvalidOperationException($"Precision or scale mismatch on {entity.Table}.{property.Column}.");
        }
        foreach (var (name, column) in columns)
            if (!entity.Properties.Any(p => p.Column == name) && !column.Nullable && !column.Identity && !column.Computed && !column.Default && column.Type != "timestamp")
                throw new InvalidOperationException($"Required column {entity.Table}.{name} has no EF mapping or SQL default.");
    }

    private sealed record SqlColumn(string Type, short Length, byte Precision, byte Scale, bool Nullable, bool Identity, bool Computed, bool Default);
}
