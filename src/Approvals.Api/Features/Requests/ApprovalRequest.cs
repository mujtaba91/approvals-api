using Approvals.Api.Features.Departments;
using Approvals.Api.Features.Users;

namespace Approvals.Api.Features.Requests;

public class ApprovalRequest
{
    public int Id { get; set; }
    public required string Title { get; set; }
    public decimal? Amount { get; set; }
    public RequestStatus Status { get; set; }

    public int CreatedById { get; set; }
    public User CreatedBy { get; set; } = null!;

    // Copied from the creator at submit time.
    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;

    public string? RejectionReason { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
