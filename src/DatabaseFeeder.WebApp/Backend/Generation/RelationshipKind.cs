namespace DatabaseFeeder.WebApp.Backend.Generation;

internal enum RelationshipKind
{
    /// <summary>Child rows are generated per parent row; drives the child's row count.</summary>
    Quantity,

    /// <summary>Points to the same ancestor as the child's quantity chain (Computer.UserId follows Account.UserId).</summary>
    Ancestor,

    /// <summary>Points to any row generated for an independent parent in the same run (OrderLine.ProductId).</summary>
    Random
}
