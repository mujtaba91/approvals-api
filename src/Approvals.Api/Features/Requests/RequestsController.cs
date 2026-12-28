using Approvals.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Approvals.Api.Features.Audit;
using Approvals.Api.Features.Users;

namespace Approvals.Api.Features.Requests;

[ApiController]
[Route("requests")]
public class RequestsController(AppDbContext db) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = "Employee,Manager")]
    public async Task<ActionResult<RequestResponse>> Create(SubmitRequest request, CancellationToken ct)
    {
        var userId = int.Parse(User.FindFirstValue("sub")!);

        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, ct);
        if (user == null)
        {
            return Problem(statusCode: 401, title: "User no longer exists.");
        }
        var now = DateTime.UtcNow;
        var approval = new ApprovalRequest
        {
            Title = request.Title,
            CreatedById = userId,
            Amount = request.Amount,
            DepartmentId = user.DepartmentId!.Value,
            Status = user.Role == Role.Manager ? RequestStatus.PendingAdmin : RequestStatus.PendingManager,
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
        return StatusCode(201, new RequestResponse(
            approval.Id, approval.Title, approval.Amount, approval.Status.ToString(),
            approval.CreatedById, approval.DepartmentId, approval.RejectionReason,
            approval.CreatedAt, approval.UpdatedAt));
    }
}
