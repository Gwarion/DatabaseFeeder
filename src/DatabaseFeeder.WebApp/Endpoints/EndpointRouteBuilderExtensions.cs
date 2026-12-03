using DatabaseFeeder.WebApp.Models;

namespace DatabaseFeeder.WebApp.Endpoints;

internal static class EndpointRouteBuilderExtensions
{
    public static IEndpointRouteBuilder MapDatabaseFeeder(this IEndpointRouteBuilder endpoints)
    {
        if (endpoints.ServiceProvider.GetService<IFeederMetadata>() == null)
        {
            throw new InvalidOperationException("DatabaseFeeder is not configured. Register your EF context and call services.AddDatabaseFeeder<TContext>().");
        }

        var api = endpoints.MapGroup("/api/feeder");
        api.AddEndpointFilter<FeederRequestFilter>();
        api.MapGet("/model", (IFeederMetadata metadata) => FeederModelResponse.FromModel(metadata.GetModel()));
        api.MapGet("/databases", async (DatabaseCatalog catalog, CancellationToken token) => await catalog.GetDatabasesAsync(token));
        api.MapPost("/runs", (RunRequest request, IRunCoordinator coordinator) => Results.Accepted(value: coordinator.Start(request)));
        api.MapGet("/runs/{id:guid}", (Guid id, IRunCoordinator coordinator) => coordinator.Find(id) is { } run ? Results.Ok(run) : Results.NotFound(new { error = "Run not found." }));
        api.MapPost("/runs/{id:guid}/cancel", (Guid id, IRunCoordinator coordinator) => coordinator.Cancel(id) ? Results.Ok() : Results.NotFound(new { error = "Run not found." }));
        return endpoints;
    }
}
