using System.ComponentModel.DataAnnotations;

namespace Approvals.Api.Features.Auth;

public record LoginRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MaxLength(128)] string Password);
