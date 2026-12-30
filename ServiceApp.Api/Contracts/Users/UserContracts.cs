using System.ComponentModel.DataAnnotations;
using ServiceApp.Api.Domain.Entities;

namespace ServiceApp.Api.Contracts.Users;

public sealed record CreateUserRequest(
    [param: Required, StringLength(100, MinimumLength = 3)] string Login,
    [param: Required, StringLength(200)] string Name,
    [param: Required, StringLength(200, MinimumLength = 8)] string Password,
    bool IsManager);

public sealed record UserResponse(int Id, string Login, string Name, bool IsManager)
{
    public static UserResponse FromEntity(User user) => new(user.Id, user.Login, user.Name, user.IsManager);
}
