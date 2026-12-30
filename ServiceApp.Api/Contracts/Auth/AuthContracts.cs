using System.ComponentModel.DataAnnotations;

namespace ServiceApp.Api.Contracts.Auth;

public sealed record LoginRequest(
    [param: Required, StringLength(100)] string Login,
    [param: Required, StringLength(200)] string Password);

public sealed record LoginResponse(
    string AccessToken,
    string TokenType,
    DateTimeOffset ExpiresAt,
    UserTokenResponse User);

public sealed record UserTokenResponse(int Id, string Login, string Name, bool IsManager);
