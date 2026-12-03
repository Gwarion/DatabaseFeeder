using Microsoft.AspNetCore.Http;

namespace DatabaseFeeder.WebApp.Endpoints;

internal sealed class FeederRequestFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var request = context.HttpContext.Request;
        if (HttpMethods.IsPost(request.Method))
        {
            if (!request.HasJsonContentType())
            {
                return Results.Json(new { error = "Write requests require application/json." }, statusCode: 415);
            }

            if (!HasSameOrigin(request))
            {
                return Results.Json(new { error = "Cross-origin write requests are not allowed." }, statusCode: 403);
            }
        }
        try
        {
            return await next(context);
        }
        catch (RunAlreadyActiveException exception)
        {
            return Results.Conflict(new { error = exception.Message });
        }
        catch (Exception exception) when (exception is ArgumentException or OverflowException)
        {
            return Results.BadRequest(new { error = exception.Message });
        }
        catch (Exception exception)
        {
            return Results.Json(new { error = exception.Message }, statusCode: 500);
        }
    }

    private static bool HasSameOrigin(HttpRequest request) =>
        !request.Headers.TryGetValue("Origin", out var origin) ||
        Uri.TryCreate(origin.ToString(), UriKind.Absolute, out var uri) &&
        string.Equals(uri.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase) && uri.Scheme == request.Scheme;
}
