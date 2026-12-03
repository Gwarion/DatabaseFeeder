using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace DatabaseFeeder;

public static class DatabaseFeederExtensions
{
    public static IServiceCollection AddDatabaseFeeder<TContext>(this IServiceCollection services) where TContext : DbContext
    {
        services.AddSingleton<IFeederMetadata, FeederMetadata<TContext>>();
        services.AddSingleton<DatabaseCatalog>();
        services.AddSingleton<SqlBulkWriter>();
        services.AddSingleton<RunCoordinator>();
        services.AddHostedService<ConfigurationCheck>();
        return services;
    }

    public static IEndpointRouteBuilder MapDatabaseFeeder(this IEndpointRouteBuilder endpoints)
    {
        if (endpoints.ServiceProvider.GetService<IFeederMetadata>() == null)
            throw new InvalidOperationException("DatabaseFeeder is not configured. Register your EF context and call services.AddDatabaseFeeder<TContext>().");
        var api = endpoints.MapGroup("/api/feeder");
        api.AddEndpointFilter(async (context, next) =>
        {
            var request = context.HttpContext.Request;
            if (HttpMethods.IsPost(request.Method))
            {
                if (!request.HasJsonContentType()) return Results.Json(new { error = "Write requests require application/json." }, statusCode: 415);
                if (request.Headers.TryGetValue("Origin", out var origin) &&
                    (!Uri.TryCreate(origin.ToString(), UriKind.Absolute, out var uri) || !string.Equals(uri.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase) || uri.Scheme != request.Scheme))
                    return Results.Json(new { error = "Cross-origin write requests are not allowed." }, statusCode: 403);
            }
            try { return await next(context); }
            catch (Exception ex) when (ex is ArgumentException or OverflowException) { return Results.BadRequest(new { error = ex.Message }); }
            catch (Exception ex) { return Results.Json(new { error = ex.Message }, statusCode: 500); }
        });
        api.MapGet("/model", (IFeederMetadata metadata) => metadata.GetModel());
        api.MapGet("/databases", async (DatabaseCatalog catalog, CancellationToken token) => await catalog.GetDatabasesAsync(token));
        api.MapPost("/runs", (RunRequest request, RunCoordinator coordinator) => Results.Accepted(value: coordinator.Start(request)));
        api.MapGet("/runs/{id:guid}", (Guid id, RunCoordinator coordinator) => coordinator.Find(id) is { } run ? Results.Ok(run) : Results.NotFound(new { error = "Run not found." }));
        api.MapPost("/runs/{id:guid}/cancel", (Guid id, RunCoordinator coordinator) => coordinator.Cancel(id) ? Results.Ok() : Results.NotFound(new { error = "Run not found." }));
        foreach (var (path, file, contentType) in new[] { ("/", "index.html", "text/html"), ("/styles.css", "styles.css", "text/css"), ("/app.js", "app.js", "text/javascript") })
        {
            endpoints.MapGet(path, () =>
            {
                var stream = typeof(DatabaseFeederExtensions).Assembly.GetManifestResourceStream($"DatabaseFeeder.wwwroot.{file}");
                return stream == null ? Results.NotFound() : Results.Stream(stream, contentType);
            });
        }
        return endpoints;
    }

    private sealed class ConfigurationCheck(IFeederMetadata metadata) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            try { metadata.GetConnectionString(); metadata.GetModel(); }
            catch (Exception ex) { throw new InvalidOperationException("DatabaseFeeder configuration failed. Register a SQL Server DbContext and provide its connection string in JSON configuration. " + ex.Message, ex); }
            return Task.CompletedTask;
        }
        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
