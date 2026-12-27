using Approvals.Api.Features.Requests;
using Approvals.Api.Features.Users;

namespace Approvals.Api.Features.Audit;

public class AuditEntry
{
    public int Id { get; set; }

    public int RequestId { get; set; }
    public ApprovalRequest Request { get; set; } = null!;

    public int ActorId { get; set; }
    public User Actor { get; set; } = null!;

    public AuditAction Action { get; set; }

    // Null on the Created entry.
    public RequestStatus? FromStatus { get; set; }
    public RequestStatus ToStatus { get; set; }

    public DateTime CreatedAt { get; set; }
}
