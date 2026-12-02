using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace JwtTokenWithIdentity.Infrastructure;

public static class ControllerExtensions
{
    /// <summary>Maps Identity errors to the same RFC 9457 validation response that model validation uses.</summary>
    public static ActionResult IdentityValidationProblem(this ControllerBase controller, IdentityResult result)
    {
        var errors = new ModelStateDictionary();
        foreach (var error in result.Errors)
        {
            errors.AddModelError(error.Code, error.Description);
        }

        return controller.ValidationProblem(errors);
    }
}
