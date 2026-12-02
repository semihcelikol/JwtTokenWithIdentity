using System.Net;
using System.Net.Http.Json;
using JwtTokenWithIdentity.Contracts;
using JwtTokenWithIdentity.Tests.Infrastructure;

namespace JwtTokenWithIdentity.Tests;

public sealed class AuthorizationTests(ApiFactory factory) : ApiTestBase<ApiFactory>(factory)
{
    private static readonly TestUser Admin = new(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

    [Fact]
    public async Task Products_require_a_token()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/api/products", Ct)).StatusCode);
    }

    [Fact]
    public async Task Tampered_token_is_rejected()
    {
        var tokens = await LoginSuccessfullyAsync(await CreateConfirmedUserAsync());
        var tampered = tokens with { AccessToken = tokens.AccessToken[..^4] + "AAAA" };

        Assert.Equal(HttpStatusCode.Unauthorized, (await CreateClient(tampered).GetAsync("/api/products", Ct)).StatusCode);
    }

    [Fact]
    public async Task Signed_in_user_can_read_seeded_products()
    {
        var client = CreateClient(await LoginSuccessfullyAsync(await CreateConfirmedUserAsync()));

        var page = await client.GetFromJsonAsync<PagedResponse<ProductResponse>>("/api/products?page=1&pageSize=2", Ct);

        Assert.Equal(2, page!.Items.Count);
        Assert.True(page.TotalCount >= 3);
    }

    [Fact]
    public async Task Regular_user_cannot_create_products_but_admin_can()
    {
        var product = new SaveProductRequest($"Product {Guid.NewGuid():N}", 10m);
        var userClient = CreateClient(await LoginSuccessfullyAsync(await CreateConfirmedUserAsync()));
        var adminClient = CreateClient(await LoginSuccessfullyAsync(Admin));

        Assert.Equal(HttpStatusCode.Forbidden, (await userClient.PostAsJsonAsync("/api/products", product, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await adminClient.PostAsJsonAsync("/api/products", product, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await adminClient.PostAsJsonAsync("/api/products", product, Ct)).StatusCode);
    }

    [Fact]
    public async Task Granted_role_takes_effect_after_refresh()
    {
        var user = await CreateConfirmedUserAsync();
        var userTokens = await LoginSuccessfullyAsync(user);
        var adminClient = CreateClient(await LoginSuccessfullyAsync(Admin));
        var userId = (await CreateClient(userTokens).GetFromJsonAsync<ProfileResponse>("/api/manage/profile", Ct))!.Id;

        var grant = await adminClient.PutAsync($"/api/admin/users/{userId}/roles/Manager", content: null, Ct);
        var refreshed = (await (await RefreshAsync(userTokens.RefreshToken)).Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
        var create = await CreateClient(refreshed).PostAsJsonAsync("/api/products", new SaveProductRequest($"Product {Guid.NewGuid():N}", 5m), Ct);

        Assert.Equal(HttpStatusCode.NoContent, grant.StatusCode);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
    }

    [Fact]
    public async Task Admin_endpoints_are_forbidden_for_regular_users()
    {
        var client = CreateClient(await LoginSuccessfullyAsync(await CreateConfirmedUserAsync()));

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/users", Ct)).StatusCode);
    }

    [Fact]
    public async Task Admin_lists_users_with_their_roles()
    {
        var adminClient = CreateClient(await LoginSuccessfullyAsync(Admin));

        var page = await adminClient.GetFromJsonAsync<PagedResponse<UserSummaryResponse>>("/api/admin/users?pageSize=100", Ct);

        var admin = Assert.Single(page!.Items, user => user.Email == ApiFactory.AdminEmail);
        Assert.Contains("Admin", admin.Roles);
    }

    [Fact]
    public async Task Admin_cannot_remove_their_own_admin_role()
    {
        var adminTokens = await LoginSuccessfullyAsync(Admin);
        var adminClient = CreateClient(adminTokens);
        var adminId = (await adminClient.GetFromJsonAsync<ProfileResponse>("/api/manage/profile", Ct))!.Id;

        var response = await adminClient.DeleteAsync($"/api/admin/users/{adminId}/roles/Admin", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
