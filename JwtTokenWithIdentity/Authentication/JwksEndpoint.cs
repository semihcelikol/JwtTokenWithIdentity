namespace JwtTokenWithIdentity.Authentication;

public static class JwksEndpoint
{
    public const string Path = "/.well-known/jwks.json";

    /// <summary>
    /// Publishes the public signing key so other services can validate our tokens without sharing a secret.
    /// Mapped only for RS256; an HS256 key is a shared secret and must never be published.
    /// </summary>
    public static IEndpointRouteBuilder MapJwks(this IEndpointRouteBuilder endpoints)
    {
        var keySet = endpoints.ServiceProvider.GetRequiredService<SigningKeyProvider>().PublicKeySet;
        if (keySet is not null)
        {
            endpoints.MapGet(Path, () => TypedResults.Ok(keySet))
                     .AllowAnonymous()
                     .WithName("GetJsonWebKeySet")
                     .WithTags("Discovery");
        }

        return endpoints;
    }
}
