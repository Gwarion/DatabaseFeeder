using DatabaseFeeder.Backend.Model;

namespace DatabaseFeeder.Backend.Execution;

internal static class SqlNames
{
    public static string QualifiedName(this EntityMetadata entity)
        => $"{Quote(entity.Schema)}.{Quote(entity.Table)}";

    public static string Quote(string identifier)
        => $"[{identifier.Replace("]", "]]")}]";
}
