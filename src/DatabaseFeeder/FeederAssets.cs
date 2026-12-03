using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace DatabaseFeeder;

internal static class FeederAssets
{
    private static readonly string[] Scripts =
    [
        "app.js", "api.js", "plan.js", "components/controls.js", "components/table-list.js",
        "components/table-editor.js", "components/run-progress.js"
    ];

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        MapAsset(endpoints, "/", "index.html", "text/html");
        MapAsset(endpoints, "/styles.css", "styles.css", "text/css");
        foreach (var script in Scripts)
        {
            MapAsset(endpoints, "/" + script, script, "text/javascript");
        }
    }

    private static void MapAsset(IEndpointRouteBuilder endpoints, string route, string file, string contentType)
    {
        var assembly = typeof(FeederAssets).Assembly;
        var resource = "DatabaseFeeder.wwwroot." + file.Replace('/', '.');
        endpoints.MapGet(route, () =>
        {
            var stream = assembly.GetManifestResourceStream(resource);
            return stream == null ? Results.NotFound() : Results.Stream(stream, contentType);
        });
    }
}
