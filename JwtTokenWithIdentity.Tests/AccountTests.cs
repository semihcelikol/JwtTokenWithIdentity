using System.Net;
using System.Net.Http.Json;
using JwtTokenWithIdentity.Contracts;
using JwtTokenWithIdentity.Tests.Infrastructure;
using Microsoft.IdentityModel.JsonWebTokens;

namespace JwtTokenWithIdentity.Tests;

public sealed class AccountTests(ApiFactory factory) : ApiTestBase<ApiFactory>(factory)
{
    [Fact]
    public async Task Login_requires_a_confirmed_email()
    {
        var user = NewUser();
        Assert.Equal(HttpStatusCode.Accepted, (await RegisterAsync(user)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(user)).StatusCode);

        var code = Factory.Emails.LatestCode(EmailPurpose.Confirmation, user.Email);
        await Client.PostAsJsonAsync("/api/account/confirm-email", new ConfirmEmailRequest(user.Email, code), Ct);

        var tokens = await LoginSuccessfullyAsync(user);
        Assert.False(string.IsNullOrEmpty(tokens.RefreshToken));
    }

    [Fact]
    public async Task Access_token_carries_identity_and_role_claims()
    {
        var user = await CreateConfirmedUserAsync();

        var tokens = await LoginSuccessfullyAsync(user);
        var jwt = new JsonWebToken(tokens.AccessToken);

        Assert.Equal(user.Email, jwt.GetClaim("email").Value);
        Assert.Equal("User", jwt.GetClaim("role").Value);
        Assert.Equal("HS256", jwt.Alg);
    }

    [Fact]
    public async Task Registering_an_existing_email_looks_like_a_new_registration()
    {
        var user = NewUser();

        var first = await RegisterAsync(user);
        var second = await RegisterAsync(user);

        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(Ct), await second.Content.ReadAsStringAsync(Ct));
        Assert.Equal(1, Factory.Emails.CountSent(EmailPurpose.Confirmation, user.Email));
    }

    [Fact]
    public async Task Weak_password_is_rejected_with_validation_errors()
    {
        var response = await RegisterAsync(NewUser() with { Password = "weak" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_email_and_wrong_password_produce_the_same_response()
    {
        var user = await CreateConfirmedUserAsync();

        var unknownEmail = await LoginAsync(NewUser());
        var wrongPassword = await LoginAsync(user with { Password = "Wrong-password1" });

        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(await ProblemTitleAsync(unknownEmail), await ProblemTitleAsync(wrongPassword));
    }

    [Fact]
    public async Task Account_locks_after_repeated_wrong_passwords()
    {
        var user = await CreateConfirmedUserAsync();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await LoginAsync(user with { Password = "Wrong-password1" });
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(user)).StatusCode);
    }

    [Fact]
    public async Task Password_reset_ends_existing_sessions()
    {
        var user = await CreateConfirmedUserAsync();
        var oldTokens = await LoginSuccessfullyAsync(user);

        await Client.PostAsJsonAsync("/api/account/forgot-password", new EmailRequest(user.Email), Ct);
        var code = Factory.Emails.LatestCode(EmailPurpose.PasswordReset, user.Email);
        var reset = await Client.PostAsJsonAsync(
            "/api/account/reset-password", new ResetPasswordRequest(user.Email, code, "N3w-Passw0rd!"), Ct);

        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(oldTokens.RefreshToken)).StatusCode);
        await LoginSuccessfullyAsync(user with { Password = "N3w-Passw0rd!" });
    }

    [Fact]
    public async Task Reset_password_for_unknown_email_looks_like_a_wrong_code()
    {
        var user = await CreateConfirmedUserAsync();
        var request = new ResetPasswordRequest(user.Email, "invalid-code", "N3w-Passw0rd!");

        var knownEmail = await Client.PostAsJsonAsync("/api/account/reset-password", request, Ct);
        var unknownEmail = await Client.PostAsJsonAsync("/api/account/reset-password", request with { Email = NewUser().Email }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, knownEmail.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknownEmail.StatusCode);
        Assert.Equal(await ValidationErrorsAsync(knownEmail), await ValidationErrorsAsync(unknownEmail));
    }
}
