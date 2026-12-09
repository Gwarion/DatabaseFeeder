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

        await using var connection = await model.OpenConnectionAsync(request.Database, cancellationToken);

        foreach (var parent in parents)
        {
            var keys = await FetchAllExistingPrimaryKeyAsync(connection, parent, cancellationToken);

            if (keys.Length <= 0)
                throw new InvalidOperationException($"{parent.Table} is empty. No value to pick from.");

            existingKeys[parent.Id] = keys;
        }

        return existingKeys;
    }

    private static async Task<Guid[]> FetchAllExistingPrimaryKeyAsync(SqlConnection connection, EntityMetadata table, CancellationToken cancellationToken)
    {
        var primaryKey = table.Properties.Single(property => property.IsPrimaryKey);

        await using var command = new SqlCommand($"SELECT {SqlNames.Quote(primaryKey.Column)} FROM {table.QualifiedName()};", connection) { CommandTimeout = 0 };
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var keys = new List<Guid>();

        while (await reader.ReadAsync(cancellationToken))
            keys.Add(reader.GetGuid(0));

        return keys.ToArray();
    }
}
