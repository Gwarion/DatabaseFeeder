namespace DatabaseFeeder.Backend.Execution;

internal static class SqlNames
{
    public static string ToQualifiedName(this (string Schema, string Name) table)
        => $"{Quote(table.Schema)}.{Quote(table.Name)}";

    private static string Quote(string identifier)
        => $"[{identifier.Replace("]", "]]")}]";
}
