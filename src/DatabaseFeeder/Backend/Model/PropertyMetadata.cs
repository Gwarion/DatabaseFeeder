using Microsoft.EntityFrameworkCore.Metadata;

namespace DatabaseFeeder.Backend.Model;

/// <summary>Produces a value for one row of a table: the row's index and the table's row count in this run.</summary>
internal delegate object CustomValueGenerator(int row, int rowCount);

internal sealed record PropertyMetadata(
    string Name,
    string Column,
    bool IsNullable,
    bool IsGenerated,
    bool IsPrimaryKey,
    IProperty EfProperty)
{
    /// <summary>Set when the host app configured a generator for this property; null means the built-in random value.</summary>
    public CustomValueGenerator CustomGenerator { get; init; }

    public Type ClrType => Nullable.GetUnderlyingType(EfProperty.ClrType) ?? EfProperty.ClrType;

    public string[] EnumValues => ClrType.IsEnum ? Enum.GetNames(ClrType) : [];
}
