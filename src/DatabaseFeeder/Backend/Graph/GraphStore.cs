using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using System.Text.Json;

namespace DatabaseFeeder.Backend.Graph;

/// <summary>Keeps the relationship graph drawn in the UI in one JSON file, so it is drawn once and reloaded on every start.</summary>
internal sealed class GraphStore(IConfiguration configuration, IHostEnvironment environment)
{
    private const string FileSetting = "DatabaseFeeder:GraphFile";
    private const string DefaultFile = "database-feeder.graph.json";

    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true };

    private readonly Lock fileLock = new();
    private readonly string path = Path.Combine(environment.ContentRootPath, configuration[FileSetting] ?? DefaultFile);

    public string Load()
    {
        lock (fileLock)
            return File.Exists(path) ? File.ReadAllText(path) : null;
    }

    public void Save(JsonElement graph)
    {
        lock (fileLock)
            File.WriteAllText(path, JsonSerializer.Serialize(graph, IndentedJson));
    }
}
