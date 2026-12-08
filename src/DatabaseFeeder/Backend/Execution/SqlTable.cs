namespace DatabaseFeeder.Backend.Execution;

internal sealed record SqlTable(string Schema, string Name)
{
    public string QualifiedName => $"{Quote(Schema)}.{Quote(Name)}";

    private static string Quote(string identifier) => $"[{identifier.Replace("]", "]]")}]";
}
