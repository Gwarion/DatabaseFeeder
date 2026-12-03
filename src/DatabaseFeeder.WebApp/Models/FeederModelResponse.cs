namespace DatabaseFeeder.WebApp.Models;

internal sealed record FeederModelResponse(IReadOnlyList<EntityResponse> Entities, IReadOnlyList<RelationshipMetadata> Relationships)
{
    public static FeederModelResponse FromModel(FeederModel model) =>
        new(model.Entities.Select(EntityResponse.FromMetadata).ToArray(), model.Relationships);
}
