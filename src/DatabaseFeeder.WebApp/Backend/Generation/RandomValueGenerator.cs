using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder;

internal static class RandomValueGenerator
{
    private static readonly HashSet<Type> Supported = [typeof(string), typeof(Guid), typeof(bool), typeof(byte), typeof(sbyte), typeof(short), typeof(ushort), typeof(int), typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal), typeof(DateTime), typeof(DateTimeOffset), typeof(DateOnly), typeof(TimeOnly), typeof(TimeSpan), typeof(byte[])];

    public static void Validate(PropertyMetadata property)
    {
        var type = Nullable.GetUnderlyingType(property.Property.ClrType) ?? property.Property.ClrType;
        if (!Supported.Contains(type) && !type.IsEnum)
        {
            throw new ArgumentException($"Random generation does not support {property.Name} ({type.Name}).");
        }

        if (type.IsEnum && Enum.GetValues(type).Length == 0)
        {
            throw new ArgumentException($"Enum {type.Name} has no defined values.");
        }
    }

    private static byte[] CreateSeed(Guid runId, string entity) =>
        SHA256.HashData(Encoding.UTF8.GetBytes($"{runId:N}:{entity}"));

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
        var relationship = table.Relationships.SingleOrDefault(relation => relation.ForeignKey == property.Name);
        if (property.PrimaryKey || relationship != null)
        {
            var seed = CreateSeed(runId, relationship?.ParentEntity ?? table.Entity.Id);
            if (relationship?.RandomParentCount is { } parentCount)
            {
                return _ => GuidFromSeed(seed, random.NextInt64(parentCount));
            }
            return index => GuidFromSeed(seed, relationship?.GetParentRow(index) ?? index);
        }
        var type = Nullable.GetUnderlyingType(property.Property.ClrType) ?? property.Property.ClrType;
        if (type.IsEnum)
        {
            var values = Enum.GetValues(type);
            return _ => values.GetValue(random.Next(values.Length));
        }
        if (type == typeof(string))
        {
            var length = Math.Min(property.Property.GetMaxLength() ?? property.Property.GetRelationalTypeMapping().Size ?? 24, 24);
            return _ => Convert.ToHexString(RandomNumberGenerator.GetBytes((length + 1) / 2))[..length];
        }
        if (type == typeof(byte[]))
        {
            var length = Math.Min(property.Property.GetMaxLength() ?? property.Property.GetRelationalTypeMapping().Size ?? 16, 16);
            return _ => RandomNumberGenerator.GetBytes(length);
        }
        if (type == typeof(Guid))
        {
            return _ => Guid.NewGuid();
        }

        if (type == typeof(bool))
        {
            return _ => random.Next(2) == 1;
        }

        var now = DateTimeOffset.UtcNow;
        if (type == typeof(DateTime))
        {
            return _ => now.UtcDateTime.AddSeconds(-random.Next(31_536_000));
        }

        if (type == typeof(DateTimeOffset))
        {
            return _ => now.AddSeconds(-random.Next(31_536_000));
        }

        if (type == typeof(DateOnly))
        {
            return _ => DateOnly.FromDateTime(now.UtcDateTime).AddDays(-random.Next(365));
        }

        if (type == typeof(TimeOnly))
        {
            return _ => TimeOnly.FromTimeSpan(TimeSpan.FromSeconds(random.Next(86400)));
        }

        if (type == typeof(TimeSpan))
        {
            return _ => TimeSpan.FromSeconds(random.Next(86400));
        }

        if (type == typeof(decimal))
        {
            var mapping = property.Property.GetRelationalTypeMapping();
            var precision = property.Property.GetPrecision() ?? mapping.Precision ?? 18;
            var scale = property.Property.GetScale() ?? mapping.Scale ?? 2;
            var magnitude = (decimal)Math.Pow(10, Math.Clamp(precision - scale, 0, 5));
            return _ => decimal.Round((decimal)random.NextDouble() * magnitude, Math.Min(scale, 28), MidpointRounding.ToZero);
        }
        if (type == typeof(float))
        {
            return _ => (float)random.NextDouble() * 100;
        }

        if (type == typeof(double))
        {
            return _ => random.NextDouble() * 100;
        }

        var upperBound = type == typeof(sbyte) ? 128 : type == typeof(byte) ? 256 : type == typeof(short) ? 32768 : 10000;
        return _ => Convert.ChangeType(random.Next(upperBound), type);
    }
}
