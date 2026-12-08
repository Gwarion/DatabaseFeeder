namespace DatabaseFeeder.Backend.Model;

internal sealed record EntityMetadata(
    string Id,
    string Name,
    string Schema,
    string Table,
    IReadOnlyList<PropertyMetadata> Properties)
{
    /// <summary>The entity's CLR type, or null for a shared-type entity (a Dictionary-backed join table).</summary>
    public Type ClrType { get; init; }

    /// <summary>Other entities this one references through an EF foreign key, so their rows must outlive this entity's rows.</summary>
    public IReadOnlyList<ParentReference> Parents { get; init; } = [];

    /// <summary>True when a foreign key points back at this same entity (Users.ManagerId → Users).</summary>
    public bool IsSelfReferencing { get; init; }

    public IEnumerable<PropertyMetadata> WritableProperties => Properties.Where(property => !property.IsGenerated);
}

/// <param name="IsRequired">False for a nullable foreign key, which only blocks a delete when it actually points at a row.</param>
internal sealed record ParentReference(string EntityId, bool IsRequired);
