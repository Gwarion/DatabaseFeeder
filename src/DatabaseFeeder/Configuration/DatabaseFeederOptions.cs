using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Configuration;

/// <summary>
/// Configures <c>AddDatabaseFeeder</c>. Every property without a custom generator keeps the feeder's built-in random value.
/// </summary>
/// <example>
/// <code>
/// services.AddDatabaseFeeder&lt;ShopContext&gt;(feeder => feeder
///     .Entity&lt;User&gt;(user => user
///         .Property(u => u.Email, value => $"user{value.Row}@test.local")
///         .Property(u => u.DisplayName, () => Names.Pick())));
/// </code>
/// </example>
public sealed class DatabaseFeederOptions<TContext> where TContext : DbContext
{
    private readonly List<ValueGeneratorRegistration> _generators = [];

    internal string ConnectionString { get; private set; }

    internal IReadOnlyList<ValueGeneratorRegistration> Generators => _generators;

    /// <summary>Uses this connection string instead of the one <typeparamref name="TContext"/> is configured with.</summary>
    public DatabaseFeederOptions<TContext> UseConnectionString(string connectionString)
    {
        ConnectionString = connectionString;
        return this;
    }

    /// <summary>Sets custom value generators for properties of <typeparamref name="TEntity"/> and of the entities that derive from it.</summary>
    public DatabaseFeederOptions<TContext> Entity<TEntity>(Action<EntityValueGenerators<TEntity>> configure) where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(configure);

        configure(new EntityValueGenerators<TEntity>(_generators));
        return this;
    }
}
