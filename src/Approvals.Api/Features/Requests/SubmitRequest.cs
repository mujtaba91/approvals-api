using System.ComponentModel.DataAnnotations;

namespace Approvals.Api.Features.Requests;

public record SubmitRequest(
    [Required, MaxLength(200)] string Title,
    [Range(typeof(decimal), "0.01", "9999999999999999.99", ParseLimitsInInvariantCulture = true)] decimal? Amount);
