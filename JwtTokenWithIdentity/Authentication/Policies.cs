namespace JwtTokenWithIdentity.Authentication;

public static class Policies
{
    /// <summary>Create, update and delete products. Granted to admins and managers.</summary>
    public const string ManageProducts = nameof(ManageProducts);
}
