using DatabaseFeeder.DependencyInjection;
using GeneratorKey = (System.Type Entity, string Property);

namespace DatabaseFeeder.Backend.Model;

internal static class ValueGeneratorBinder
{
    /// <summary>Validates the generators, then returns the model with each property's generator attached</summary>
    public static FeederModel Bind(FeederModel model, IReadOnlyDictionary<GeneratorKey, Func<ValueContext, object>> generators)
    {
        if (generators.Count == 0)
            return model;

        EnsureEveryGeneratorApplies(model, generators.Keys);

        // rebuild every entity with its properties, attaching the custom generator if any was provided
        var entities = new List<EntityMetadata>();

        foreach (var entity in model.Entities)
        {
            var properties = new List<PropertyMetadata>();

            foreach (var property in entity.Properties)
            {
                var generator = FindGenerator(entity, property, generators);

                // no custom generator : keep the property as is, the default random value applies
                if (generator is null)
                {
                    properties.Add(property);
                    continue;
                }

                // the generator replaces the SQL default if any, so the column is written by the feeder
                properties.Add(property with { CustomGenerator = CreateCustomGenerator(entity, property, generator), IsDatabaseGenerated = false });
            }

            entities.Add(entity with { Properties = properties });
        }

        return model with { Entities = entities };
    }

    /// <summary>Wraps the user's generator : gives it the row context and checks a null result against the column</summary>
    private static CustomValueGenerator CreateCustomGenerator(EntityMetadata entity, PropertyMetadata property, Func<ValueContext, object> generator)
    {
        return (row, rowCount) =>
        {
            var value = generator(new ValueContext(row, rowCount));

            // null from a generator is only allowed on nullable columns
            if (value is null && !property.IsNullable)
                throw new InvalidOperationException($"Custom generator for {entity.Name}.{property.Name} returned null  but the column is not nullable");

            return value;
        };
    }

    /// <summary>Throws once with every misconfigured generator listed</summary>
    private static void EnsureEveryGeneratorApplies(FeederModel model, IEnumerable<GeneratorKey> keys)
    {
        var errors = keys.Select(key => FindProblem(model, key)).OfType<string>().ToArray();

        if (errors.Length > 0)
            throw new InvalidOperationException("DatabaseFeeder value generators are misconfigured:" + Environment.NewLine + string.Join(Environment.NewLine, errors));
    }

    /// <summary>Returns why the generator cannot apply to the properties it targets, or null when it can</summary>
    private static string FindProblem(FeederModel model, GeneratorKey key)
    {
        // properties the generator targets : same name on its entity type or any derived entity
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

        if (targets.Any(property => property.IsDatabaseGenerated && !property.HasSqlDefault))
            return $"{name} cannot set custom generator on SQL Server generated columns";

        return null;
    }

    /// <summary>Walks up from the entity's class to its base classes, so a generator set on a derived entity wins over one set on its base class</summary>
    private static Func<ValueContext, object> FindGenerator(EntityMetadata entity, PropertyMetadata property, IReadOnlyDictionary<GeneratorKey, Func<ValueContext, object>> generators)
    {
        for (var type = entity.ClrType; type is not null; type = type.BaseType)
            if (generators.TryGetValue((type, property.Name), out var generator))
                return generator;

        return null;
    }
}
