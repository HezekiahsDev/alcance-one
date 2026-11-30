using AlcanceOne.Application.MultiTenancy;

namespace AlcanceOne.Web.Middleware;

public sealed class TenantResolutionMiddleware
{
    private readonly RequestDelegate _next;

    public TenantResolutionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(
        HttpContext context,
        ITenantResolver resolver,
        ITenantContext tenantContext)
    {
        tenantContext.Clear();

        var request = new TenantResolutionRequest(
            context.User,
            context.Request.Host.Host,
            context.Request.Path.Value,
            context.Request.Path.StartsWithSegments("/api"));

        var resolution = await resolver.ResolveAsync(request, context.RequestAborted);

        tenantContext.Apply(resolution);

        await _next(context);
    }
}
