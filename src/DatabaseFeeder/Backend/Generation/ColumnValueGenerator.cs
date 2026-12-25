using DatabaseFeeder.Backend.Model;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace DatabaseFeeder.Backend.Generation;

/// <summary>Decides where each column value comes from and generates the built-in random values per CLR type</summary>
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

    /// <summary>
    /// Decides once per column where its values come from
    /// </summary>
    public static Func<int, object> For(PropertyMetadata property, TablePlan table, bool foreignKeysEnforced = false)
    {
        // primary keys are pre-generated
        if (property.IsPrimaryKey)
            return row => table.PrimaryKeys[row];

        // enforce the foreign key relationship by returning the parent key for the row
        if (table.ForeignKeys.TryGetValue(property.Name, out var parentKeys))
            return row => parentKeys[row];

        // use the injected random value generator if any
        if (property.CustomGenerator is { } custom)
            return row => custom(row, table.RowCount);

        // set nullable foreign key to null if the constraint is enforced and the parent table was not selected
        if (foreignKeysEnforced && property.IsNullable && property.EfProperty.IsForeignKey())
            return _ => null;

        // falls back to the default random generator
        var random = RandomGenerator(property);
        return _ => random();
    }

    /// <summary>Random value for the property CLR type, capped by the size of its column</summary>
    private static Func<object> RandomGenerator(PropertyMetadata property)
    {
        var type = property.ClrType;

        return type switch
        {
            { IsEnum: true } => RandomEnum(type),
            _ when IsInteger() => RandomInteger(type),
            _ when type == typeof(string) => RandomString(MaxLength(MaxStringLength)),
            _ when type == typeof(byte[]) => RandomBytes(MaxLength(MaxBinaryLength)),
            _ when type == typeof(Guid) => () => Guid.NewGuid(),
            _ when type == typeof(bool) => () => Random.Shared.Next(2) == 1,
            _ when type == typeof(decimal) => RandomDecimal(property),
            _ when type == typeof(double) => () => Random.Shared.NextDouble() * MaxFloatingPoint,
            _ when type == typeof(float) => () => (float)(Random.Shared.NextDouble() * MaxFloatingPoint),
            _ when type == typeof(DateTime) => () => RandomPastDate(),
            _ when type == typeof(DateTimeOffset) => () => new DateTimeOffset(RandomPastDate()),
            _ when type == typeof(DateOnly) => () => DateOnly.FromDateTime(RandomPastDate()),
            _ when type == typeof(TimeOnly) => () => TimeOnly.FromTimeSpan(RandomSpan(TimeOfDayRange)),
            _ when type == typeof(TimeSpan) => () => RandomSpan(TimeOfDayRange),
            _ => throw new NotSupportedException($"Random generation does not support {property.Name} ({type.Name}). Configure a custom generator for it in AddDatabaseFeeder.")
        };

        bool IsInteger() => Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.UInt64;

        int MaxLength(int cap) => Math.Min(property.EfProperty.GetRelationalTypeMapping().Size ?? cap, cap);
    }

    private static Func<object> RandomInteger(Type type)
    {
        //if type is byte or sbyte, use sbyte.MaxValue as max value to avoid overflow
        var max = type == typeof(byte) || type == typeof(sbyte) ? sbyte.MaxValue : MaxInteger;
        return () => Convert.ChangeType(Random.Shared.Next(max), type);
    }

    private static Func<object> RandomString(int length)
        => () => Random.Shared.GetString(Alphabet, length);

    private static Func<object> RandomBytes(int length)
        => () => RandomNumberGenerator.GetBytes(length);

    private static Func<object> RandomEnum(Type type)
    {
        var values = Enum.GetValues(type);
        return () => values.GetValue(Random.Shared.Next(values.Length));
    }

    private static Func<object> RandomDecimal(PropertyMetadata property)
    {
        var column = property.EfProperty.GetRelationalTypeMapping();
        var precision = column.Precision ?? DefaultDecimalPrecision;
        var scale = Math.Min(column.Scale ?? DefaultDecimalScale, MaxDecimalScale);
        var magnitude = (decimal)Math.Pow(10, Math.Clamp(precision - scale, 0, MaxDecimalIntegerDigits));

        return () => decimal.Round((decimal)Random.Shared.NextDouble() * magnitude, scale, MidpointRounding.ToZero);
    }

    private static DateTime RandomPastDate()
        => DateTime.UtcNow - RandomSpan(DateRange);

    private static TimeSpan RandomSpan(TimeSpan range)
        => TimeSpan.FromSeconds(Random.Shared.NextDouble() * range.TotalSeconds);
}
