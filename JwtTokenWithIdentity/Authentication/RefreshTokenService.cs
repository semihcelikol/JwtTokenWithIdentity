using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using JwtTokenWithIdentity.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JwtTokenWithIdentity.Authentication;

public sealed record IssuedRefreshToken(string Value, DateTimeOffset ExpiresAt);

public sealed record RotatedRefreshToken(string UserId, IssuedRefreshToken Token);

/// <summary>
/// Issues, rotates and revokes opaque refresh tokens.
/// Every refresh replaces the token (rotation). Presenting an already revoked token means it was
/// copied, so all sessions of that user are revoked (reuse detection).
/// </summary>
public sealed partial class RefreshTokenService(
    AppDbContext db,
    IOptions<JwtOptions> options,
    TimeProvider timeProvider,
    ILogger<RefreshTokenService> logger)
{
    private const int TokenSizeInBytes = 32;

    public async Task<IssuedRefreshToken> IssueAsync(string userId, CancellationToken cancellationToken)
    {
        var (entity, issued) = CreateToken(userId);
        db.RefreshTokens.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return issued;
    }

    /// <returns>The replacement token, or <c>null</c> when the presented token is unknown, expired or revoked.</returns>
    public async Task<RotatedRefreshToken?> RotateAsync(string token, CancellationToken cancellationToken)
    {
        var tokenHash = Hash(token);
        var stored = await db.RefreshTokens
            .AsNoTracking()
            .Where(candidate => candidate.TokenHash == tokenHash)
            .Select(candidate => new { candidate.Id, candidate.UserId, candidate.ExpiresAt, candidate.RevokedAt })
            .SingleOrDefaultAsync(cancellationToken);

        if (stored is null)
        {
            return null;
        }

        if (stored.RevokedAt is not null)
        {
            LogTokenReuse(stored.UserId);
            await RevokeAllAsync(stored.UserId, cancellationToken);
            return null;
        }

        var now = UtcNow();
        if (stored.ExpiresAt <= now)
        {
            return null;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Conditional update: when two requests race with the same token only one of them wins.
        var revoked = await db.RefreshTokens
            .Where(candidate => candidate.Id == stored.Id && candidate.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.RevokedAt, now), cancellationToken);

        if (revoked == 0)
        {
            return null;
        }

        var (replacement, issued) = CreateToken(stored.UserId);
        db.RefreshTokens.Add(replacement);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new RotatedRefreshToken(stored.UserId, issued);
    }

    /// <returns><c>true</c> when an active token of the given user was revoked.</returns>
    public async Task<bool> RevokeAsync(string userId, string token, CancellationToken cancellationToken)
    {
        var tokenHash = Hash(token);
        var now = UtcNow();

        var revoked = await db.RefreshTokens
            .Where(candidate => candidate.TokenHash == tokenHash && candidate.UserId == userId && candidate.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.RevokedAt, now), cancellationToken);

        return revoked > 0;
    }

    /// <summary>Signs the user out of every device.</summary>
    public Task<int> RevokeAllAsync(string userId, CancellationToken cancellationToken)
    {
        var now = UtcNow();

        return db.RefreshTokens
            .Where(candidate => candidate.UserId == userId && candidate.RevokedAt == null && candidate.ExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.RevokedAt, now), cancellationToken);
    }

    /// <summary>Expired tokens are useless, including for reuse detection, so they can be removed.</summary>
    public Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        var now = UtcNow();
        return db.RefreshTokens.Where(candidate => candidate.ExpiresAt <= now).ExecuteDeleteAsync(cancellationToken);
    }

    private (RefreshToken Entity, IssuedRefreshToken Issued) CreateToken(string userId)
    {
        var value = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenSizeInBytes));
        var createdAt = timeProvider.GetUtcNow();
        var expiresAt = createdAt + options.Value.RefreshTokenLifetime;

        var entity = new RefreshToken
        {
            Id = Guid.CreateVersion7(createdAt),
            UserId = userId,
            TokenHash = Hash(value),
            CreatedAt = createdAt.UtcDateTime,
            ExpiresAt = expiresAt.UtcDateTime,
        };

        return (entity, new IssuedRefreshToken(value, expiresAt));
    }

    // The token carries 256 bits of randomness, so a fast unsalted hash is sufficient here;
    // slow password hashes only matter for low-entropy secrets.
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private DateTime UtcNow() => timeProvider.GetUtcNow().UtcDateTime;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Revoked refresh token reused for user {UserId}; all sessions of the user were revoked.")]
    private partial void LogTokenReuse(string userId);
}
