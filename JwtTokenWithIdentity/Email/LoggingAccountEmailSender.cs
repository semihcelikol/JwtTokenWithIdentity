using JwtTokenWithIdentity.Data;

namespace JwtTokenWithIdentity.Email;

/// <summary>
/// Development only: writes codes to the log instead of sending emails.
/// Never register it in production, because logs would then contain account takeover codes.
/// </summary>
public sealed partial class LoggingAccountEmailSender(ILogger<LoggingAccountEmailSender> logger) : IAccountEmailSender
{
    public Task SendEmailConfirmationCodeAsync(ApplicationUser user, string code, CancellationToken cancellationToken)
    {
        LogCode("Email confirmation", user.Email!, code);
        return Task.CompletedTask;
    }

    public Task SendPasswordResetCodeAsync(ApplicationUser user, string code, CancellationToken cancellationToken)
    {
        LogCode("Password reset", user.Email!, code);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "[DEV EMAIL] {Purpose} code for {Email}: {Code}")]
    private partial void LogCode(string purpose, string email, string code);
}
