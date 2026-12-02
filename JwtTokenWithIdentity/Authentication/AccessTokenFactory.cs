using System.Security.Claims;
using JwtTokenWithIdentity.Data;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace JwtTokenWithIdentity.Authentication;

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);

/// <summary>
/// Creates short-lived, stateless access tokens. They are never stored: revocation happens
/// through refresh tokens, and the short lifetime bounds how long a stolen access token is useful.
/// </summary>
public sealed class AccessTokenFactory(IOptions<JwtOptions> options, SigningKeyProvider keys, TimeProvider timeProvider)
{
    private static readonly JsonWebTokenHandler TokenHandler = new();

    public AccessToken Create(ApplicationUser user, IEnumerable<string> roles)
    {
        var jwt = options.Value;
        var issuedAt = timeProvider.GetUtcNow();
        var expiresAt = issuedAt + jwt.AccessTokenLifetime;

        List<Claim> claims =
        [
            new(AppClaimTypes.Subject, user.Id),
            new(AppClaimTypes.Email, user.Email!),
            new(AppClaimTypes.Name, user.FullName),
            new(AppClaimTypes.TokenId, Guid.NewGuid().ToString("N")),
        ];
        claims.AddRange(roles.Select(role => new Claim(AppClaimTypes.Role, role)));

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = issuedAt.UtcDateTime,
            NotBefore = issuedAt.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = keys.SigningCredentials,
        };

        return new AccessToken(TokenHandler.CreateToken(descriptor), expiresAt);
    }
}
