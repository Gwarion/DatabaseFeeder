using Microsoft.Data.SqlClient;

namespace DatabaseFeeder.WebApp.Backend.Model;

internal sealed record FeederModel(IReadOnlyList<EntityMetadata> Entities)
{
    public string ConnectionString { get; init; }

    public EntityMetadata GetEntity(string id) => Entities.Single(entity => entity.Id == id);

    public string ConnectionStringFor(string database) =>
        new SqlConnectionStringBuilder(ConnectionString) { InitialCatalog = database }.ConnectionString;
}
