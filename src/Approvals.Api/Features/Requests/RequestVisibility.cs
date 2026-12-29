using Approvals.Api.Features.Users;

namespace Approvals.Api.Features.Requests;

public static class RequestVisibility
{
    // Employee: own requests; manager: own department; admin: all.
    public static IQueryable<ApprovalRequest> VisibleTo(this IQueryable<ApprovalRequest> query, User user) =>
        user.Role switch
        {
            Role.Employee => query.Where(a => a.CreatedById == user.Id),
            Role.Manager => query.Where(a => a.DepartmentId == user.DepartmentId),
            Role.Admin => query,
            _ => throw new InvalidOperationException($"No visibility rule for role {user.Role}.")
        };
}
