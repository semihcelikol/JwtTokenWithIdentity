using Microsoft.AspNetCore.Identity;

namespace JwtTokenWithIdentity.Data;

public sealed class ApplicationUser : IdentityUser
{
    public const int FullNameMaxLength = 60;

    public string FullName { get; set; } = string.Empty;
}
