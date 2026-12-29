using System.Security.Claims;
using Approvals.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Approvals.Api.Features.Users;

public static class CurrentUser
{
    // Null when the user was deleted while their token is still valid.
    public static Task<User?> FindCurrentUserAsync(
        this AppDbContext db, ClaimsPrincipal principal, CancellationToken ct)
    {
        var userId = int.Parse(principal.FindFirstValue("sub")!);
        return db.Users.SingleOrDefaultAsync(u => u.Id == userId, ct);
    }
}
