namespace DatabaseFeeder.Tests;

internal sealed record StubFeederMetadata(FeederModel Model, string ConnectionString) : IFeederMetadata
{
    public FeederModel GetModel() => Model;
    public string GetConnectionString() => ConnectionString;
}
