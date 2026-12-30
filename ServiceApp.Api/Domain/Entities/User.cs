namespace ServiceApp.Api.Domain.Entities;

public sealed class User
{
    public int Id { get; set; }
    public string Login { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsManager { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
}
