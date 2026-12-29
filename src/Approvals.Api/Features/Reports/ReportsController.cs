using System.Security.Claims;
using Approvals.Api.Data;
using Approvals.Api.Features.Requests;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Approvals.Api.Features.Reports;

[ApiController]
[Route("reports")]
public class ReportsController(AppDbContext db) : ControllerBase
{
    [HttpGet("requests-by-status")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<StatusCountResponse>>> RequestsByStatus(CancellationToken ct)
    {
        var userId = int.Parse(User.FindFirstValue("sub")!);
        var me = await db.Users.SingleAsync(u => u.Id == userId, ct);

        var counts = await db.ApprovalRequests
            .VisibleTo(me)
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);

        // SQL returns no row for an empty status, so fill in zeros.
        return Enum.GetValues<RequestStatus>()
            .Select(s => new StatusCountResponse(s.ToString(), counts.GetValueOrDefault(s)))
            .ToList();
    }
}
