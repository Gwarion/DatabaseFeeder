namespace DatabaseFeeder.Backend.Enums;

/// <summary>How a child's foreign key gets its parent value.</summary>
internal enum RelationshipKind
{
    /// <summary>Each parent row gets get Min-Max range child rows</summary>
    Quantity,

    /// <summary>Points to the same ancestor as the child's quantity chain (Computer.UserId follows Account.UserId)</summary>
    Ancestor,

    /// <summary>Points to any row generated for an independent parent in the same run</summary>
    Random,

    /// <summary>Points to any row already in the parent table. Only applies when the parent table is not selected for the run</summary>
    Existing
}
