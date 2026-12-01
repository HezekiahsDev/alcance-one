using Microsoft.AspNetCore.Http.HttpResults;

namespace AlcanceOne.Web.Endpoints;

public sealed record HealthResponse(string Status, DateTimeOffset UtcNow);

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/health", Ok<HealthResponse> () =>
                TypedResults.Ok(new HealthResponse("ok", DateTimeOffset.UtcNow)))
            .AllowAnonymous()
            .WithTags("Health")
            .WithName("Health");

        return endpoints;
    }
}
