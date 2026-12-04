namespace DatabaseFeeder;

internal sealed record FeederModel(IReadOnlyList<EntityMetadata> Entities, IReadOnlyList<RelationshipMetadata> Relationships);
