using System.Security.Claims;

namespace JwtTokenWithIdentity.Authentication;

public static class ClaimsPrincipalExtensions
{
    /// <summary>Reads the user id from an authenticated principal created from our access token.</summary>
    public static string GetUserId(this ClaimsPrincipal principal) =>
        principal.FindFirstValue(AppClaimTypes.Subject)
        ?? throw new InvalidOperationException($"The authenticated principal has no '{AppClaimTypes.Subject}' claim.");
}
