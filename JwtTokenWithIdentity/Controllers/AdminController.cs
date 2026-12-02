using JwtTokenWithIdentity.Authentication;
using JwtTokenWithIdentity.Contracts;
using JwtTokenWithIdentity.Data;
using JwtTokenWithIdentity.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace JwtTokenWithIdentity.Controllers;

/// <summary>
/// User and role management. Role changes reach the user's access token on the next refresh,
/// because <see cref="AuthTokenIssuer"/> reads roles from the database every time.
/// </summary>
[ApiController]
[Authorize(Roles = Roles.Admin)]
[Route("api/admin")]
public sealed class AdminController(
    AppDbContext db,
    UserManager<ApplicationUser> userManager) : ControllerBase
{
    [HttpGet("users")]
    [ProducesResponseType<PagedResponse<UserSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUsers([FromQuery] PageRequest pagination, CancellationToken cancellationToken)
    {
        // Roles come from a correlated subquery in the same SQL statement, not from one query per user.
        var users = await db.Users
            .OrderBy(user => user.Email)
            .Select(user => new UserSummaryResponse(
                user.Id,
                user.Email!,
                user.FullName,
                user.EmailConfirmed,
                user.LockoutEnd,
                db.UserRoles
                  .Where(userRole => userRole.UserId == user.Id)
                  .Join(db.Roles, userRole => userRole.RoleId, role => role.Id, (_, role) => role.Name!)
                  .ToList()))
            .ToPagedResponseAsync(pagination, cancellationToken);

        return Ok(users);
    }

    [HttpPut("users/{userId}/roles/{role}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IActionResult> AddRole(string userId, string role) =>
        ChangeRoleAsync(userId, role, async user =>
            await userManager.IsInRoleAsync(user, role)
                ? IdentityResult.Success
                : await userManager.AddToRoleAsync(user, role));

    [HttpDelete("users/{userId}/roles/{role}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IActionResult> RemoveRole(string userId, string role)
    {
        // Prevents an admin from locking every admin out by accident.
        if (role == Roles.Admin && userId == User.GetUserId())
        {
            return Task.FromResult<IActionResult>(
                Problem(statusCode: StatusCodes.Status400BadRequest, title: "You cannot remove your own admin role."));
        }

        return ChangeRoleAsync(userId, role, async user =>
            await userManager.IsInRoleAsync(user, role)
                ? await userManager.RemoveFromRoleAsync(user, role)
                : IdentityResult.Success);
    }

    private async Task<IActionResult> ChangeRoleAsync(string userId, string role, Func<ApplicationUser, Task<IdentityResult>> change)
    {
        if (!Roles.Exists(role))
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: $"Role '{role}' does not exist.");
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "User not found.");
        }

        var result = await change(user);
        return result.Succeeded ? NoContent() : this.IdentityValidationProblem(result);
    }
}
