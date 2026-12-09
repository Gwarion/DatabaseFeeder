using DatabaseFeeder.Backend.Enums;

namespace DatabaseFeeder.Backend.Generation.Requests;

internal sealed record RelationshipRequest(
    string Entity,
    string ForeignKey,
    string ParentEntity,
    RelationshipKind Kind,
    int MinChildren = 0,
    int MaxChildren = 0)
{
    /// <summary>
    /// A relationship applies when its child table is selected, and its parent table too, except for existing rows which are read from an unselected parent
    /// Same rule as isActive in wwwroot/core/plan.js : keep both in sync
    /// </summary>
    public bool AppliesTo(RunRequest request) => request.Selects(Entity)
        && (Kind == RelationshipKind.Existing ? !request.Selects(ParentEntity) : request.Selects(ParentEntity));
}
