using System.Net;
using System.Net.Http.Json;
using Approvals.Api.Features.Auth;

namespace Approvals.IntegrationTests.Auth;

[Collection(ApiCollection.Name)]
public class LoginTests(ApiFactory factory)
{
    // Proves the container, migrations and app start work.
    [Fact]
    public async Task Api_starts()
    {
        var response = await factory.CreateClient().GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Right_password_returns_a_token()
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/auth/login", new LoginRequest("employee@approvals.local", factory.SeedPassword));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.False(string.IsNullOrEmpty(body?.Token));
    }

    [Fact]
    public async Task Wrong_password_returns_401()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/auth/login", new LoginRequest("employee@approvals.local", "wrong_password"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
