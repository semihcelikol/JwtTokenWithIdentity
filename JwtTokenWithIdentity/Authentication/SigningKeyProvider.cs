using System.Security.Cryptography;
using System.Text;
using JwtTokenWithIdentity.Contracts;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace JwtTokenWithIdentity.Authentication;

/// <summary>
/// Single source of the key material, shared by token issuing and token validation
/// so both sides always use the same key and algorithm.
/// </summary>
public sealed class SigningKeyProvider : IDisposable
{
    private readonly RSA? _rsa;

    public SigningKeyProvider(IOptions<JwtOptions> options)
    {
        var jwt = options.Value;

        if (jwt.UsesAsymmetricKey)
        {
            _rsa = RSA.Create();
            _rsa.ImportFromPem(File.ReadAllText(jwt.RsaPrivateKeyPath!));

            var key = new RsaSecurityKey(_rsa);
            key.KeyId = Base64UrlEncoder.Encode(key.ComputeJwkThumbprint());

            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256);
            PublicKeySet = new JsonWebKeySetResponse([CreatePublicJwk(_rsa, key.KeyId)]);
        }
        else
        {
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey!));
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        }
    }

    public SigningCredentials SigningCredentials { get; }

    public SecurityKey ValidationKey => SigningCredentials.Key;

    public string Algorithm => SigningCredentials.Algorithm;

    /// <summary>Public keys to publish; <c>null</c> for symmetric keys, which must never leave the server.</summary>
    public JsonWebKeySetResponse? PublicKeySet { get; }

    public void Dispose() => _rsa?.Dispose();

    private static PublicJsonWebKey CreatePublicJwk(RSA rsa, string keyId)
    {
        // Export only the public part (n, e); the private exponent is never exposed.
        var parameters = rsa.ExportParameters(includePrivateParameters: false);

        return new PublicJsonWebKey(
            Kty: JsonWebAlgorithmsKeyTypes.RSA,
            Use: JsonWebKeyUseNames.Sig,
            Alg: SecurityAlgorithms.RsaSha256,
            Kid: keyId,
            N: Base64UrlEncoder.Encode(parameters.Modulus),
            E: Base64UrlEncoder.Encode(parameters.Exponent));
    }
}
