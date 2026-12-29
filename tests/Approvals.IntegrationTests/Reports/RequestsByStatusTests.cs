using System.Net;
using System.Net.Http.Json;
using Approvals.Api.Features.Reports;
using Approvals.Api.Features.Requests;

namespace Approvals.IntegrationTests.Reports;

[Collection(ApiCollection.Name)]
public class RequestsByStatusTests(ApiFactory factory)
{
    // Compares before and after because the test database is shared.
    [Theory]
    [InlineData(TestUsers.Employee, 1)]
    [InlineData(TestUsers.Manager, 2)]
    [InlineData(TestUsers.Admin, 2)]
    [InlineData(TestUsers.OtherManager, 0)]
    public async Task Counts_only_what_the_caller_can_see(string email, int expectedNew)
    {
        var employee = await factory.CreateClientForAsync(TestUsers.Employee);
        var manager = await factory.CreateClientForAsync(TestUsers.Manager);
        var caller = await factory.CreateClientForAsync(email);
        var before = await GetCountsAsync(caller);

        await SubmitAsync(employee);
        await SubmitAsync(manager);

        var after = await GetCountsAsync(caller);
        Assert.Equal(expectedNew, after.Values.Sum() - before.Values.Sum());
    }

    [Fact]
    public async Task Approval_moves_a_request_between_counts()
    {
        var manager = await factory.CreateClientForAsync(TestUsers.Manager);
        var admin = await factory.CreateClientForAsync(TestUsers.Admin);
        var id = await SubmitAsync(manager);
        var before = await GetCountsAsync(admin);

        var approve = await admin.PostAsync($"/requests/{id}/approve", null);
        approve.EnsureSuccessStatusCode();

        var after = await GetCountsAsync(admin);
        Assert.Equal(before["PendingAdmin"] - 1, after["PendingAdmin"]);
        Assert.Equal(before["Approved"] + 1, after["Approved"]);
    }

    [Fact]
    public async Task Every_status_is_listed_even_at_zero()
    {
        var otherManager = await factory.CreateClientForAsync(TestUsers.OtherManager);

        var counts = await GetCountsAsync(otherManager);

        Assert.Equal(Enum.GetNames<RequestStatus>().Order(), counts.Keys.Order());
        Assert.All(counts.Values, count => Assert.Equal(0, count));
    }

    [Fact]
    public async Task Anonymous_caller_gets_401()
    {
        var response = await factory.CreateClient().GetAsync("/reports/requests-by-status");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static async Task<int> SubmitAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/requests", new SubmitRequest("New laptop", 1500m));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RequestResponse>())!.Id;
    }

    private static async Task<Dictionary<string, int>> GetCountsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<List<StatusCountResponse>>("/reports/requests-by-status"))!
            .ToDictionary(c => c.Status, c => c.Count);
}
