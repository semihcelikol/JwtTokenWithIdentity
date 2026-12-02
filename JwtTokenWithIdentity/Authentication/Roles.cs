namespace JwtTokenWithIdentity.Authentication;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string User = "User";

    public static readonly IReadOnlyList<string> All = [Admin, Manager, User];

    public static bool Exists(string role) => All.Contains(role, StringComparer.Ordinal);
}
