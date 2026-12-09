using DatabaseFeeder.Backend.Generation.Requests;
using DatabaseFeeder.Backend.Model;
using Microsoft.Data.SqlClient;

namespace DatabaseFeeder.Backend.Execution;

/// <summary>Reads the primary keys already in the parent tables of the "existing rows" relationships, so the planner can pick from them</summary>
internal static class SqlExistingKeyReader
{
    public static async Task<IReadOnlyDictionary<string, Guid[]>> ReadAsync(FeederModel model, RunRequest request, CancellationToken cancellationToken)
    {
        var parents = request.ExistingParentLinks
            .Select(relationship => model.GetEntity(relationship.ParentEntity))
            .DistinctBy(parent => parent.Id)
            .ToArray();

        var existingKeys = new Dictionary<string, Guid[]>();

        await using var connection = new SqlConnection(model.GetDatabaseConnectionString(request.Database));
        await connection.OpenAsync(cancellationToken);

        foreach (var parent in parents)
        {
            var keys = await ReadKeysAsync(connection, parent, cancellationToken);

            existingKeys[parent.Id] = keys.Length > 0
                ? keys
                : throw new InvalidOperationException($"{parent.Table} has no rows to reference. Feed it first, or select it and link it with another kind.");
        }

        return existingKeys;
    }

    private static async Task<Guid[]> ReadKeysAsync(SqlConnection connection, EntityMetadata parent, CancellationToken cancellationToken)
    {
        var primaryKey = parent.Properties.Single(property => property.IsPrimaryKey);

        await using var command = new SqlCommand($"SELECT {SqlNames.Quote(primaryKey.Column)} FROM {parent.QualifiedName()};", connection) { CommandTimeout = 0 };
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var keys = new List<Guid>();

        while (await reader.ReadAsync(cancellationToken))
            keys.Add(reader.GetGuid(0));

        return [.. keys];
    }
}
