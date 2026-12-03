using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Buffers.Binary;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder;

public static class RandomValueGenerator
{
    private static readonly HashSet<Type> Supported = [typeof(string), typeof(Guid), typeof(bool), typeof(byte), typeof(sbyte), typeof(short), typeof(ushort), typeof(int), typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal), typeof(DateTime), typeof(DateTimeOffset), typeof(DateOnly), typeof(TimeOnly), typeof(TimeSpan), typeof(byte[])];

    public static void Validate(PropertyMetadata property)
    {
        var type = Nullable.GetUnderlyingType(property.Property.ClrType) ?? property.Property.ClrType;
        if (!Supported.Contains(type) && !type.IsEnum) throw new ArgumentException($"Random generation does not support {property.Name} ({type.Name}).");
        if (type.IsEnum && Enum.GetValues(type).Length == 0) throw new ArgumentException($"Enum {type.Name} has no defined values.");
    }

    public static Guid GetGuid(Guid runId, string entity, long rowIndex)
    {
        return GuidFromSeed(SHA256.HashData(Encoding.UTF8.GetBytes($"{runId:N}:{entity}")), rowIndex);
    }

    private static Guid GuidFromSeed(byte[] seed, long rowIndex)
    {
        Span<byte> input = stackalloc byte[40];
        seed.CopyTo(input);
        BinaryPrimitives.WriteInt64LittleEndian(input[32..], rowIndex);
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(input, hash);
        return new Guid(hash[..16]);
    }

    internal static Func<long, object?> CreateFactory(PropertyMetadata property, PlannedTable table, Guid runId, Random random)
    {
        if (property.PrimaryKey || table.Request.Parent?.ForeignKey == property.Name)
        {
            var parent = property.PrimaryKey ? null : table.Request.Parent;
            var seed = SHA256.HashData(Encoding.UTF8.GetBytes($"{runId:N}:{parent?.Entity ?? table.Entity.Id}"));
            var divisor = parent?.ChildrenPerParent ?? 1;
            return index => GuidFromSeed(seed, index / divisor);
        }
        if (table.Request.Values?.TryGetValue(property.Name, out var value) == true)
        {
            var fixedValue = ParseFixed(property, value);
            return _ => fixedValue;
        }
        var type = Nullable.GetUnderlyingType(property.Property.ClrType) ?? property.Property.ClrType;
        if (type.IsEnum)
        {
            var values = Enum.GetValues(type);
            return _ => values.GetValue(random.Next(values.Length));
        }
        return index => Generate(property, table, runId, index, random);
    }

    public static object? ParseFixed(PropertyMetadata property, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Null)
        {
            if (!property.Nullable) throw new ArgumentException($"{property.Name} does not accept null.");
            return null;
        }
        var type = Nullable.GetUnderlyingType(property.Property.ClrType) ?? property.Property.ClrType;
        try
        {
            object? result;
            if (type.IsEnum)
            {
                result = value.ValueKind == JsonValueKind.String ? Enum.Parse(type, value.GetString()!, true) : Enum.ToObject(type, Convert.ChangeType(value.GetDecimal(), Enum.GetUnderlyingType(type), System.Globalization.CultureInfo.InvariantCulture));
                if (!Enum.IsDefined(type, result)) throw new ArgumentException("Use a defined enum value.");
            }
            else result = JsonSerializer.Deserialize(value.GetRawText(), type, new JsonSerializerOptions { NumberHandling = JsonNumberHandling.AllowReadingFromString });
            if (result is string s && property.Property.GetMaxLength() is int max && s.Length > max) throw new ArgumentException($"Maximum length is {max}.");
            return result;
        }
        catch (Exception ex) when (ex is JsonException or FormatException or ArgumentException or OverflowException)
        {
            throw new ArgumentException($"Invalid fixed value for {property.Name}: {ex.Message}", ex);
        }
    }

    internal static object? Generate(PropertyMetadata property, PlannedTable table, Guid runId, long index, Random random)
    {
        if (property.PrimaryKey) return GetGuid(runId, table.Entity.Id, index);
        if (table.Request.Parent is { } parent && parent.ForeignKey == property.Name)
            return GetGuid(runId, parent.Entity, index / parent.ChildrenPerParent);
        if (table.Request.Values?.TryGetValue(property.Name, out var value) == true) return ParseFixed(property, value);
        var type = Nullable.GetUnderlyingType(property.Property.ClrType) ?? property.Property.ClrType;
        if (type.IsEnum) { var values = Enum.GetValues(type); return values.GetValue(random.Next(values.Length)); }
        if (type == typeof(string))
        {
            var size = Math.Min(property.Property.GetMaxLength() ?? 24, 24);
            return Convert.ToHexString(RandomNumberGenerator.GetBytes((size + 1) / 2))[..size];
        }
        if (type == typeof(Guid)) return Guid.NewGuid();
        if (type == typeof(bool)) return random.Next(2) == 1;
        if (type == typeof(byte[])) return RandomNumberGenerator.GetBytes(Math.Min(property.Property.GetMaxLength() ?? 16, 16));
        if (type == typeof(DateTime)) return DateTime.UtcNow.AddSeconds(-random.Next(31_536_000));
        if (type == typeof(DateTimeOffset)) return DateTimeOffset.UtcNow.AddSeconds(-random.Next(31_536_000));
        if (type == typeof(DateOnly)) return DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-random.Next(365));
        if (type == typeof(TimeOnly)) return TimeOnly.FromTimeSpan(TimeSpan.FromSeconds(random.Next(86400)));
        if (type == typeof(TimeSpan)) return TimeSpan.FromSeconds(random.Next(86400));
        if (type == typeof(decimal))
        {
            var precision = property.Property.GetPrecision() ?? 18;
            var scale = property.Property.GetScale() ?? 2;
            var digits = Math.Clamp(precision - scale, 0, 5);
            return decimal.Round((decimal)random.NextDouble() * (decimal)Math.Pow(10, digits), Math.Min(scale, 28), MidpointRounding.ToZero);
        }
        if (type == typeof(float)) return (float)random.NextDouble() * 100;
        if (type == typeof(double)) return random.NextDouble() * 100;
        return Convert.ChangeType(random.Next(type == typeof(sbyte) ? 128 : type == typeof(byte) ? 256 : type == typeof(short) ? 32768 : 10000), type);
    }
}
