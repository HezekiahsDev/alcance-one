namespace AlcanceOne.Web.Endpoints;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/health", () => Results.Ok(new
            {
                status = "ok",
                utcNow = DateTimeOffset.UtcNow
            }))
            .AllowAnonymous()
            .WithTags("Health")
            .WithName("Health");

        return endpoints;
    }
}
