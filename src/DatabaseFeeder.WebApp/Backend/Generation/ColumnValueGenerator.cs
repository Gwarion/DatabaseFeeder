using System.Security.Cryptography;
using DatabaseFeeder.WebApp.Backend.Model;

namespace DatabaseFeeder.WebApp.Backend.Generation;

internal static class ColumnValueGenerator
{
    private const int MaxStringLength = 24;
    private const int MaxBinaryLength = 16;
    private const int MaxInteger = 10_000;
    private const double MaxFloatingPoint = 100;
    private const int MaxDecimalIntegerDigits = 5;
    private const int DefaultDecimalPrecision = 18;
    private const int DefaultDecimalScale = 2;
    private const int MaxDecimalScale = 28;
    private const string Alphabet = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    private static readonly TimeSpan DateRange = TimeSpan.FromDays(365);
    private static readonly TimeSpan TimeOfDayRange = TimeSpan.FromDays(1);

    public static object Generate(PropertyMetadata property, PlannedTable table, int row)
    {
        if (property.IsPrimaryKey)
            return table.PrimaryKeys[row];

        if (table.ForeignKeys.SingleOrDefault(foreignKey => foreignKey.Property == property.Name) is { } foreignKey)
            return foreignKey.ParentKeys[row];

        return RandomValue(property);
    }

    private static object RandomValue(PropertyMetadata property)
    {
        var type = property.ClrType;

        return type switch
        {
            { IsEnum: true } => RandomEnum(type),
            _ when IsInteger() => Convert.ChangeType(Random.Shared.Next(IntegerUpperBound()), type),
            _ when type == typeof(string) => Random.Shared.GetString(Alphabet, MaxLength(MaxStringLength)),
            _ when type == typeof(byte[]) => RandomNumberGenerator.GetBytes(MaxLength(MaxBinaryLength)),
            _ when type == typeof(Guid) => Guid.NewGuid(),
            _ when type == typeof(bool) => Random.Shared.Next(2) == 1,
            _ when type == typeof(decimal) => RandomDecimal(property),
            _ when type == typeof(double) => Random.Shared.NextDouble() * MaxFloatingPoint,
            _ when type == typeof(float) => (float)(Random.Shared.NextDouble() * MaxFloatingPoint),
            _ when type == typeof(DateTime) => RandomPastDate(),
            _ when type == typeof(DateTimeOffset) => new DateTimeOffset(RandomPastDate()),
            _ when type == typeof(DateOnly) => DateOnly.FromDateTime(RandomPastDate()),
            _ when type == typeof(TimeOnly) => TimeOnly.FromTimeSpan(RandomSpan(TimeOfDayRange)),
            _ when type == typeof(TimeSpan) => RandomSpan(TimeOfDayRange),
            _ => throw new NotSupportedException($"Random generation does not support {property.Name} ({type.Name}).")
        };

        bool IsInteger() => Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.UInt64;

        int IntegerUpperBound() => Type.GetTypeCode(type) switch
        {
            TypeCode.SByte => sbyte.MaxValue + 1,
            TypeCode.Byte => byte.MaxValue + 1,
            _ => MaxInteger
        };

        int MaxLength(int cap) => Math.Min(property.EfProperty.GetMaxLength() ?? cap, cap);
    }

    private static object RandomEnum(Type type)
    {
        var values = Enum.GetValues(type);
        return values.GetValue(Random.Shared.Next(values.Length));
    }

    private static decimal RandomDecimal(PropertyMetadata property)
    {
        var precision = property.EfProperty.GetPrecision() ?? DefaultDecimalPrecision;
        var scale = Math.Min(property.EfProperty.GetScale() ?? DefaultDecimalScale, MaxDecimalScale);
        var magnitude = (decimal)Math.Pow(10, Math.Clamp(precision - scale, 0, MaxDecimalIntegerDigits));

        return decimal.Round((decimal)Random.Shared.NextDouble() * magnitude, scale, MidpointRounding.ToZero);
    }

    private static DateTime RandomPastDate() => DateTime.UtcNow - RandomSpan(DateRange);

    private static TimeSpan RandomSpan(TimeSpan range) => TimeSpan.FromSeconds(Random.Shared.NextDouble() * range.TotalSeconds);
}
