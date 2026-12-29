using Approvals.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Approvals.Api.Features.Audit;
using Approvals.Api.Features.Users;
using Approvals.Api.Common.Pagination;

namespace Approvals.Api.Features.Requests;

[ApiController]
[Route("requests")]
public class RequestsController(AppDbContext db) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = "Employee,Manager")]
    public async Task<ActionResult<RequestResponse>> Create(SubmitRequest request, CancellationToken ct)
    {
        var user = await db.FindCurrentUserAsync(User, ct);
        if (user is null)
        {
            return UserGone();
        }
        if (ApprovalSteps.StartFor(user.Role) is not RequestStatus startStatus)
        {
            return Problem(statusCode: 403, title: "Your role cannot submit requests.");
        }
        if (user.DepartmentId is not int departmentId)
        {
            return Problem(statusCode: 409, title: "You must belong to a department to submit a request.");
        }
        var now = DateTime.UtcNow;
        var approval = new ApprovalRequest
        {
            Title = request.Title,
            CreatedById = user.Id,
            Amount = request.Amount,
            DepartmentId = departmentId,
            Status = startStatus,
            CreatedAt = now,
            UpdatedAt = now
        };

        var audit = new AuditEntry
        {
            Request = approval,
            ActorId = user.Id,
            Action = AuditAction.Created,
            FromStatus = null,
            ToStatus = approval.Status,
            CreatedAt = now
        };

        db.ApprovalRequests.Add(approval);
        db.AuditEntries.Add(audit);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = approval.Id }, new RequestResponse(
            approval.Id, approval.Title, approval.Amount, approval.Status.ToString(),
            approval.CreatedById, approval.DepartmentId, approval.RejectionReason,
            approval.CreatedAt, approval.UpdatedAt));
    }

    [HttpGet]
    [Authorize]
    public async Task<ActionResult<PagedResponse<RequestResponse>>> List([FromQuery] PageQuery paging, CancellationToken ct)
    {
        var me = await db.FindCurrentUserAsync(User, ct);
        if (me is null)
            return UserGone();

        return await ToResponse(db.ApprovalRequests.VisibleTo(me).OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id))
            .ToPagedResponseAsync(paging, ct);
    }

    [HttpGet("{id:int}")]
    [Authorize]
    public async Task<ActionResult<RequestResponse>> Get(int id, CancellationToken ct)
    {
        var me = await db.FindCurrentUserAsync(User, ct);
        if (me is null)
            return UserGone();

        var request = await ToResponse(db.ApprovalRequests.VisibleTo(me).Where(a => a.Id == id))
            .SingleOrDefaultAsync(ct);

        // 404 for hidden requests too, so ids cannot be probed.
        return request is null ? NotFound() : request;
    }

    // Not paged: a request has at most three entries.
    [HttpGet("{id:int}/audit")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<AuditEntryResponse>>> Audit(int id, CancellationToken ct)
    {
        var me = await db.FindCurrentUserAsync(User, ct);
        if (me is null)
            return UserGone();

        if (!await db.ApprovalRequests.VisibleTo(me).AnyAsync(a => a.Id == id, ct))
            return NotFound();

        return await db.AuditEntries
            .Where(e => e.RequestId == id)
            .OrderBy(e => e.CreatedAt).ThenBy(e => e.Id)
            .Select(e => new AuditEntryResponse(
                e.Action.ToString(),
                e.FromStatus == null ? null : e.FromStatus.ToString(),
                e.ToStatus.ToString(),
                e.ActorId,
                e.Actor.Name,
                e.CreatedAt))
            .ToListAsync(ct);
    }

    [HttpPost("{id:int}/approve")]
    [Authorize(Roles = "Manager,Admin")]
    public Task<ActionResult<RequestResponse>> Approve(int id, CancellationToken ct) =>
        DecideAsync(id, AuditAction.Approved, null, ct);

    [HttpPost("{id:int}/reject")]
    [Authorize(Roles = "Manager,Admin")]
    public Task<ActionResult<RequestResponse>> Reject(int id, RejectRequest body, CancellationToken ct) =>
        DecideAsync(id, AuditAction.Rejected, body.Reason, ct);

    private async Task<ActionResult<RequestResponse>> DecideAsync(
        int id, AuditAction action, string? reason, CancellationToken ct)
    {
        var me = await db.FindCurrentUserAsync(User, ct);
        if (me is null)
            return UserGone();

        // Starting from the visible set gives other departments a 404.
        var request = await db.ApprovalRequests.VisibleTo(me).SingleOrDefaultAsync(a => a.Id == id, ct);
        if (request is null)
            return NotFound();

        var from = request.Status;
        if (ApprovalSteps.StepFor(from) is not var (actor, next))
            return Problem(statusCode: 409, title: "This request is already closed.");

        if (me.Role != actor)
            return Problem(statusCode: 403, title: "You cannot act on this request at this stage.");

        var now = DateTime.UtcNow;
        request.Status = action == AuditAction.Rejected ? RequestStatus.Rejected : next;
        request.RejectionReason = reason;
        request.UpdatedAt = now;

        db.AuditEntries.Add(new AuditEntry
        {
            Request = request,
            ActorId = me.Id,
            Action = action,
            FromStatus = from,
            ToStatus = request.Status,
            CreatedAt = now
        });

        try
        {
            // One save: the change and its audit entry commit together or not at all.
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Problem(statusCode: 409, title: "The request was changed by someone else. Reload and retry.");
        }

        return new RequestResponse(
            request.Id, request.Title, request.Amount, request.Status.ToString(),
            request.CreatedById, request.DepartmentId, request.RejectionReason,
            request.CreatedAt, request.UpdatedAt);
    }

    private ObjectResult UserGone() => Problem(statusCode: 401, title: "User no longer exists.");

    private static IQueryable<RequestResponse> ToResponse(IQueryable<ApprovalRequest> query) =>
        query.Select(a => new RequestResponse(
            a.Id, a.Title, a.Amount, a.Status.ToString(), a.CreatedById, a.DepartmentId,
            a.RejectionReason, a.CreatedAt, a.UpdatedAt));
}
