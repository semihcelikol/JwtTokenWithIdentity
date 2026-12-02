using System.ComponentModel.DataAnnotations;
using JwtTokenWithIdentity.Authentication;

namespace JwtTokenWithIdentity.Tests;

public sealed class JwtOptionsTests
{
    private const string ValidKey = "a-signing-key-that-is-long-enough-0123456789";

    [Fact]
    public void Valid_symmetric_configuration_passes() => Assert.Empty(Validate(new JwtOptions
    {
        Issuer = "issuer",
        Audience = "audience",
        SigningKey = ValidKey,
    }));

    [Theory]
    [InlineData("too-short")]
    [InlineData("")]
    public void Missing_or_short_key_fails(string signingKey) => Assert.NotEmpty(Validate(new JwtOptions
    {
        Issuer = "issuer",
        Audience = "audience",
        SigningKey = signingKey,
    }));

    [Fact]
    public void Configuring_both_key_types_fails() => Assert.NotEmpty(Validate(new JwtOptions
    {
        Issuer = "issuer",
        Audience = "audience",
        SigningKey = ValidKey,
        RsaPrivateKeyPath = "key.pem",
    }));

    [Fact]
    public void Access_token_lifetime_is_bounded() => Assert.NotEmpty(Validate(new JwtOptions
    {
        Issuer = "issuer",
        Audience = "audience",
        SigningKey = ValidKey,
        AccessTokenLifetime = TimeSpan.FromDays(1),
    }));

    private static List<ValidationResult> Validate(JwtOptions options)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);
        return results;
    }
}
