using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ServiceApp.Api.Application.Security;
using ServiceApp.Api.Domain.Entities;
using ServiceApp.Api.Infrastructure.Persistence;
using ServiceApp.Api.Tests.Infrastructure;

namespace ServiceApp.Api.Tests;

public sealed class AuthenticationTests : IClassFixture<ApiFactory>
{
    private const string Password = "Correct horse battery staple";
    private readonly ApiFactory _factory;

    public AuthenticationTests(ApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Valid_login_returns_bearer_token_and_safe_user_data()
    {
        var login = "manager-" + Guid.NewGuid().ToString("N");
        await SeedUserAsync(login, isManager: true);
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new { login, password = Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Bearer", body.GetProperty("tokenType").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("accessToken").GetString()));
        Assert.Equal(login, body.GetProperty("user").GetProperty("login").GetString());
        Assert.True(body.GetProperty("user").GetProperty("isManager").GetBoolean());
        Assert.False(body.TryGetProperty("password", out _));
        Assert.False(body.TryGetProperty("passwordHash", out _));
        Assert.False(body.GetProperty("user").TryGetProperty("password", out _));
        Assert.False(body.GetProperty("user").TryGetProperty("passwordHash", out _));
    }

    [Fact]
    public async Task Unknown_login_returns_unauthorized()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            login = "missing-" + Guid.NewGuid().ToString("N"),
            password = Password
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_returns_unauthorized()
    {
        var login = "worker-" + Guid.NewGuid().ToString("N");
        await SeedUserAsync(login, isManager: false);
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            login,
            password = "wrong password"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Manager_only_user_endpoint_requires_manager_bearer_token()
    {
        var workerLogin = "worker-" + Guid.NewGuid().ToString("N");
        var managerLogin = "manager-" + Guid.NewGuid().ToString("N");
        await SeedUserAsync(workerLogin, isManager: false);
        await SeedUserAsync(managerLogin, isManager: true);

        using var anonymousClient = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymousClient.GetAsync("/api/users")).StatusCode);

        using var workerClient = _factory.CreateClient();
        workerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", await LoginAndGetTokenAsync(workerClient, workerLogin));
        Assert.Equal(HttpStatusCode.Forbidden, (await workerClient.GetAsync("/api/users")).StatusCode);

        using var managerClient = _factory.CreateClient();
        managerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", await LoginAndGetTokenAsync(managerClient, managerLogin));
        Assert.Equal(HttpStatusCode.OK, (await managerClient.GetAsync("/api/users")).StatusCode);
    }

    private async Task<string> LoginAndGetTokenAsync(HttpClient client, string login)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { login, password = Password });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("accessToken").GetString()!;
    }

    private async Task SeedUserAsync(string login, bool isManager)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ServiceAppDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        db.Users.Add(new User
        {
            Login = login,
            Name = isManager ? "Manager" : "Worker",
            IsManager = isManager,
            PasswordHash = passwordHasher.Hash(Password)
        });
        await db.SaveChangesAsync();
    }
}
