using DatabaseFeeder.DependencyInjection;
using GeneratorKey = (System.Type Entity, string Property);

namespace DatabaseFeeder.Backend.Model;

/// <summary>Attaches the generators configured in AddDatabaseFeeder to the model's properties, once at startup. Fails if one cannot apply.</summary>
internal static class ValueGeneratorBinder
{
    public static FeederModel Bind(FeederModel model, IReadOnlyDictionary<GeneratorKey, Func<ValueContext, object>> generators, IServiceProvider services = null)
    {
        if (generators.Count == 0)
            return model;

        EnsureEveryGeneratorApplies(model, generators.Keys);

        return model with
        {
            Entities = [.. model.Entities.Select(entity => entity with
            {
                Properties = [.. entity.Properties.Select(property => FindGenerator(entity, property, generators) is { } generator
                    ? property with { CustomGenerator = (row, rowCount) => generator(new ValueContext(row, rowCount, services)) ?? NullOrThrow(entity, property) }
                    : property)]
            })]
        };

        object NullOrThrow(EntityMetadata entity, PropertyMetadata property)
        {
            if (property.IsNullable)
                return null;

            throw new InvalidOperationException($"Custom generator for {entity.Name}.{property.Name} returned null  but the column is not nullable");
        }
    }

    private static void EnsureEveryGeneratorApplies(FeederModel model, IEnumerable<GeneratorKey> keys)
    {
        var errors = keys.Select(key => FindProblem(model, key)).OfType<string>().ToArray();

        if (errors.Length > 0)
            throw new InvalidOperationException("DatabaseFeeder value generators are misconfigured:" + Environment.NewLine + string.Join(Environment.NewLine, errors));
    }

    /// <summary>Returns why the generator cannot apply to the properties it targets, or null when it can.</summary>
    private static string FindProblem(FeederModel model, GeneratorKey key)
    {
        var targets = model.Entities
            .Where(entity => entity.ClrType is not null && key.Entity.IsAssignableFrom(entity.ClrType))
            .SelectMany(entity => entity.Properties)
            .Where(property => property.Name == key.Property)
            .ToArray();

        var name = $"{key.Entity.Name}.{key.Property}";

        if (targets.Length == 0)
            return $"{name} has a custom generator but is not a mapped column of a table entity";

        if (targets.Any(property => property.IsPrimaryKey))
            return $"{name} cannot set custom generator for Primary Keys";

        if (targets.Any(property => property.IsDatabaseGenerated))
            return $"{name} cannot set custom generator on SQL Server generated columns";

        return null;
    }

    /// <summary>Walks up from the entity's class to its base classes, so a generator set on a derived entity wins over one set on its base class.</summary>
    private static Func<ValueContext, object> FindGenerator(EntityMetadata entity, PropertyMetadata property, IReadOnlyDictionary<GeneratorKey, Func<ValueContext, object>> generators)
    {
        for (var type = entity.ClrType; type is not null; type = type.BaseType)
            if (generators.TryGetValue((type, property.Name), out var generator))
                return generator;

        return null;
    }
}
