using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using System.Text.Json;

namespace DatabaseFeeder.Backend.Graph;

/// <summary>Class to import / export the UI Graph to avoid redraw at every start</summary>
internal sealed class GraphStore(IConfiguration configuration, IHostEnvironment environment)
{
    private const string FileSetting = "DatabaseFeeder:GraphFile";
    private const string DefaultFile = "database-feeder.graph.json";

    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true };

    private readonly Lock _fileLock = new();
    private readonly string _path = Path.Combine(environment.ContentRootPath, configuration[FileSetting] ?? DefaultFile);

    /// <summary>The saved graph JSON, null if none saved yet</summary>
    public string Load()
    {
        lock (_fileLock)
            return File.Exists(_path) ? File.ReadAllText(_path) : null;
    }

    /// <summary>Overwrites the graph file with the UI graph</summary>
    public void Save(JsonElement graph)
    {
        lock (_fileLock)
            File.WriteAllText(_path, JsonSerializer.Serialize(graph, IndentedJson));
    }
}
