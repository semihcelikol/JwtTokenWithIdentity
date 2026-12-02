using Microsoft.IdentityModel.JsonWebTokens;

namespace JwtTokenWithIdentity.Authentication;

/// <summary>
/// Short JWT claim names used both when issuing and when validating tokens.
/// Inbound claim mapping is disabled, so these names survive unchanged into <c>HttpContext.User</c>.
/// </summary>
public static class AppClaimTypes
{
    public const string Subject = JwtRegisteredClaimNames.Sub;
    public const string Email = JwtRegisteredClaimNames.Email;
    public const string Name = JwtRegisteredClaimNames.Name;
    public const string TokenId = JwtRegisteredClaimNames.Jti;
    public const string Role = "role";
}
