using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using JwtTokenWithIdentity.Contracts;

namespace JwtTokenWithIdentity.Tests.Infrastructure;

public sealed record TestUser(string Email, string Password);

/// <summary>Shared steps of the user journeys, written once and reused by every test class.</summary>
public abstract class ApiTestBase<TFactory>(TFactory factory) : IClassFixture<TFactory>
    where TFactory : ApiFactory
{
    protected const string DefaultPassword = "Passw0rd!test";

    protected TFactory Factory { get; } = factory;

    protected HttpClient Client { get; } = factory.CreateClient();

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    protected static TestUser NewUser() => new($"user-{Guid.NewGuid():N}@test.local", DefaultPassword);

    protected Task<HttpResponseMessage> RegisterAsync(TestUser user) =>
        Client.PostAsJsonAsync("/api/account/register", new RegisterRequest("Test User", user.Email, user.Password), Ct);

    protected async Task<TestUser> CreateConfirmedUserAsync()
    {
        var user = NewUser();
        (await RegisterAsync(user)).EnsureSuccessStatusCode();

        var code = Factory.Emails.LatestCode(EmailPurpose.Confirmation, user.Email);
        var confirmed = await Client.PostAsJsonAsync("/api/account/confirm-email", new ConfirmEmailRequest(user.Email, code), Ct);
        Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);

        return user;
    }

    protected Task<HttpResponseMessage> LoginAsync(TestUser user, string? twoFactorCode = null, string? recoveryCode = null) =>
        Client.PostAsJsonAsync("/api/account/login", new LoginRequest(user.Email, user.Password, twoFactorCode, recoveryCode), Ct);

    protected async Task<AuthResponse> LoginSuccessfullyAsync(TestUser user, string? twoFactorCode = null)
    {
        var response = await LoginAsync(user, twoFactorCode);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
    }

    protected Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
        Client.PostAsJsonAsync("/api/account/refresh", new RefreshRequest(refreshToken), Ct);

    protected HttpClient CreateClient(AuthResponse tokens)
    {
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return client;
    }

    protected static async Task<string?> ProblemTitleAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ProblemPayload>(Ct))?.Title;

    /// <summary>Validation errors flattened to "field: message" lines; trace ids are left out on purpose.</summary>
    protected static async Task<IReadOnlyList<string>> ValidationErrorsAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<ProblemPayload>(Ct);
        return [.. (problem?.Errors ?? []).SelectMany(error => error.Value.Select(message => $"{error.Key}: {message}")).Order()];
    }

    private sealed record ProblemPayload(string? Title, Dictionary<string, string[]>? Errors);
}
