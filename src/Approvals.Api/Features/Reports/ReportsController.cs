using Approvals.Api.Data;
using Approvals.Api.Features.Requests;
using Approvals.Api.Features.Users;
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
        var me = await db.FindCurrentUserAsync(User, ct);
        if (me is null)
            return Problem(statusCode: 401, title: "User no longer exists.");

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
