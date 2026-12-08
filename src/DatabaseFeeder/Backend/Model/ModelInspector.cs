using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace DatabaseFeeder.Backend.Model;

/// <summary>Reads the tables, columns and foreign keys the feeder needs from the EF model.</summary>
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

        var foreignKeys = entity.GetForeignKeys().ToArray();
        var parents = foreignKeys
            .Where(foreignKey => foreignKey.PrincipalEntityType != entity)
            .GroupBy(foreignKey => foreignKey.PrincipalEntityType.Name)
            .Select(group => new ParentReference(group.Key, group.Any(foreignKey => foreignKey.IsRequired)))
            .ToArray();

        return new(entity.Name, entity.HasSharedClrType ? entity.Name : entity.ClrType.Name, entity.GetSchema() ?? DefaultSchema, entity.GetTableName(), properties)
        {
            ClrType = entity.HasSharedClrType ? null : entity.ClrType,
            Parents = parents,
            IsSelfReferencing = foreignKeys.Any(foreignKey => foreignKey.PrincipalEntityType == entity)
        };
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
