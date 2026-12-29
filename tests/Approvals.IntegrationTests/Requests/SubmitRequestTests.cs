using System.Net;
using System.Net.Http.Json;
using Approvals.Api.Features.Audit;
using Approvals.Api.Features.Requests;

namespace Approvals.IntegrationTests.Requests;

[Collection(ApiCollection.Name)]
public class SubmitRequestTests(ApiFactory factory)
{
    [Fact]
    public async Task Location_header_points_to_the_new_request()
    {
        var employee = await factory.CreateClientForAsync(TestUsers.Employee);

        var response = await employee.PostAsJsonAsync("/requests", new SubmitRequest("New laptop", 1500m));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<RequestResponse>();
        var fetched = await employee.GetFromJsonAsync<RequestResponse>(response.Headers.Location);
        Assert.Equal(created!.Id, fetched!.Id);
    }

    [Fact]
    public async Task User_without_a_department_gets_409()
    {
        var user = await factory.CreateClientForAsync(TestUsers.NoDepartment);

        var response = await user.PostAsJsonAsync("/requests", new SubmitRequest("New laptop", 1500m));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Dates_read_back_are_marked_as_utc()
    {
        var employee = await factory.CreateClientForAsync(TestUsers.Employee);
        var response = await employee.PostAsJsonAsync("/requests", new SubmitRequest("New laptop", 1500m));
        var created = await response.Content.ReadFromJsonAsync<RequestResponse>();

        var fetched = await employee.GetFromJsonAsync<RequestResponse>($"/requests/{created!.Id}");
        var audit = await employee.GetFromJsonAsync<List<AuditEntryResponse>>($"/requests/{created.Id}/audit");

        Assert.Equal(DateTimeKind.Utc, fetched!.CreatedAt.Kind);
        Assert.Equal(DateTimeKind.Utc, fetched.UpdatedAt.Kind);
        Assert.Equal(created.CreatedAt, fetched.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, Assert.Single(audit!).CreatedAt.Kind);
    }
}
