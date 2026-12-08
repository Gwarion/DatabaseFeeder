using System.Linq.Expressions;

namespace DatabaseFeeder.Configuration;

/// <summary>
/// Custom value generators for the properties of <typeparamref name="TEntity"/>.
/// Primary keys and database-generated columns cannot have one. On a foreign key, the generator is used only when the run does not link that foreign key to a parent table.
/// </summary>
public sealed class EntityValueGenerators<TEntity> where TEntity : class
{
    private readonly List<ValueGeneratorRegistration> generators;

    internal EntityValueGenerators(List<ValueGeneratorRegistration> generators) => this.generators = generators;

    /// <summary>Generates the property from the row being generated, for example <c>value => $"user{value.Row}@test.local"</c>.</summary>
    public EntityValueGenerators<TEntity> Property<TValue>(Expression<Func<TEntity, TValue>> property, Func<ValueContext, TValue> generator)
    {
        ArgumentNullException.ThrowIfNull(generator);
        return Add(PropertyName(property), context => generator(context));
    }

    /// <summary>Generates the property with a method that needs no context, for example <c>() => Faker.Internet.Email()</c>.</summary>
    public EntityValueGenerators<TEntity> Property<TValue>(Expression<Func<TEntity, TValue>> property, Func<TValue> generator)
    {
        ArgumentNullException.ThrowIfNull(generator);
        return Add(PropertyName(property), _ => generator());
    }

    /// <summary>Generates a property by its EF name, for shadow properties that have no CLR member to select.</summary>
    public EntityValueGenerators<TEntity> Property(string propertyName, Func<ValueContext, object> generator)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        ArgumentNullException.ThrowIfNull(generator);
        return Add(propertyName, generator);
    }

    private EntityValueGenerators<TEntity> Add(string propertyName, Func<ValueContext, object> generator)
    {
        generators.RemoveAll(existing => existing.EntityType == typeof(TEntity) && existing.PropertyName == propertyName);
        generators.Add(new(typeof(TEntity), propertyName, generator));
        return this;
    }

    private static string PropertyName<TValue>(Expression<Func<TEntity, TValue>> property)
    {
        ArgumentNullException.ThrowIfNull(property);

        return property.Body is MemberExpression { Expression: ParameterExpression } member
            ? member.Member.Name
            : throw new ArgumentException($"Select a property of {typeof(TEntity).Name} directly, like x => x.Name. '{property}' is not supported.", nameof(property));
    }
}
