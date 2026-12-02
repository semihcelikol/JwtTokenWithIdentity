using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace JwtTokenWithIdentity.Authentication;

/// <summary>
/// Configures token validation from the same <see cref="JwtOptions"/> and <see cref="SigningKeyProvider"/>
/// that issue the tokens, so issuer, audience and key cannot drift apart.
/// </summary>
public sealed class ConfigureJwtBearerOptions(IOptions<JwtOptions> jwtOptions, SigningKeyProvider keys)
    : IConfigureNamedOptions<JwtBearerOptions>
{
    private static readonly TimeSpan AllowedClockSkew = TimeSpan.FromSeconds(30);

    public void Configure(string? name, JwtBearerOptions options)
    {
        if (name != JwtBearerDefaults.AuthenticationScheme)
        {
            return;
        }

        var jwt = jwtOptions.Value;

        // Keep short claim names ("sub", "role") instead of the legacy WS-Federation URIs.
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = keys.ValidationKey,
            ValidateIssuerSigningKey = true,
            // Pinning the algorithm blocks algorithm confusion attacks (e.g. "none" or HS/RS swaps).
            ValidAlgorithms = [keys.Algorithm],
            NameClaimType = AppClaimTypes.Name,
            RoleClaimType = AppClaimTypes.Role,
            ClockSkew = AllowedClockSkew,
        };
    }

    public void Configure(JwtBearerOptions options) => Configure(Options.DefaultName, options);
}
