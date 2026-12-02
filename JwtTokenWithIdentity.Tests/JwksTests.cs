using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using JwtTokenWithIdentity.Contracts;
using JwtTokenWithIdentity.Tests.Infrastructure;
using Microsoft.IdentityModel.JsonWebTokens;

namespace JwtTokenWithIdentity.Tests;

/// <summary>Runs the API with an RS256 key file instead of the shared HS256 secret.</summary>
public sealed class RsaApiFactory : ApiFactory
{
    private readonly string _keyPath = Path.Combine(Path.GetTempPath(), $"jwt-test-{Guid.NewGuid():N}.pem");

    public RsaApiFactory()
    {
        using var rsa = RSA.Create(2048);
        File.WriteAllText(_keyPath, rsa.ExportRSAPrivateKeyPem());
    }

    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        settings["Jwt:SigningKey"] = string.Empty;
        settings["Jwt:RsaPrivateKeyPath"] = _keyPath;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        File.Delete(_keyPath);
    }
}

public sealed class RsaSigningTests(RsaApiFactory factory) : ApiTestBase<RsaApiFactory>(factory)
{
    [Fact]
    public async Task Tokens_are_signed_with_the_published_key()
    {
        var tokens = await LoginSuccessfullyAsync(await CreateConfirmedUserAsync());
        var keySet = await Client.GetFromJsonAsync<JsonWebKeySetResponse>("/.well-known/jwks.json", Ct);

        var jwt = new JsonWebToken(tokens.AccessToken);
        var key = Assert.Single(keySet!.Keys);
        Assert.Equal("RS256", jwt.Alg);
        Assert.Equal(key.Kid, jwt.Kid);
        Assert.Equal(HttpStatusCode.OK, (await CreateClient(tokens).GetAsync("/api/products", Ct)).StatusCode);
    }

    [Fact]
    public async Task Key_set_contains_no_private_key_material()
    {
        using var document = JsonDocument.Parse(await Client.GetStringAsync("/.well-known/jwks.json", Ct));
        var key = document.RootElement.GetProperty("keys")[0];

        foreach (var privateMember in new[] { "d", "p", "q", "dp", "dq", "qi" })
        {
            Assert.False(key.TryGetProperty(privateMember, out _), $"Private member '{privateMember}' was published.");
        }
    }
}

public sealed class SymmetricSigningTests(ApiFactory factory) : ApiTestBase<ApiFactory>(factory)
{
    [Fact]
    public async Task Shared_secret_is_never_published()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync("/.well-known/jwks.json", Ct)).StatusCode);
    }
}
