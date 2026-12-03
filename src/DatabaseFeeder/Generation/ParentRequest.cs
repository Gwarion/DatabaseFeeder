namespace DatabaseFeeder;

public sealed record ParentRequest(string Entity, string ForeignKey, int ChildrenPerParent = 3);
