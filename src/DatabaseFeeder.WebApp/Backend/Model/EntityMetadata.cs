namespace DatabaseFeeder.WebApp.Backend.Model;

internal sealed record EntityMetadata(
    string Id,
    string Name,
    string Schema,
    string Table,
    IReadOnlyList<PropertyMetadata> Properties)
{
    public IEnumerable<PropertyMetadata> WritableProperties => Properties.Where(property => !property.IsGenerated);
}
