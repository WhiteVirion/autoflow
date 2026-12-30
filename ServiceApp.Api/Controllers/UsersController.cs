using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ServiceApp.Api.Application.Security;
using ServiceApp.Api.Contracts.Users;
using ServiceApp.Api.Domain.Entities;
using ServiceApp.Api.Infrastructure.Persistence;

namespace ServiceApp.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = JwtOptions.ManagerRole)]
public sealed class UsersController(ServiceAppDbContext db, IPasswordHasher passwordHasher) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var users = await db.Users
            .AsNoTracking()
            .OrderBy(user => user.Name)
            .Select(user => UserResponse.FromEntity(user))
            .ToListAsync(cancellationToken);

        return Ok(users);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<UserResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        return user is null ? NotFound() : Ok(UserResponse.FromEntity(user));
    }

    [HttpPost]
    public async Task<ActionResult<UserResponse>> Create(CreateUserRequest command, CancellationToken cancellationToken)
    {
        var login = command.Login.Trim();
        if (await db.Users.AnyAsync(user => user.Login == login, cancellationToken))
        {
            return Conflict(new { message = "A user with this login already exists." });
        }

        var user = new User
        {
            Login = login,
            Name = command.Name.Trim(),
            IsManager = command.IsManager,
            PasswordHash = passwordHasher.Hash(command.Password)
        };

        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = user.Id }, UserResponse.FromEntity(user));
    }
}
