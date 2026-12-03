namespace DatabaseFeeder;

public sealed record FeederModel(IReadOnlyList<EntityMetadata> Entities, IReadOnlyList<RelationshipMetadata> Relationships);
