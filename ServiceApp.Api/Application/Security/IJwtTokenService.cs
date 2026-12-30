using ServiceApp.Api.Contracts.Auth;
using ServiceApp.Api.Domain.Entities;

namespace ServiceApp.Api.Application.Security;

public interface IJwtTokenService
{
    LoginResponse CreateToken(User user);
}
