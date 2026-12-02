using System.Text.Encodings.Web;
using JwtTokenWithIdentity.Authentication;
using JwtTokenWithIdentity.Contracts;
using JwtTokenWithIdentity.Data;
using JwtTokenWithIdentity.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace JwtTokenWithIdentity.Controllers;

/// <summary>
/// Endpoints for the signed-in user: profile, password and authenticator app (TOTP) two-factor login.
/// Security relevant changes revoke all refresh tokens, so every device has to sign in again.
/// </summary>
[ApiController]
[Authorize]
[Route("api/manage")]
public sealed class ManageController(
    UserManager<ApplicationUser> userManager,
    RefreshTokenService refreshTokens,
    IOptions<JwtOptions> jwtOptions) : ControllerBase
{
    private const int RecoveryCodeCount = 10;

    [HttpGet("profile")]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK)]
    public Task<IActionResult> GetProfile() => ForCurrentUserAsync(async user =>
    {
        var roles = await userManager.GetRolesAsync(user);
        return Ok(new ProfileResponse(user.Id, user.Email!, user.FullName, user.EmailConfirmed, user.TwoFactorEnabled, [.. roles]));
    });

    [HttpPost("change-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken) =>
        ForCurrentUserAsync(async user =>
        {
            var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
            if (!result.Succeeded)
            {
                return this.IdentityValidationProblem(result);
            }

            await refreshTokens.RevokeAllAsync(user.Id, cancellationToken);
            return NoContent();
        });

    /// <summary>Returns the authenticator key to scan, creating one on first use.</summary>
    [HttpGet("2fa")]
    [ProducesResponseType<TwoFactorStatusResponse>(StatusCodes.Status200OK)]
    public Task<IActionResult> GetTwoFactorStatus() => ForCurrentUserAsync(async user =>
    {
        var sharedKey = await userManager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(sharedKey))
        {
            await userManager.ResetAuthenticatorKeyAsync(user);
            sharedKey = (await userManager.GetAuthenticatorKeyAsync(user))!;
        }

        return Ok(new TwoFactorStatusResponse(
            user.TwoFactorEnabled,
            sharedKey,
            BuildAuthenticatorUri(user.Email!, sharedKey),
            await userManager.CountRecoveryCodesAsync(user)));
    });

    [HttpPost("2fa/enable")]
    [ProducesResponseType<RecoveryCodesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IActionResult> EnableTwoFactor(TwoFactorCodeRequest request, CancellationToken cancellationToken) =>
        ForCurrentUserAsync(async user =>
        {
            if (!await userManager.VerifyAuthenticatorCodeAsync(user, request.Code))
            {
                return Problem(statusCode: StatusCodes.Status400BadRequest, title: "The authenticator code is invalid.");
            }

            await userManager.SetTwoFactorEnabledAsync(user, true);
            await refreshTokens.RevokeAllAsync(user.Id, cancellationToken);
            return Ok(await GenerateRecoveryCodesAsync(user));
        });

    [HttpPost("2fa/disable")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> DisableTwoFactor(CancellationToken cancellationToken) => ForCurrentUserAsync(async user =>
    {
        await userManager.SetTwoFactorEnabledAsync(user, false);
        await userManager.ResetAuthenticatorKeyAsync(user);
        await refreshTokens.RevokeAllAsync(user.Id, cancellationToken);
        return NoContent();
    });

    [HttpPost("2fa/recovery-codes")]
    [ProducesResponseType<RecoveryCodesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IActionResult> RegenerateRecoveryCodes() => ForCurrentUserAsync(async user =>
        user.TwoFactorEnabled
            ? Ok(await GenerateRecoveryCodesAsync(user))
            : Problem(statusCode: StatusCodes.Status400BadRequest, title: "Two-factor authentication is not enabled."));

    /// <summary>
    /// Loads the signed-in user. An access token can outlive its account (the user was deleted),
    /// so a missing user is answered with 401 instead of an error.
    /// </summary>
    private async Task<IActionResult> ForCurrentUserAsync(Func<ApplicationUser, Task<IActionResult>> action)
    {
        var user = await userManager.FindByIdAsync(User.GetUserId());
        return user is null ? Unauthorized() : await action(user);
    }

    private async Task<RecoveryCodesResponse> GenerateRecoveryCodesAsync(ApplicationUser user)
    {
        var codes = await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, RecoveryCodeCount);
        return new RecoveryCodesResponse([.. codes ?? []]);
    }

    /// <summary>otpauth URI understood by authenticator apps; render it as a QR code on the client.</summary>
    private string BuildAuthenticatorUri(string email, string sharedKey)
    {
        var issuer = UrlEncoder.Default.Encode(jwtOptions.Value.Issuer);
        return $"otpauth://totp/{issuer}:{UrlEncoder.Default.Encode(email)}?secret={sharedKey}&issuer={issuer}&digits=6";
    }
}
