using System.ComponentModel.DataAnnotations;

namespace Approvals.Api.Features.Requests;

public record RejectRequest([Required, MaxLength(500)] string Reason);
