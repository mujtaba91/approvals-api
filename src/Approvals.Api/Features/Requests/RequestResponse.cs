namespace Approvals.Api.Features.Requests;

public record RequestResponse(
    int Id,
    string Title,
    decimal? Amount,
    string Status,
    int CreatedById,
    int DepartmentId,
    string? RejectionReason,
    DateTime CreatedAt,
    DateTime UpdatedAt);
