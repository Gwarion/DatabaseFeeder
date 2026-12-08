using DatabaseFeeder.Backend.Execution;
using DatabaseFeeder.Backend.Generation.Requests;
using DatabaseFeeder.Backend.Graph;
using DatabaseFeeder.Backend.Model;
using DatabaseFeeder.Endpoints.Responses;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DatabaseFeeder.Endpoints;

internal static class FeederApiEndpoints
{
    private const string RunAlreadyActive = "A run is already active. Wait for it to finish or cancel it.";

    // The feeder uses its own JSON settings so the host app's settings cannot change what the UI sends and receives.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static void MapFeederApi(this RouteGroupBuilder feeder)
    {
        var api = feeder.MapGroup("/api").AddEndpointFilter(async (context, next) =>
        {
            try { return await next(context); }
            catch (Exception exception) { return Results.Problem(exception.Message); }
        });

        api.MapGet("/model", (FeederModel model) => Results.Json(FeederModelResponse.From(model), Json));

        api.MapGet("/databases", async (FeederModel model, CancellationToken token) =>
            Results.Json(await DatabaseLoader.FetchCatalogsAsync(model, token), Json));

        api.MapGet("/graph", (GraphStore graphs) => graphs.Load() is { } graph
            ? Results.Text(graph, "application/json")
            : Results.NoContent());

        api.MapPut("/graph", async (HttpRequest request, GraphStore graphs) =>
        {
            graphs.Save(await request.ReadFromJsonAsync<JsonElement>(Json));
            return Results.NoContent();
        });

        api.MapPost("/run", async (HttpRequest request, RunCoordinator coordinator) =>
            coordinator.Start(await request.ReadFromJsonAsync<RunRequest>(Json)) is { } progress
                ? Results.Json(progress, Json, statusCode: StatusCodes.Status202Accepted)
                : Results.Problem(RunAlreadyActive, statusCode: StatusCodes.Status409Conflict));

        api.MapGet("/run", (RunCoordinator coordinator) => coordinator.Current is { } progress
            ? Results.Json(progress, Json)
            : Results.NoContent());

        api.MapPost("/run/cancel", (RunCoordinator coordinator) =>
        {
            coordinator.Cancel();
            return Results.Ok();
        });
    }
}
