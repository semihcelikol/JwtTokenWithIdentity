using JwtTokenWithIdentity.Contracts;
using JwtTokenWithIdentity.Data;
using Microsoft.AspNetCore.Identity;

namespace JwtTokenWithIdentity.Authentication;

/// <summary>
/// The single place that turns a user into an access + refresh token pair.
/// Roles are read from the database on every issue and refresh, so role changes
/// reach the client no later than the next refresh.
/// </summary>
public sealed class AuthTokenIssuer(
    UserManager<ApplicationUser> userManager,
    AccessTokenFactory accessTokenFactory,
    RefreshTokenService refreshTokens)
{
    public async Task<AuthResponse> IssueAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        var refreshToken = await refreshTokens.IssueAsync(user.Id, cancellationToken);
        return await CreateResponseAsync(user, refreshToken);
    }

    /// <returns>A new token pair, or <c>null</c> when the refresh token or its user is no longer valid.</returns>
    public async Task<AuthResponse?> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var rotated = await refreshTokens.RotateAsync(refreshToken, cancellationToken);
        if (rotated is null)
        {
            return null;
        }

        var user = await userManager.FindByIdAsync(rotated.UserId);
        if (user is null || await userManager.IsLockedOutAsync(user))
        {
            await refreshTokens.RevokeAllAsync(rotated.UserId, cancellationToken);
            return null;
        }

        return await CreateResponseAsync(user, rotated.Token);
    }

    private async Task<AuthResponse> CreateResponseAsync(ApplicationUser user, IssuedRefreshToken refreshToken)
    {
        var roles = await userManager.GetRolesAsync(user);
        var accessToken = accessTokenFactory.Create(user, roles);

        return new AuthResponse(accessToken.Value, accessToken.ExpiresAt, refreshToken.Value, refreshToken.ExpiresAt);
    }
}
