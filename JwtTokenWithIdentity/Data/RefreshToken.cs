namespace JwtTokenWithIdentity.Data;

/// <summary>
/// A refresh token record. Only the SHA-256 hash of the token is stored, so a database leak
/// does not hand out usable tokens. Dates are UTC.
/// </summary>
public sealed class RefreshToken
{
    /// <summary>Length of a hex encoded SHA-256 hash.</summary>
    public const int TokenHashLength = 64;

    public Guid Id { get; init; }

    public required string UserId { get; init; }

    public required string TokenHash { get; init; }

    public DateTime CreatedAt { get; init; }

    public DateTime ExpiresAt { get; init; }

    public DateTime? RevokedAt { get; init; }
}
