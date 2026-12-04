using DatabaseFeeder.WebApp.Backend.Execution;
using DatabaseFeeder.WebApp.Backend.Generation;
using DatabaseFeeder.WebApp.Backend.Graph;
using DatabaseFeeder.WebApp.Backend.Model;
using DatabaseFeeder.WebApp.Endpoints.Responses;
using System.Text.Json;

namespace DatabaseFeeder.WebApp.Endpoints;

internal static class FeederEndpoints
{
    private const string RunAlreadyActive = "A run is already active. Wait for it to finish or cancel it.";

    public static IEndpointRouteBuilder MapDatabaseFeeder(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api/feeder");

        api.MapGet("/model", (FeederModel model) => FeederModelResponse.From(model));

        api.MapGet("/databases", (FeederModel model, CancellationToken token) => DatabaseCatalog.ListWritableDatabasesAsync(model, token));

        api.MapGet("/graph", (GraphStore graphs) => graphs.Load() is { } graph
            ? Results.Text(graph, "application/json")
            : Results.NoContent());

        api.MapPut("/graph", (JsonElement graph, GraphStore graphs) =>
        {
            graphs.Save(graph);
            return Results.NoContent();
        });

        api.MapPost("/runs", (RunRequest request, RunCoordinator runs) => runs.Start(request) is { } run
            ? Results.Accepted(value: run)
            : Results.Problem(RunAlreadyActive, statusCode: StatusCodes.Status409Conflict));

        api.MapGet("/runs/{id:guid}", (Guid id, RunCoordinator runs) => runs.Find(id) is { } run
            ? Results.Ok(run)
            : Results.NotFound());

        api.MapPost("/runs/{id:guid}/cancel", (Guid id, RunCoordinator runs) => runs.Cancel(id)
            ? Results.Ok()
            : Results.NotFound());

        return endpoints;
    }
}
