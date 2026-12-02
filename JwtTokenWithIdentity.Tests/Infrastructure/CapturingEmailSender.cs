using System.Collections.Concurrent;
using JwtTokenWithIdentity.Data;
using JwtTokenWithIdentity.Email;

namespace JwtTokenWithIdentity.Tests.Infrastructure;

public enum EmailPurpose
{
    Confirmation,
    PasswordReset,
}

public sealed record SentEmail(EmailPurpose Purpose, string Email, string Code);

/// <summary>Records every email so tests can play the user reading their inbox.</summary>
public sealed class CapturingEmailSender : IAccountEmailSender
{
    private readonly ConcurrentQueue<SentEmail> _sent = new();

    public int CountSent(EmailPurpose purpose, string email) =>
        _sent.Count(sent => sent.Purpose == purpose && sent.Email.Equals(email, StringComparison.OrdinalIgnoreCase));

    public string LatestCode(EmailPurpose purpose, string email) =>
        _sent.Last(sent => sent.Purpose == purpose && sent.Email.Equals(email, StringComparison.OrdinalIgnoreCase)).Code;

    public Task SendEmailConfirmationCodeAsync(ApplicationUser user, string code, CancellationToken cancellationToken) =>
        Record(EmailPurpose.Confirmation, user, code);

    public Task SendPasswordResetCodeAsync(ApplicationUser user, string code, CancellationToken cancellationToken) =>
        Record(EmailPurpose.PasswordReset, user, code);

    private Task Record(EmailPurpose purpose, ApplicationUser user, string code)
    {
        _sent.Enqueue(new SentEmail(purpose, user.Email!, code));
        return Task.CompletedTask;
    }
}
