using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace DatabaseFeeder.Backend.Model;

internal sealed record FeederModel(IReadOnlyList<EntityMetadata> Entities, string ConnectionString)
{
    public string DefaultDatabase { get; } = new SqlConnectionStringBuilder(ConnectionString).InitialCatalog;
    public bool EnforceForeignKeys { get; init; }
    
    public static FeederModel FromContext(DbContext context, string connectionString = null)
    {
        return new
        (
            [.. context.Model.GetEntityTypes().Where(IsTable).Select(EntityMetadata.From)],
            connectionString ?? context.Database.GetConnectionString()
        );

        static bool IsTable(IEntityType entity) => entity.GetTableName() is not null && !entity.IsOwned() && entity.FindPrimaryKey() is not null;
    }

    public EntityMetadata GetEntity(string id)
        => Entities.Single(entity => entity.Id == id);

    public async Task<SqlConnection> OpenConnectionAsync(string database, CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(new SqlConnectionStringBuilder(ConnectionString) { InitialCatalog = database }.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
