using System.ComponentModel.DataAnnotations;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace JwtTokenWithIdentity.Infrastructure;

public static class RateLimitPolicies
{
    public const string Authentication = nameof(Authentication);
}

public sealed class AuthenticationRateLimitOptions
{
    public const string SectionName = "RateLimiting:Authentication";

    [Range(1, int.MaxValue)]
    public int PermitLimit { get; init; } = 10;

    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan Window { get; init; } = TimeSpan.FromMinutes(1);
}

public static class RateLimitingServiceCollectionExtensions
{
    /// <summary>
    /// Limits credential endpoints per client IP to slow down password guessing and email flooding.
    /// Behind a reverse proxy, configure forwarded headers so the real client IP is used.
    /// </summary>
    public static IServiceCollection AddAuthenticationRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AuthenticationRateLimitOptions>()
                .Bind(configuration.GetSection(AuthenticationRateLimitOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

        return services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(RateLimitPolicies.Authentication, httpContext =>
            {
                var options = httpContext.RequestServices.GetRequiredService<IOptions<AuthenticationRateLimitOptions>>().Value;
                var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                return RateLimitPartition.GetFixedWindowLimiter(clientIp, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = options.PermitLimit,
                    Window = options.Window,
                    QueueLimit = 0,
                });
            });
        });
    }
}
