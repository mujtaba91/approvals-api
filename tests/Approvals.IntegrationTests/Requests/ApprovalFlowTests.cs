using System.Net;
using System.Net.Http.Json;
using Approvals.Api.Data;
using Approvals.Api.Features.Audit;
using Approvals.Api.Features.Requests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Approvals.IntegrationTests.Requests;

[Collection(ApiCollection.Name)]
public class ApprovalFlowTests(ApiFactory factory)
{
    [Fact]
    public async Task Employee_request_is_approved_by_manager_then_admin()
    {
        var employee = await factory.CreateClientForAsync(TestUsers.Employee);
        var manager = await factory.CreateClientForAsync(TestUsers.Manager);
        var admin = await factory.CreateClientForAsync(TestUsers.Admin);

        var submitted = await SubmitAsync(employee);
        Assert.Equal("PendingManager", submitted.Status);

        var afterManager = await ApproveAsync(manager, submitted.Id);
        Assert.Equal("PendingAdmin", afterManager.Status);

        var afterAdmin = await ApproveAsync(admin, submitted.Id);
        Assert.Equal("Approved", afterAdmin.Status);

        var audit = await GetAuditAsync(employee, submitted.Id);
        Assert.Collection(audit,
            e => AssertEntry(e, "Created", null, "PendingManager"),
            e => AssertEntry(e, "Approved", "PendingManager", "PendingAdmin"),
            e => AssertEntry(e, "Approved", "PendingAdmin", "Approved"));
        Assert.Equal(3, audit.Select(e => e.ActorId).Distinct().Count());
    }

    [Fact]
    public async Task Manager_request_skips_the_manager_step()
    {
        var manager = await factory.CreateClientForAsync(TestUsers.Manager);

        var submitted = await SubmitAsync(manager);

        Assert.Equal("PendingAdmin", submitted.Status);
    }

    [Fact]
    public async Task Rejecting_closes_the_request_and_records_it()
    {
        var employee = await factory.CreateClientForAsync(TestUsers.Employee);
        var manager = await factory.CreateClientForAsync(TestUsers.Manager);
        var submitted = await SubmitAsync(employee);

        var response = await manager.PostAsJsonAsync(
            $"/requests/{submitted.Id}/reject", new RejectRequest("Over budget"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rejected = await response.Content.ReadFromJsonAsync<RequestResponse>();
        Assert.Equal("Rejected", rejected!.Status);
        Assert.Equal("Over budget", rejected.RejectionReason);

        var audit = await GetAuditAsync(employee, submitted.Id);
        Assert.Collection(audit,
            e => AssertEntry(e, "Created", null, "PendingManager"),
            e => AssertEntry(e, "Rejected", "PendingManager", "Rejected"));
    }

    [Fact]
    public async Task Admin_cannot_skip_the_manager()
    {
        var employee = await factory.CreateClientForAsync(TestUsers.Employee);
        var admin = await factory.CreateClientForAsync(TestUsers.Admin);
        var submitted = await SubmitAsync(employee);

        var response = await PostApproveAsync(admin, submitted.Id);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertUnchangedAsync(employee, submitted);
    }

    [Fact]
    public async Task Closed_request_cannot_be_approved_again()
    {
        var manager = await factory.CreateClientForAsync(TestUsers.Manager);
        var admin = await factory.CreateClientForAsync(TestUsers.Admin);
        var submitted = await SubmitAsync(manager);
        await ApproveAsync(admin, submitted.Id);

        var response = await PostApproveAsync(admin, submitted.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(2, (await GetAuditAsync(admin, submitted.Id)).Count);
    }

    [Fact]
    public async Task Manager_of_another_department_gets_404()
    {
        var employee = await factory.CreateClientForAsync(TestUsers.Employee);
        var otherManager = await factory.CreateClientForAsync(TestUsers.OtherManager);
        var submitted = await SubmitAsync(employee);

        var get = await otherManager.GetAsync($"/requests/{submitted.Id}");
        var approve = await PostApproveAsync(otherManager, submitted.Id);

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, approve.StatusCode);
        await AssertUnchangedAsync(employee, submitted);
    }

    [Fact]
    public async Task Employee_cannot_approve()
    {
        var employee = await factory.CreateClientForAsync(TestUsers.Employee);
        var submitted = await SubmitAsync(employee);

        var response = await PostApproveAsync(employee, submitted.Id);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertUnchangedAsync(employee, submitted);
    }

    [Fact]
    public async Task Two_approvals_at_once_give_one_success_and_one_conflict()
    {
        var manager = await factory.CreateClientForAsync(TestUsers.Manager);
        var admin = await factory.CreateClientForAsync(TestUsers.Admin);
        var submitted = await SubmitAsync(manager);

        var responses = await Task.WhenAll(
            PostApproveAsync(admin, submitted.Id),
            PostApproveAsync(admin, submitted.Id));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict],
            responses.Select(r => r.StatusCode).Order());
        Assert.Single(await GetAuditAsync(admin, submitted.Id), e => e.Action == "Approved");
    }

    // Two contexts force the overlap that the HTTP test cannot guarantee.
    [Fact]
    public async Task Stale_save_is_refused_and_leaves_no_audit_entry()
    {
        var manager = await factory.CreateClientForAsync(TestUsers.Manager);
        var submitted = await SubmitAsync(manager);

        using var firstScope = factory.Services.CreateScope();
        using var secondScope = factory.Services.CreateScope();
        var firstDb = firstScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var secondDb = secondScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var first = await firstDb.ApprovalRequests.SingleAsync(r => r.Id == submitted.Id);
        var second = await secondDb.ApprovalRequests.SingleAsync(r => r.Id == submitted.Id);

        first.Status = RequestStatus.Approved;
        await firstDb.SaveChangesAsync();

        second.Status = RequestStatus.Rejected;
        secondDb.AuditEntries.Add(new AuditEntry
        {
            Request = second,
            ActorId = second.CreatedById,
            Action = AuditAction.Rejected,
            FromStatus = RequestStatus.PendingAdmin,
            ToStatus = RequestStatus.Rejected,
            CreatedAt = DateTime.UtcNow
        });

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondDb.SaveChangesAsync());
        Assert.Single(await GetAuditAsync(manager, submitted.Id));
    }

    private static async Task<RequestResponse> SubmitAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/requests", new SubmitRequest("New laptop", 1500m));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<RequestResponse>())!;
    }

    private static Task<HttpResponseMessage> PostApproveAsync(HttpClient client, int id) =>
        client.PostAsync($"/requests/{id}/approve", null);

    private static async Task<RequestResponse> ApproveAsync(HttpClient client, int id)
    {
        var response = await PostApproveAsync(client, id);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<RequestResponse>())!;
    }

    private static async Task<List<AuditEntryResponse>> GetAuditAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync<List<AuditEntryResponse>>($"/requests/{id}/audit"))!;

    private static async Task AssertUnchangedAsync(HttpClient client, RequestResponse submitted)
    {
        var current = await client.GetFromJsonAsync<RequestResponse>($"/requests/{submitted.Id}");
        Assert.Equal(submitted.Status, current!.Status);
        Assert.Single(await GetAuditAsync(client, submitted.Id));
    }

    private static void AssertEntry(AuditEntryResponse entry, string action, string? from, string to)
    {
        Assert.Equal(action, entry.Action);
        Assert.Equal(from, entry.FromStatus);
        Assert.Equal(to, entry.ToStatus);
    }
}
