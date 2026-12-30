using System.ComponentModel.DataAnnotations;

namespace ServiceApp.Api.Application.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public const string ManagerRole = "Manager";
    public const string UserRole = "User";

    [Required]
    public string Issuer { get; set; } = string.Empty;

    [Required]
    public string Audience { get; set; } = string.Empty;

    [Required, MinLength(32)]
    public string SigningKey { get; set; } = string.Empty;

    [Range(1, 1440)]
    public int ExpirationMinutes { get; set; }
}
