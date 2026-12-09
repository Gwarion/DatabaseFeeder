using DatabaseFeeder.Configuration;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.DependencyInjection;

public sealed class DatabaseFeederOptions<TContext> where TContext : DbContext
{
    private readonly List<ValueGeneratorRegistration> _generators = [];
    internal IReadOnlyList<ValueGeneratorRegistration> Generators => _generators;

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

    /// <summary>Sets custom value generators for properties of <typeparamref name="TEntity"/> and of the entities that derive from it.</summary>
    public DatabaseFeederOptions<TContext> Entity<TEntity>(Action<EntityValueGenerators<TEntity>> configure) where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(configure);

        configure(new EntityValueGenerators<TEntity>(_generators));
        return this;
    }
}
