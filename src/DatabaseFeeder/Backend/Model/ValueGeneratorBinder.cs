using DatabaseFeeder.Configuration;

namespace DatabaseFeeder.Backend.Model;

/// <summary>Attaches the generators configured in AddDatabaseFeeder to the inspected properties, and rejects the ones that cannot apply.</summary>
internal static class ValueGeneratorBinder
{
    public static FeederModel Bind(FeederModel model, IReadOnlyList<ValueGeneratorRegistration> generators, IServiceProvider services = null)
    {
        if (generators.Count == 0)
            return model;

        var matchedGenerators = new HashSet<ValueGeneratorRegistration>();
        var errors = new List<string>();

        var entities = model.Entities
            .Select(entity => entity with { Properties = [.. entity.Properties.Select(property => BindProperty(entity, property))] })
            .ToArray();

        errors.AddRange(generators.Except(matchedGenerators).Select(generator =>
            $"{generator.EntityType.Name}.{generator.PropertyName} has a custom generator but is not a mapped column of a table entity."));

        if (errors.Count > 0)
            throw new InvalidOperationException("DatabaseFeeder value generators are misconfigured:" + Environment.NewLine + string.Join(Environment.NewLine, errors));

        return model with { Entities = entities };

        PropertyMetadata BindProperty(EntityMetadata entity, PropertyMetadata property)
        {
            var generator = FindGenerator(entity, property);

            if (generator is null)
                return property;

            matchedGenerators.Add(generator);

            if (property.IsPrimaryKey || property.IsDatabaseGenerated)
            {
                var reason = property.IsPrimaryKey ? "the feeder generates primary keys so children can reference them" : "the database generates this column";
                errors.Add($"{entity.Name}.{property.Name} cannot have a custom generator: {reason}.");
                return property;
            }

            return property with { CustomGenerator = (row, rowCount) => Generate(generator, property, new ValueContext(row, rowCount, Random.Shared, services)) };
        }

        /// <summary>A generator set on a derived entity wins over one set on its base class.</summary>
        ValueGeneratorRegistration FindGenerator(EntityMetadata entity, PropertyMetadata property) => entity.ClrType is null
            ? null
            : generators
                .Where(generator => generator.PropertyName == property.Name && generator.EntityType.IsAssignableFrom(entity.ClrType))
                .OrderByDescending(generator => InheritanceDepth(generator.EntityType))
                .FirstOrDefault();
    }

    private static object Generate(ValueGeneratorRegistration generator, PropertyMetadata property, ValueContext context) =>
        generator.Generate(context)
        ?? (property.IsNullable ? null : throw new InvalidOperationException($"The custom generator for {generator.EntityType.Name}.{property.Name} returned null, but the column is not nullable."));

    private static int InheritanceDepth(Type type)
    {
        var depth = 0;
        for (var current = type; current is not null; current = current.BaseType)
            depth++;
        return depth;
    }
}
