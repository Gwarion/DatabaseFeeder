using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace DatabaseFeeder.Endpoints;

/// <summary>Serves the UI files embedded in this assembly from its wwwroot folder.</summary>
internal static class FeederUiEndpoints
{
    private const string IndexFile = "index.html";

    private static readonly ManifestEmbeddedFileProvider Files = new(typeof(FeederUiEndpoints).Assembly, "wwwroot");
    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    public static void MapFeederUi(this RouteGroupBuilder feeder) => feeder.MapGet("/{**file}", ServeFile);

    private static IResult ServeFile(string file, HttpRequest request)
    {
        // index.html loads its scripts with relative paths, which only resolve under the feeder when the address ends with a slash.
        if (string.IsNullOrEmpty(file) && !request.Path.Value.EndsWith('/'))
            return Results.Redirect($"{request.PathBase}{request.Path}/");

        var fileInfo = Files.GetFileInfo(string.IsNullOrEmpty(file) ? IndexFile : file);

        if (!fileInfo.Exists)
            return Results.NotFound();

        ContentTypes.TryGetContentType(fileInfo.Name, out var contentType);
        return Results.Stream(fileInfo.CreateReadStream(), contentType);
    }
}
