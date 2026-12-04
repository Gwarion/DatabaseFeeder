namespace DatabaseFeeder;

internal sealed record EntityMetadata(string Id, string Name, string Schema, string Table, IReadOnlyList<PropertyMetadata> Properties)
{
    public bool HasUnsupportedMapping { get; init; }
}
