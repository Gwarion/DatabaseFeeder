using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace DatabaseFeeder.Backend.Model;

/// <summary>Produces a value for one row of a table: the row's index and the table's row count in this run.</summary>
internal delegate object CustomValueGenerator(int row, int rowCount);

internal sealed record PropertyMetadata(
    string Name,
    string Column,
    bool IsNullable,
    bool IsDatabaseGenerated,
    bool IsPrimaryKey,
    IProperty EfProperty)
{
    /// <summary>Set when the host app configured a generator for this property; null means the built-in random value.</summary>
    public CustomValueGenerator CustomGenerator { get; init; }

    public Type ClrType => Nullable.GetUnderlyingType(EfProperty.ClrType) ?? EfProperty.ClrType;

    public string[] EnumValues => ClrType.IsEnum ? Enum.GetNames(ClrType) : [];

    /// <summary>Describes a mapped column, and whether the database generates it (identity, computed, rowversion) so the feeder skips it.</summary>
    public static PropertyMetadata From(IEntityType entity, IProperty property, StoreObjectIdentifier table)
    {
        var isPrimaryKey = entity.FindPrimaryKey().Properties.Contains(property);

        return new(property.Name, property.GetColumnName(table), property.IsNullable, IsGeneratedByDatabase(), isPrimaryKey, property);

        bool IsGeneratedByDatabase() => IsComputed() || IsRowVersion() || IsValueGeneratedOnStore();
        bool IsComputed() => property.GetComputedColumnSql(table) is not null;
        bool IsRowVersion() => property.IsConcurrencyToken && property.ClrType == typeof(byte[]);
        bool IsValueGeneratedOnStore() => property.ValueGenerated != ValueGenerated.Never && !IsClientGeneratedKey();
        bool IsClientGeneratedKey() => isPrimaryKey && property.ClrType == typeof(Guid); // a key is never nullable
    }
}
