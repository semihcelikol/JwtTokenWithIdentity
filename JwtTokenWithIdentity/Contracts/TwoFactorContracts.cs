using System.ComponentModel.DataAnnotations;

namespace JwtTokenWithIdentity.Contracts;

public sealed record TwoFactorStatusResponse(
    bool IsEnabled,
    string SharedKey,
    string AuthenticatorUri,
    int RecoveryCodesLeft);

public sealed record TwoFactorCodeRequest([Required] string Code);

public sealed record RecoveryCodesResponse(IReadOnlyList<string> RecoveryCodes);
