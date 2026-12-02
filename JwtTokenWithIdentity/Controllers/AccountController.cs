using JwtTokenWithIdentity.Authentication;
using JwtTokenWithIdentity.Contracts;
using JwtTokenWithIdentity.Data;
using JwtTokenWithIdentity.Email;
using JwtTokenWithIdentity.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace JwtTokenWithIdentity.Controllers;

/// <summary>
/// Anonymous account endpoints. Responses never reveal whether an email address is registered.
/// </summary>
[ApiController]
[Route("api/account")]
[EnableRateLimiting(RateLimitPolicies.Authentication)]
public sealed class AccountController(
    UserManager<ApplicationUser> userManager,
    LoginService loginService,
    AuthTokenIssuer tokenIssuer,
    RefreshTokenService refreshTokens,
    IAccountEmailSender emailSender,
    AppDbContext db) : ControllerBase
{
    private static readonly MessageResponse ConfirmationSent =
        new("If the address can be used, a confirmation code has been sent to it.");

    private static readonly MessageResponse ResetCodeSent =
        new("If the address belongs to a confirmed account, a password reset code has been sent to it.");

    [HttpPost("register")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim();
        var user = new ApplicationUser { UserName = email, Email = email, FullName = request.FullName.Trim() };

        // Validate the password before looking the email up; otherwise "weak password" vs "accepted"
        // would tell an attacker whether the address is already registered.
        var passwordCheck = await ValidatePasswordAsync(user, request.Password);
        if (!passwordCheck.Succeeded)
        {
            return this.IdentityValidationProblem(passwordCheck);
        }

        if (await userManager.FindByEmailAsync(email) is not null)
        {
            return Accepted(ConfirmationSent);
        }

        var created = await CreateUserAsync(user, request.Password, cancellationToken);
        if (!created.Succeeded)
        {
            return this.IdentityValidationProblem(created);
        }

        await SendConfirmationCodeAsync(user, cancellationToken);
        return Accepted(ConfirmationSent);
    }

    [HttpPost("confirm-email")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ConfirmEmail(ConfirmEmailRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        var result = user is null ? null : await userManager.ConfirmEmailAsync(user, request.Code);

        return result is { Succeeded: true }
            ? NoContent()
            : Problem(statusCode: StatusCodes.Status400BadRequest, title: "The confirmation code is invalid or expired.");
    }

    [HttpPost("resend-confirmation")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ResendConfirmation(EmailRequest request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is { EmailConfirmed: false })
        {
            await SendConfirmationCodeAsync(user, cancellationToken);
        }

        return Accepted(ConfirmationSent);
    }

    [HttpPost("login")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await loginService.AuthenticateAsync(request);

        return result.Status switch
        {
            LoginStatus.Succeeded => Ok(await tokenIssuer.IssueAsync(result.User!, cancellationToken)),
            LoginStatus.RequiresTwoFactor => Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Two-factor code required.",
                detail: $"Send '{nameof(LoginRequest.TwoFactorCode)}' or '{nameof(LoginRequest.TwoFactorRecoveryCode)}' with the credentials."),
            _ => Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Login failed.",
                detail: "The credentials are wrong, the account is locked or the email address is not confirmed yet."),
        };
    }

    [HttpPost("refresh")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Refresh(RefreshRequest request, CancellationToken cancellationToken)
    {
        var response = await tokenIssuer.RefreshAsync(request.RefreshToken, cancellationToken);

        return response is null
            ? Problem(statusCode: StatusCodes.Status401Unauthorized, title: "The refresh token is invalid, expired or revoked.")
            : Ok(response);
    }

    /// <summary>Revokes the given refresh token. The short-lived access token simply expires.</summary>
    [Authorize]
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(RefreshRequest request, CancellationToken cancellationToken)
    {
        await refreshTokens.RevokeAsync(User.GetUserId(), request.RefreshToken, cancellationToken);
        return NoContent();
    }

    /// <summary>Revokes every refresh token of the current user (sign out of all devices).</summary>
    [Authorize]
    [HttpPost("logout-all")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> LogoutAll(CancellationToken cancellationToken)
    {
        await refreshTokens.RevokeAllAsync(User.GetUserId(), cancellationToken);
        return NoContent();
    }

    [HttpPost("forgot-password")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ForgotPassword(EmailRequest request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is { EmailConfirmed: true })
        {
            var code = await userManager.GeneratePasswordResetTokenAsync(user);
            await emailSender.SendPasswordResetCodeAsync(user, code, cancellationToken);
        }

        return Accepted(ResetCodeSent);
    }

    [HttpPost("reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(request.Email);

        // Unknown addresses get the same "invalid token" error that a wrong code produces.
        var result = user is null
            ? IdentityResult.Failed(userManager.ErrorDescriber.InvalidToken())
            : await userManager.ResetPasswordAsync(user, request.Code, request.NewPassword);
        if (!result.Succeeded)
        {
            return this.IdentityValidationProblem(result);
        }

        // Whoever knew the old password may hold refresh tokens; end those sessions.
        await refreshTokens.RevokeAllAsync(user!.Id, cancellationToken);
        return NoContent();
    }

    private async Task<IdentityResult> ValidatePasswordAsync(ApplicationUser user, string password)
    {
        foreach (var validator in userManager.PasswordValidators)
        {
            var result = await validator.ValidateAsync(userManager, user, password);
            if (!result.Succeeded)
            {
                return result;
            }
        }

        return IdentityResult.Success;
    }

    /// <summary>Creates the user and assigns the default role atomically.</summary>
    private async Task<IdentityResult> CreateUserAsync(ApplicationUser user, string password, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var result = await userManager.CreateAsync(user, password);
        if (result.Succeeded)
        {
            result = await userManager.AddToRoleAsync(user, Roles.User);
        }

        if (result.Succeeded)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return result;
    }

    private async Task SendConfirmationCodeAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        var code = await userManager.GenerateEmailConfirmationTokenAsync(user);
        await emailSender.SendEmailConfirmationCodeAsync(user, code, cancellationToken);
    }
}
