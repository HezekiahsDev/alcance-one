using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace AlcanceOne.Web.RateLimiting;

public sealed class AuthRateLimitOptions
{
    public const string SectionName = "RateLimiting:Auth";

    /// <summary>Requests allowed per client IP within one window.</summary>
    public int PermitLimit { get; set; } = 10;

    public int WindowSeconds { get; set; } = 60;
}

public static class AuthRateLimiting
{
    public const string PolicyName = "auth";

    /// <summary>
    /// Per-IP fixed-window limit for credential endpoints (login, refresh).
    /// Account lockout covers guessing against one account; this covers one
    /// client spraying many accounts.
    /// </summary>
    /// <remarks>
    /// Partitioned by <c>Connection.RemoteIpAddress</c>. Behind a reverse proxy,
    /// configure forwarded headers first, or every client shares the proxy's IP.
    /// </remarks>
    public static IServiceCollection AddAuthRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<AuthRateLimitOptions>(configuration.GetSection(AuthRateLimitOptions.SectionName));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(PolicyName, httpContext =>
            {
                var limits = httpContext.RequestServices
                    .GetRequiredService<IOptions<AuthRateLimitOptions>>()
                    .Value;

                return RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limits.PermitLimit,
                        Window = TimeSpan.FromSeconds(limits.WindowSeconds),
                        QueueLimit = 0
                    });
            });
        });

        return services;
    }
}
