namespace JwtTokenWithIdentity.Contracts;

public sealed record JsonWebKeySetResponse(IReadOnlyList<PublicJsonWebKey> Keys);

public sealed record PublicJsonWebKey(string Kty, string Use, string Alg, string Kid, string N, string E);
