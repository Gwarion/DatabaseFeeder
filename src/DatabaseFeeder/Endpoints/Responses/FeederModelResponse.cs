using DatabaseFeeder.Backend.Model;

namespace DatabaseFeeder.Endpoints.Responses;

internal sealed record FeederModelResponse(string DefaultDatabase, IReadOnlyList<EntityResponse> Entities)
{
    public static FeederModelResponse From(FeederModel model) => new(model.DefaultDatabase, model.Entities.Select(EntityResponse.From).ToArray());
}

internal sealed record EntityResponse(string Id, string Name, string Schema, string Table, IReadOnlyList<PropertyResponse> Properties)
{
    public static EntityResponse From(EntityMetadata entity) =>
        new(entity.Id, entity.Name, entity.Schema, entity.Table, entity.Properties.Select(PropertyResponse.From).ToArray());
}

/// <param name="CustomGenerator">True when the host app configured a generator for this property in AddDatabaseFeeder.</param>
internal sealed record PropertyResponse(string Name, string Column, string Type, bool Nullable, bool Generated, bool PrimaryKey, string[] EnumValues, bool CustomGenerator)
{
    public static PropertyResponse From(PropertyMetadata property) =>
        new(property.Name, property.Column, property.ClrType.Name, property.IsNullable, property.IsDatabaseGenerated, property.IsPrimaryKey, property.EnumValues, property.CustomGenerator is not null);
}
