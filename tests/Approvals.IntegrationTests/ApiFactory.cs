using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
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

    public Task InitializeAsync() => _sql.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _sql.DisposeAsync();
    }

    private static string RandomSecret() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
}
