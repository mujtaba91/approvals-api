namespace Approvals.Api.Features.Audit;

public record AuditEntryResponse(
    string Action,
    string? FromStatus,
    string ToStatus,
    int ActorId,
    string ActorName,
    DateTime CreatedAt);
