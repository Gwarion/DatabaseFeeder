using DatabaseFeeder.Backend.Enums;

namespace DatabaseFeeder.Backend.Generation.Requests;

internal sealed record RelationshipRequest(
    string Entity,
    string ForeignKey,
    string ParentEntity,
    RelationshipKind Kind,
    int MinChildren = RelationshipRequest.DefaultChildren,
    int MaxChildren = RelationshipRequest.DefaultChildren)
{
    public const int DefaultChildren = 3;
}
