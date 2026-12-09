using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace DatabaseFeeder.DependencyInjection;

public sealed class DatabaseFeederOptions<TContext> where TContext : DbContext
{
    private readonly Dictionary<(Type Entity, string Property), Func<ValueContext, object>> _generators = [];
    internal IReadOnlyDictionary<(Type Entity, string Property), Func<ValueContext, object>> Generators => _generators;

    internal string ConnectionString { get; private set; }
    internal bool ForeignKeyConstraintsEnabled { get; private set; }

    /// <summary>Uses this connection string instead of the one <typeparamref name="TContext"/> is configured with</summary>
    public DatabaseFeederOptions<TContext> UseConnectionString(string connectionString)
    {
        ConnectionString = connectionString;
        return this;
    }

    /// <summary>
    /// Makes the database check foreign key (and CHECK) 
    /// Off (by default) : rows are inserted as generated and an unlinked foreign key gets a random value
    /// On : every foreign key column must be linked to a selected parent table
    /// </summary>
    public DatabaseFeederOptions<TContext> EnableForeignKeyConstraints()
    {
        ForeignKeyConstraintsEnabled = true;
        return this;
    }

    /// <summary>
    /// Generates the property from the row being generated, for example <c>Property((User u) => u.Email, value => $"user{value.Row}@test.local")</c>.
    /// Applies to <typeparamref name="TEntity"/> and the entities that derive from it. Primary keys and database-generated columns cannot have one.
    /// </summary>
    public DatabaseFeederOptions<TContext> UsePropertyValueGenerator<TEntity, TValue>(Expression<Func<TEntity, TValue>> property, Func<ValueContext, TValue> generator) where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(generator);

        return AddGenerator(typeof(TEntity), PropertyName(property), context => generator(context));
    }

    /// <summary>Generates the property with a method that needs no context, for example <c>Property((User u) => u.Email, () => Faker.Internet.Email())</c>.</summary>
    public DatabaseFeederOptions<TContext> UsePropertyValueGenerator<TEntity, TValue>(Expression<Func<TEntity, TValue>> property, Func<TValue> generator) where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(generator);

        return AddGenerator(typeof(TEntity), PropertyName(property), _ => generator());
    }

    /// <summary>Generates a property by its EF name, for shadow properties that have no CLR member to select.</summary>
    public DatabaseFeederOptions<TContext> UsePropertyValueGenerator<TEntity>(string propertyName, Func<ValueContext, object> generator) where TEntity : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        ArgumentNullException.ThrowIfNull(generator);

        return AddGenerator(typeof(TEntity), propertyName, generator);
    }

    /// <summary>A later generator for the same entity and property replaces the earlier one</summary>
    private DatabaseFeederOptions<TContext> AddGenerator(Type entity, string propertyName, Func<ValueContext, object> generator)
    {
        _generators[(entity, propertyName)] = generator;
        return this;
    }

    private static string PropertyName<TEntity, TValue>(Expression<Func<TEntity, TValue>> property)
    {
        ArgumentNullException.ThrowIfNull(property);

        return property.Body is MemberExpression { Expression: ParameterExpression } member
            ? member.Member.Name
            : throw new ArgumentException($"Select a property of {typeof(TEntity).Name} directly, like (User u) => u.Name. '{property}' is not supported.", nameof(property));
    }
}
