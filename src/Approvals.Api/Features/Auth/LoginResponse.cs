namespace Approvals.Api.Features.Auth;

public record LoginResponse(string Token, DateTime ExpiresAt);
