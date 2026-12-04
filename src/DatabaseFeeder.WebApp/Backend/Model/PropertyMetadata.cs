using Microsoft.EntityFrameworkCore.Metadata;

namespace DatabaseFeeder.WebApp.Backend.Model;

internal sealed record PropertyMetadata(
    string Name,
    string Column,
    bool IsNullable,
    bool IsGenerated,
    bool IsPrimaryKey,
    IProperty EfProperty)
{
    public Type ClrType => Nullable.GetUnderlyingType(EfProperty.ClrType) ?? EfProperty.ClrType;

    public string[] EnumValues => ClrType.IsEnum ? Enum.GetNames(ClrType) : [];
}
