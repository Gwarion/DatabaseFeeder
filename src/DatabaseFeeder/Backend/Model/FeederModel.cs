using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace DatabaseFeeder.Backend.Model;

internal sealed record FeederModel(IReadOnlyList<EntityMetadata> Entities, string ConnectionString)
{
    /// <summary>The database of the configured connection string, preselected in the UI.</summary>
    public string DefaultDatabase { get; } = new SqlConnectionStringBuilder(ConnectionString).InitialCatalog;

    /// <summary>Set by EnableForeignKeyConstraints(): inserts check the constraints, so every foreign key must be linked.</summary>
    public bool EnforceForeignKeys { get; init; }

    public static FeederModel FromContext(DbContext context, string connectionString = null)
    {
        return new
        (
            [.. context.Model.GetEntityTypes().Where(IsTable).Select(EntityMetadata.From)],
            connectionString ?? context.Database.GetConnectionString()
        );

        static bool IsTable(IEntityType entity) => entity.GetTableName() is not null && !entity.IsOwned();
    }

    public EntityMetadata GetEntity(string id)
        => Entities.Single(entity => entity.Id == id);

    public string GetDatabaseConnectionString(string database)
        => new SqlConnectionStringBuilder(ConnectionString) { InitialCatalog = database }.ConnectionString;
}
