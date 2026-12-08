using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace DatabaseFeeder.Backend.Model;

internal static class ModelInspector
{
    private const string DefaultSchema = "dbo";

    public static FeederModel Inspect(IModel model) =>
        new(model.GetEntityTypes().Where(IsTable).Select(DescribeEntity).ToArray());

    private static bool IsTable(IEntityType entity) => entity.GetTableName() is not null && !entity.IsOwned();

    private static EntityMetadata DescribeEntity(IEntityType entity)
    {
        var table = StoreObjectIdentifier.Table(entity.GetTableName(), entity.GetSchema());

        var properties = entity.GetProperties()
            .Where(property => property.GetColumnName(table) is not null)
            .Select(property => DescribeProperty(entity, property, table))
            .ToArray();

        return new(entity.Name, entity.HasSharedClrType ? entity.Name : entity.ClrType.Name, entity.GetSchema() ?? DefaultSchema, entity.GetTableName(), properties);
    }

    private static PropertyMetadata DescribeProperty(IEntityType entity, IProperty property, StoreObjectIdentifier table)
    {
        var isPrimaryKey = entity.FindPrimaryKey().Properties.Contains(property);
        var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;

        return new(property.Name, property.GetColumnName(table), property.IsNullable, IsGeneratedByDatabase(), isPrimaryKey, property);

        bool IsGeneratedByDatabase() => IsComputed() || IsRowVersion() || IsValueGeneratedOnStore();
        bool IsComputed() => property.GetComputedColumnSql(table) is not null;
        bool IsRowVersion() => property.IsConcurrencyToken && property.ClrType == typeof(byte[]);
        bool IsValueGeneratedOnStore() => property.ValueGenerated != ValueGenerated.Never && !IsClientGeneratedKey();
        bool IsClientGeneratedKey() => isPrimaryKey && type == typeof(Guid);
    }
}
