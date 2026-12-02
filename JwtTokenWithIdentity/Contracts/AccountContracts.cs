using System.ComponentModel.DataAnnotations;
using JwtTokenWithIdentity.Data;

namespace JwtTokenWithIdentity.Contracts;

public sealed record RegisterRequest(
    [Required, StringLength(ApplicationUser.FullNameMaxLength)] string FullName,
    [Required, EmailAddress] string Email,
    [Required] string Password);

public sealed record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password,
    string? TwoFactorCode = null,
    string? TwoFactorRecoveryCode = null);

public sealed record RefreshRequest([Required] string RefreshToken);

public sealed record EmailRequest([Required, EmailAddress] string Email);

public sealed record ConfirmEmailRequest(
    [Required, EmailAddress] string Email,
    [Required] string Code);

public sealed record ResetPasswordRequest(
    [Required, EmailAddress] string Email,
    [Required] string Code,
    [Required] string NewPassword);

public sealed record ChangePasswordRequest(
    [Required] string CurrentPassword,
    [Required] string NewPassword);

public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt)
{
    public string TokenType => "Bearer";
}

public sealed record MessageResponse(string Message);

public sealed record ProfileResponse(
    string Id,
    string Email,
    string FullName,
    bool EmailConfirmed,
    bool TwoFactorEnabled,
    IReadOnlyList<string> Roles);
