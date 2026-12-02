using System.Net;
using System.Net.Http.Json;
using JwtTokenWithIdentity.Contracts;
using JwtTokenWithIdentity.Tests.Infrastructure;

namespace JwtTokenWithIdentity.Tests;

public sealed class RefreshTokenTests(ApiFactory factory) : ApiTestBase<ApiFactory>(factory)
{
    [Fact]
    public async Task Refresh_rotates_the_refresh_token()
    {
        var user = await CreateConfirmedUserAsync();
        var first = await LoginSuccessfullyAsync(user);

        var response = await RefreshAsync(first.RefreshToken);
        var second = await response.Content.ReadFromJsonAsync<AuthResponse>(Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual(first.RefreshToken, second!.RefreshToken);
        Assert.NotEqual(first.AccessToken, second.AccessToken);
    }

    [Fact]
    public async Task Reusing_a_rotated_token_revokes_the_whole_session_family()
    {
        var user = await CreateConfirmedUserAsync();
        var first = await LoginSuccessfullyAsync(user);
        var second = (await (await RefreshAsync(first.RefreshToken)).Content.ReadFromJsonAsync<AuthResponse>(Ct))!;

        // An attacker replays the stolen, already rotated token...
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(first.RefreshToken)).StatusCode);

        // ...so the legitimate client's newer token stops working as well.
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(second.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        var user = await CreateConfirmedUserAsync();
        var tokens = await LoginSuccessfullyAsync(user);

        var logout = await CreateClient(tokens).PostAsJsonAsync("/api/account/logout", new RefreshRequest(tokens.RefreshToken), Ct);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(tokens.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Logout_all_revokes_every_session_of_the_user()
    {
        var user = await CreateConfirmedUserAsync();
        var laptop = await LoginSuccessfullyAsync(user);
        var phone = await LoginSuccessfullyAsync(user);

        var logout = await CreateClient(laptop).PostAsync("/api/account/logout-all", content: null, Ct);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(laptop.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(phone.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Unknown_refresh_token_is_rejected()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync("not-a-real-token")).StatusCode);
    }
}
