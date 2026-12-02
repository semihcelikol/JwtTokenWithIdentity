using System.ComponentModel.DataAnnotations;
using System.Text;

namespace JwtTokenWithIdentity.Authentication;

public sealed class JwtOptions : IValidatableObject
{
    public const string SectionName = "Jwt";

    /// <summary>HMAC-SHA256 needs a key of at least 256 bits.</summary>
    public const int MinimumSigningKeyBytes = 32;

    [Required]
    public string Issuer { get; init; } = string.Empty;

    [Required]
    public string Audience { get; init; } = string.Empty;

    /// <summary>Shared secret for HS256. Set either this or <see cref="RsaPrivateKeyPath"/>.</summary>
    public string? SigningKey { get; init; }

    /// <summary>Path to a PEM encoded RSA private key for RS256. Enables the JWKS endpoint.</summary>
    public string? RsaPrivateKeyPath { get; init; }

    [Range(typeof(TimeSpan), "00:00:30", "01:00:00")]
    public TimeSpan AccessTokenLifetime { get; init; } = TimeSpan.FromMinutes(5);

    [Range(typeof(TimeSpan), "00:05:00", "90.00:00:00")]
    public TimeSpan RefreshTokenLifetime { get; init; } = TimeSpan.FromDays(7);

    public bool UsesAsymmetricKey => !string.IsNullOrWhiteSpace(RsaPrivateKeyPath);

    private bool UsesSymmetricKey => !string.IsNullOrWhiteSpace(SigningKey);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (UsesAsymmetricKey == UsesSymmetricKey)
        {
            yield return new ValidationResult(
                $"Configure exactly one of {SectionName}:{nameof(SigningKey)} or {SectionName}:{nameof(RsaPrivateKeyPath)}.",
                [nameof(SigningKey), nameof(RsaPrivateKeyPath)]);
            yield break;
        }

        if (UsesSymmetricKey && Encoding.UTF8.GetByteCount(SigningKey!) < MinimumSigningKeyBytes)
        {
            yield return new ValidationResult(
                $"{SectionName}:{nameof(SigningKey)} must be at least {MinimumSigningKeyBytes} bytes long.",
                [nameof(SigningKey)]);
        }

        if (UsesAsymmetricKey && !File.Exists(RsaPrivateKeyPath))
        {
            yield return new ValidationResult(
                $"{SectionName}:{nameof(RsaPrivateKeyPath)} points to a file that does not exist.",
                [nameof(RsaPrivateKeyPath)]);
        }
    }
}
