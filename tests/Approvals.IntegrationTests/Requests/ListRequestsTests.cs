using System.Net;
using System.Net.Http.Json;
using Approvals.Api.Common.Pagination;
using Approvals.Api.Features.Requests;

namespace Approvals.IntegrationTests.Requests;

[Collection(ApiCollection.Name)]
public class ListRequestsTests(ApiFactory factory)
{
    [Fact]
    public async Task Page_and_page_size_are_applied()
    {
        var employee = await factory.CreateClientForAsync(TestUsers.Employee);
        var older = await SubmitAsync(employee);
        var newer = await SubmitAsync(employee);

        var first = await employee.GetFromJsonAsync<PagedResponse<RequestResponse>>("/requests?page=1&pageSize=1");
        var second = await employee.GetFromJsonAsync<PagedResponse<RequestResponse>>("/requests?page=2&pageSize=1");

        Assert.Equal(newer, Assert.Single(first!.Items).Id);
        Assert.Equal(older, Assert.Single(second!.Items).Id);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("page=1&pageSize=101")]
    public async Task Out_of_range_paging_gets_400(string query)
    {
        var employee = await factory.CreateClientForAsync(TestUsers.Employee);

        var response = await employee.GetAsync($"/requests?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<int> SubmitAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/requests", new SubmitRequest("New laptop", 1500m));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RequestResponse>())!.Id;
    }
}
