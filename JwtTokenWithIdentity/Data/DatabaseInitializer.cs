using JwtTokenWithIdentity.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JwtTokenWithIdentity.Data;

public sealed partial class DatabaseInitializer(
    AppDbContext db,
    RoleManager<IdentityRole> roleManager,
    UserManager<ApplicationUser> userManager,
    IOptions<DatabaseOptions> databaseOptions,
    IOptions<AdminAccountOptions> adminOptions,
    ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        if (databaseOptions.Value.MigrateOnStartup)
        {
            await db.Database.MigrateAsync(cancellationToken);
        }

        await SeedRolesAsync(cancellationToken);
        await SeedAdminAsync();
    }

    private async Task SeedRolesAsync(CancellationToken cancellationToken)
    {
        var existingRoles = await roleManager.Roles.Select(role => role.Name!).ToListAsync(cancellationToken);

        foreach (var role in Roles.All.Except(existingRoles))
        {
            EnsureSucceeded(await roleManager.CreateAsync(new IdentityRole(role)), $"create role '{role}'");
        }
    }

    private async Task SeedAdminAsync()
    {
        var admin = adminOptions.Value;
        if (!admin.IsConfigured || await userManager.FindByEmailAsync(admin.Email!) is not null)
        {
            return;
        }

        var user = new ApplicationUser
        {
            UserName = admin.Email,
            Email = admin.Email,
            FullName = admin.FullName,
            EmailConfirmed = true,
        };

        EnsureSucceeded(await userManager.CreateAsync(user, admin.Password!), "create the admin account");
        EnsureSucceeded(await userManager.AddToRolesAsync(user, Roles.All), "assign roles to the admin account");
        LogAdminCreated(admin.Email!);
    }

    private static void EnsureSucceeded(IdentityResult result, string action)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join(" ", result.Errors.Select(error => error.Description));
            throw new InvalidOperationException($"Could not {action}: {errors}");
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded admin account {Email}.")]
    private partial void LogAdminCreated(string email);
}
