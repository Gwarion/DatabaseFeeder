namespace DatabaseFeeder;

internal sealed record RelationshipRequest(string Entity, string ForeignKey, string ParentEntity, bool ControlsQuantity, int MinChildren = 3, int MaxChildren = 3, string ReferenceMode = "ancestor");
