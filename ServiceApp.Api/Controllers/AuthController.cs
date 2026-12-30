using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ServiceApp.Api.Application.Security;
using ServiceApp.Api.Contracts.Auth;
using ServiceApp.Api.Infrastructure.Persistence;

namespace ServiceApp.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    ServiceAppDbContext db,
    IPasswordHasher passwordHasher,
    IJwtTokenService tokenService) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(
        LoginRequest command,
        CancellationToken cancellationToken)
    {
        var login = command.Login.Trim();
        var user = await db.Users.FirstOrDefaultAsync(item => item.Login == login, cancellationToken);
        if (user is null || !passwordHasher.Verify(command.Password, user.PasswordHash))
        {
            return Unauthorized();
        }

        return Ok(tokenService.CreateToken(user));
    }
}
