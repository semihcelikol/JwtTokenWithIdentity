using System.Net;
using JwtTokenWithIdentity.Tests.Infrastructure;

namespace JwtTokenWithIdentity.Tests;

public sealed class StrictRateLimitApiFactory : ApiFactory
{
    public const int PermitLimit = 3;

    protected override void ConfigureSettings(IDictionary<string, string?> settings) =>
        settings["RateLimiting:Authentication:PermitLimit"] = PermitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

public sealed class RateLimitTests(StrictRateLimitApiFactory factory) : ApiTestBase<StrictRateLimitApiFactory>(factory)
{
    [Fact]
    public async Task Too_many_login_attempts_are_throttled()
    {
        var user = NewUser();

        for (var attempt = 0; attempt < StrictRateLimitApiFactory.PermitLimit; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(user)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginAsync(user)).StatusCode);
    }
}
