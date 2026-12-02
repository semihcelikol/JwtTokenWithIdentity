using System.Net;
using System.Net.Http.Json;
using JwtTokenWithIdentity.Contracts;
using JwtTokenWithIdentity.Tests.Infrastructure;

namespace JwtTokenWithIdentity.Tests;

public sealed class TwoFactorTests(ApiFactory factory) : ApiTestBase<ApiFactory>(factory)
{
    [Fact]
    public async Task Authenticator_app_protects_the_login()
    {
        var user = await CreateConfirmedUserAsync();
        var (sharedKey, _) = await EnableTwoFactorAsync(user);

        var withoutCode = await LoginAsync(user);
        Assert.Equal(HttpStatusCode.Unauthorized, withoutCode.StatusCode);
        Assert.Equal("Two-factor code required.", await ProblemTitleAsync(withoutCode));

        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(user, twoFactorCode: "000000")).StatusCode);
        await LoginSuccessfullyAsync(user, Totp.Compute(sharedKey));
    }

    [Fact]
    public async Task Recovery_code_works_only_once()
    {
        var user = await CreateConfirmedUserAsync();
        var (_, recoveryCodes) = await EnableTwoFactorAsync(user);

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user, recoveryCode: recoveryCodes[0])).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(user, recoveryCode: recoveryCodes[0])).StatusCode);
    }

    [Fact]
    public async Task Enabling_two_factor_signs_out_existing_sessions()
    {
        var user = await CreateConfirmedUserAsync();
        var oldTokens = await LoginSuccessfullyAsync(user);

        await EnableTwoFactorAsync(user, oldTokens);

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(oldTokens.RefreshToken)).StatusCode);
    }

    private async Task<(string SharedKey, IReadOnlyList<string> RecoveryCodes)> EnableTwoFactorAsync(TestUser user, AuthResponse? tokens = null)
    {
        var client = CreateClient(tokens ?? await LoginSuccessfullyAsync(user));
        var status = (await client.GetFromJsonAsync<TwoFactorStatusResponse>("/api/manage/2fa", Ct))!;
        Assert.StartsWith("otpauth://totp/", status.AuthenticatorUri, StringComparison.Ordinal);

        var enable = await client.PostAsJsonAsync("/api/manage/2fa/enable", new TwoFactorCodeRequest(Totp.Compute(status.SharedKey)), Ct);
        Assert.Equal(HttpStatusCode.OK, enable.StatusCode);

        var recoveryCodes = (await enable.Content.ReadFromJsonAsync<RecoveryCodesResponse>(Ct))!.RecoveryCodes;
        return (status.SharedKey, recoveryCodes);
    }
}
