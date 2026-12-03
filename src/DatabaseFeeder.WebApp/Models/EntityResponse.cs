namespace DatabaseFeeder.WebApp.Models;

internal sealed record EntityResponse(string Id, string Name, string Schema, string Table, IReadOnlyList<PropertyResponse> Properties)
{
    public static EntityResponse FromMetadata(EntityMetadata entity) =>
        new(entity.Id, entity.Name, entity.Schema, entity.Table, entity.Properties.Select(PropertyResponse.FromMetadata).ToArray());
}
