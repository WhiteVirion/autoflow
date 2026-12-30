using System.Diagnostics;
using Microsoft.Data.Sqlite;
using Xunit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc;
using ServiceApp.Api.Application.Security;
using ServiceApp.Api.Contracts.Auth;
using ServiceApp.Api.Controllers;
using ServiceApp.Api.Infrastructure.Persistence;
using ServiceApp.Api.Tests.Infrastructure;

namespace ServiceApp.Api.Tests;

public sealed class BootstrapTests
{
    [Fact]
    public async Task Existing_empty_database_is_not_initialized_by_bootstrap()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        try
        {
            await using (var connection = new SqliteConnection($"Data Source={path};Pooling=False"))
            {
                await connection.OpenAsync();
                var command = connection.CreateCommand();
                command.CommandText = "PRAGMA user_version=1";
                await command.ExecuteNonQueryAsync();
            }
            var before = await File.ReadAllBytesAsync(path);
            var result = await RunAsync(path, "first", "First", "password123");
            Assert.NotEqual(0, result.Code);
            Assert.Equal(before, await File.ReadAllBytesAsync(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task Bootstrap_refuses_legacy_schema_without_adding_users()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        try
        {
            await using (var connection = new SqliteConnection($"Data Source={path};Pooling=False"))
            {
                await connection.OpenAsync();
                var command = connection.CreateCommand();
                command.CommandText = "CREATE TABLE Reports (Id INTEGER PRIMARY KEY, ServiceRequestId INTEGER); INSERT INTO Reports VALUES (1, 999)";
                await command.ExecuteNonQueryAsync();
            }
            var (code, output) = await RunAsync(path, "first", "First", "password123");
            Assert.NotEqual(0, code);
            Assert.Contains("integrity schema", output, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("migrate-legacy-db", output);
            await using var check = new SqliteConnection($"Data Source={path};Pooling=False");
            await check.OpenAsync();
            var verify = check.CreateCommand();
            verify.CommandText = "SELECT ServiceRequestId FROM Reports WHERE Id=1";
            Assert.Equal(999L, (long)(await verify.ExecuteScalarAsync())!);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task Command_creates_first_manager_with_hashed_password()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        var password = Guid.NewGuid().ToString("N");
        try
        {
            var (code, output) = await RunAsync(path, "first-manager", "First Manager", password);
            Assert.True(code == 0, output);
            await using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
            await connection.OpenAsync();
            var command = connection.CreateCommand();
            command.CommandText = "SELECT Login, IsManager, PasswordHash FROM Users";
            await using var reader = await command.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("first-manager", reader.GetString(0));
            Assert.Equal(1L, reader.GetInt64(1));
            Assert.NotEqual(password, reader.GetString(2));
            Assert.False(await reader.ReadAsync());
            Assert.DoesNotContain(password, output);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task Existing_manager_refuses_second_bootstrap_and_preserves_account()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        try
        {
            Assert.Equal(0, (await RunAsync(path, "first", "First", Guid.NewGuid().ToString("N"))).Code);
            var (code, output) = await RunAsync(path, "second", "Second", Guid.NewGuid().ToString("N"));
            Assert.NotEqual(0, code);
            Assert.Contains("manager already exists", output);
            await using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
            await connection.OpenAsync();
            var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM Users";
            Assert.Equal(1L, (long)(await command.ExecuteScalarAsync())!);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("ab", "Name", "12345678")]
    [InlineData("   ", "Name", "12345678")]
    [InlineData("valid", "  ", "12345678")]
    [InlineData("valid", "Name", "short")]
    [InlineData("valid", "Name", "        ")]
    public async Task Invalid_input_is_rejected_before_database_creation(string login, string name, string password)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        try
        {
            var (code, output) = await RunAsync(path, login, name, password);
            Assert.NotEqual(0, code);
            Assert.Contains("Invalid bootstrap input", output);
            Assert.False(File.Exists(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task Competing_bootstraps_cannot_create_two_managers()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        try
        {
            var options = new DbContextOptionsBuilder<ServiceAppDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options;
            await using (var db = new ServiceAppDbContext(options)) { await db.Database.EnsureCreatedAsync(); }
            var results = await Task.WhenAll(
                RunAsync(path, "first", "First", Guid.NewGuid().ToString("N")),
                RunAsync(path, "second", "Second", Guid.NewGuid().ToString("N")));
            Assert.Single(results, result => result.Code == 0);
            await using var check = new ServiceAppDbContext(options);
            Assert.Equal(1, await check.Users.CountAsync(user => user.IsManager));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task Bootstrapped_manager_can_log_in()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        var password = Guid.NewGuid().ToString("N");
        try
        {
            Assert.Equal(0, (await RunAsync(path, "first-manager", "First", password)).Code);
            var options = new DbContextOptionsBuilder<ServiceAppDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options;
            await using var db = new ServiceAppDbContext(options);
            using var factory = new ApiFactory();
            using var scope = factory.Services.CreateScope();
            var controller = new AuthController(db, new Pbkdf2PasswordHasher(), scope.ServiceProvider.GetRequiredService<IJwtTokenService>());
            var result = await controller.Login(new LoginRequest("first-manager", password), CancellationToken.None);
            Assert.IsType<OkObjectResult>(result.Result);
        }
        finally { File.Delete(path); }
    }

    private static async Task<(int Code, string Output)> RunAsync(string path, string login, string name, string password)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(typeof(Program).Assembly.Location);
        start.ArgumentList.Add("bootstrap-manager");
        start.Environment["ConnectionStrings__ServiceApp"] = $"Data Source={path};Pooling=False";
        start.Environment["SERVICEAPP_BOOTSTRAP_LOGIN"] = login;
        start.Environment["SERVICEAPP_BOOTSTRAP_NAME"] = name;
        start.Environment["SERVICEAPP_BOOTSTRAP_PASSWORD"] = password;
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { process.Kill(true); throw; }
        return (process.ExitCode, await stdout + await stderr);
    }
}
