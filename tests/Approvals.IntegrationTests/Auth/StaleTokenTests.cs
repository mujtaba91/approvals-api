using System.Net;
using System.Net.Http.Json;
using Approvals.Api.Data;
using Approvals.Api.Features.Requests;
using Approvals.Api.Features.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Approvals.IntegrationTests.Auth;

// The token is still valid but the user behind it has changed.
[Collection(ApiCollection.Name)]
public class StaleTokenTests(ApiFactory factory)
{
    [Theory]
    [InlineData("GET", "/requests")]
    [InlineData("GET", "/requests/1")]
    [InlineData("GET", "/requests/1/audit")]
    [InlineData("POST", "/requests/1/approve")]
    [InlineData("GET", "/reports/requests-by-status")]
    public async Task Deleted_user_gets_401(string method, string url)
    {
        var (client, email) = await CreateUserAndLoginAsync(Role.Manager);
        await WithDbAsync(db => db.Users.Where(u => u.Email == email).ExecuteDeleteAsync());

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Employee_who_became_admin_cannot_submit()
    {
        var (client, email) = await CreateUserAndLoginAsync(Role.Employee);
        await WithDbAsync(db => db.Users.Where(u => u.Email == email)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, Role.Admin)));

        var response = await client.PostAsJsonAsync("/requests", new SubmitRequest("New laptop", 1500m));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<(HttpClient Client, string Email)> CreateUserAndLoginAsync(Role role)
    {
        var email = $"{Guid.NewGuid():N}@approvals.local";
        await WithDbAsync(async db =>
        {
            var user = new User
            {
                Name = "Temporary",
                Email = email,
                PasswordHash = string.Empty,
                Role = role,
                Department = await db.Departments.FirstAsync(),
                CreatedAt = DateTime.UtcNow
            };
            user.PasswordHash = new PasswordHasher<User>().HashPassword(user, factory.SeedPassword);
            db.Users.Add(user);
            return await db.SaveChangesAsync();
        });
        return (await factory.CreateClientForAsync(email), email);
    }

    private async Task WithDbAsync(Func<AppDbContext, Task<int>> action)
    {
        using var scope = factory.Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
