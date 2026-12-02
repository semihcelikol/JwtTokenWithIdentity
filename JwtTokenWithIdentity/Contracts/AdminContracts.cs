namespace JwtTokenWithIdentity.Contracts;

public sealed record UserSummaryResponse(
    string Id,
    string Email,
    string FullName,
    bool EmailConfirmed,
    DateTimeOffset? LockoutEnd,
    IReadOnlyList<string> Roles);
