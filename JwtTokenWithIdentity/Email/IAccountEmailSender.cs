using JwtTokenWithIdentity.Data;

namespace JwtTokenWithIdentity.Email;

/// <summary>
/// Delivers account codes to the user. The API returns no codes in responses; they must travel
/// through a channel only the account owner controls. Plug in an SMTP or email provider here.
/// </summary>
public interface IAccountEmailSender
{
    Task SendEmailConfirmationCodeAsync(ApplicationUser user, string code, CancellationToken cancellationToken);

    Task SendPasswordResetCodeAsync(ApplicationUser user, string code, CancellationToken cancellationToken);
}
