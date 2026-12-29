using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Approvals.Api.Data;
using Approvals.Api.Features.Auth;
using Approvals.Api.Features.Departments;
using Approvals.Api.Features.Users;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Testcontainers.MsSql;

namespace Approvals.IntegrationTests;

// Runs the real API in memory against a throwaway SQL Server container.
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _sql =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    // Random per run, so no secret lives in the repo.
    public string SeedPassword { get; } = RandomSecret();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var connection = new SqlConnectionStringBuilder(_sql.GetConnectionString())
        {
            InitialCatalog = "Approvals"
        };

        // Development makes Program apply migrations and seed the three users.
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Default", connection.ConnectionString);
        builder.UseSetting("Jwt:Issuer", "approvals-tests");
        builder.UseSetting("Jwt:Audience", "approvals-tests");
        builder.UseSetting("Jwt:Key", RandomSecret());
        builder.UseSetting("Seed:Password", SeedPassword);
    }

    // A client already logged in as one of TestUsers.
    public async Task<HttpClient> CreateClientForAsync(string email)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/auth/login", new LoginRequest(email, SeedPassword));
        response.EnsureSuccessStatusCode();

        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.Token);
        return client;
    }

    // Adds a second department and a user without one after the app has migrated and seeded.
    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var manager = new User
        {
            Name = "Other Manager",
            Email = TestUsers.OtherManager,
            PasswordHash = string.Empty,
            Role = Role.Manager,
            Department = new Department { Name = "Sales" },
            CreatedAt = DateTime.UtcNow
        };
        var noDepartment = new User
        {
            Name = "No Department",
            Email = TestUsers.NoDepartment,
            PasswordHash = string.Empty,
            Role = Role.Employee,
            CreatedAt = DateTime.UtcNow
        };

        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        manager.PasswordHash = hasher.HashPassword(manager, SeedPassword);
        noDepartment.PasswordHash = hasher.HashPassword(noDepartment, SeedPassword);
        db.Users.AddRange(manager, noDepartment);
        db.SaveChanges();

        return host;
    }

    public Task InitializeAsync() => _sql.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _sql.DisposeAsync();
    }

    private static string RandomSecret() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
}
