namespace ConMedRfid.Infrastructure.Services;

public sealed record AuthUser(
    string Id,
    string Username,
    string Email,
    string Role);

public sealed record AuthActor(string UserId, string Username, string? Role = null);

public sealed record PublicUser(
    string Id,
    string Username,
    string Email,
    string Role,
    bool IsActive,
    DateTime? CreatedAt,
    DateTime? LastLoginAt);

public sealed record RegisterUserInput(
    string Username,
    string Email,
    string Password,
    string Role);
