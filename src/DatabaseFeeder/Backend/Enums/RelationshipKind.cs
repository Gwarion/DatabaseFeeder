namespace DatabaseFeeder.Backend.Enums;

/// <summary>How a child's foreign key gets its parent value.</summary>
internal enum RelationshipKind
{
    /// <summary>Each parent row gets between MinChildren and MaxChildren child rows; this decides the child's row count (Customer → Order).</summary>
    Quantity,

    /// <summary>Points to the same ancestor as the child's quantity chain (Computer.UserId follows Account.UserId).</summary>
    Ancestor,

    /// <summary>Points to any row generated for an independent parent in the same run (OrderLine.ProductId).</summary>
    Random
}
