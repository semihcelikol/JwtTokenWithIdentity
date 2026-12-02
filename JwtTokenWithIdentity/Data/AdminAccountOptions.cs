namespace JwtTokenWithIdentity.Data;

public sealed class AdminAccountOptions
{
    public const string SectionName = "Seed:Admin";

    public string? Email { get; init; }

    public string? Password { get; init; }

    public string FullName { get; init; } = "Administrator";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Email) && !string.IsNullOrWhiteSpace(Password);
}
