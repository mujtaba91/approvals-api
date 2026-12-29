using Approvals.Api.Features.Users;

namespace Approvals.Api.Features.Requests;

// The whole approval flow in one place; a new step is added here.
public static class ApprovalSteps
{
    // Null means this role cannot submit requests.
    public static RequestStatus? StartFor(Role role) => role switch
    {
        Role.Employee => RequestStatus.PendingManager,
        Role.Manager => RequestStatus.PendingAdmin,
        _ => null
    };

    // Who may act on this status and what approval leads to; null means the request is closed.
    public static (Role Actor, RequestStatus Next)? StepFor(RequestStatus status) => status switch
    {
        RequestStatus.PendingManager => (Role.Manager, RequestStatus.PendingAdmin),
        RequestStatus.PendingAdmin => (Role.Admin, RequestStatus.Approved),
        RequestStatus.Approved or RequestStatus.Rejected => null,
        _ => throw new InvalidOperationException($"No approval step defined for status {status}.")
    };
}
