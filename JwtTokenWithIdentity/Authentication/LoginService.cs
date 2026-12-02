using JwtTokenWithIdentity.Contracts;
using JwtTokenWithIdentity.Data;
using Microsoft.AspNetCore.Identity;

namespace JwtTokenWithIdentity.Authentication;

public enum LoginStatus
{
    Succeeded,
    Failed,
    RequiresTwoFactor,
}

public sealed record LoginResult(LoginStatus Status, ApplicationUser? User = null)
{
    public static readonly LoginResult Failed = new(LoginStatus.Failed);
    public static readonly LoginResult RequiresTwoFactor = new(LoginStatus.RequiresTwoFactor);

    public static LoginResult Succeeded(ApplicationUser user) => new(LoginStatus.Succeeded, user);
}

/// <summary>
/// Verifies credentials without issuing cookies. Unknown users, wrong passwords, locked out and
/// unconfirmed accounts all produce the same <see cref="LoginStatus.Failed"/> result so the
/// response does not reveal which accounts exist.
/// </summary>
public sealed class LoginService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IPasswordHasher<ApplicationUser> passwordHasher)
{
    private static readonly ApplicationUser TimingDummyUser = new();
    private static string? s_timingDummyHash;

    public async Task<LoginResult> AuthenticateAsync(LoginRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null)
        {
            BurnPasswordHashingTime(request.Password);
            return LoginResult.Failed;
        }

        var passwordResult = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (!passwordResult.Succeeded)
        {
            return LoginResult.Failed;
        }

        return user.TwoFactorEnabled
            ? await VerifySecondFactorAsync(user, request)
            : LoginResult.Succeeded(user);
    }

    private async Task<LoginResult> VerifySecondFactorAsync(ApplicationUser user, LoginRequest request)
    {
        bool verified;

        if (!string.IsNullOrWhiteSpace(request.TwoFactorCode))
        {
            verified = await userManager.VerifyAuthenticatorCodeAsync(user, request.TwoFactorCode);
        }
        else if (!string.IsNullOrWhiteSpace(request.TwoFactorRecoveryCode))
        {
            verified = (await userManager.RedeemTwoFactorRecoveryCodeAsync(user, request.TwoFactorRecoveryCode)).Succeeded;
        }
        else
        {
            return LoginResult.RequiresTwoFactor;
        }

        if (!verified)
        {
            // A wrong second factor counts towards lockout just like a wrong password.
            await userManager.AccessFailedAsync(user);
            return LoginResult.Failed;
        }

        await userManager.ResetAccessFailedCountAsync(user);
        return LoginResult.Succeeded(user);
    }

    /// <summary>
    /// Hashes the password even when the user does not exist, so response times do not reveal
    /// whether an email address is registered.
    /// </summary>
    private void BurnPasswordHashingTime(string password)
    {
        var dummyHash = s_timingDummyHash ??= passwordHasher.HashPassword(TimingDummyUser, Guid.NewGuid().ToString());
        passwordHasher.VerifyHashedPassword(TimingDummyUser, dummyHash, password);
    }
}
