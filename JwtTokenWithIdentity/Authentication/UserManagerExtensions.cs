using JwtTokenWithIdentity.Data;
using Microsoft.AspNetCore.Identity;

namespace JwtTokenWithIdentity.Authentication;

public static class UserManagerExtensions
{
    /// <summary>Verifies an authenticator app (TOTP) code; spaces and dashes typed by users are ignored.</summary>
    public static Task<bool> VerifyAuthenticatorCodeAsync(this UserManager<ApplicationUser> userManager, ApplicationUser user, string code)
    {
        var normalizedCode = code.Replace(" ", string.Empty, StringComparison.Ordinal)
                                 .Replace("-", string.Empty, StringComparison.Ordinal);

        return userManager.VerifyTwoFactorTokenAsync(user, userManager.Options.Tokens.AuthenticatorTokenProvider, normalizedCode);
    }
}
