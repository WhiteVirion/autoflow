using Microsoft.EntityFrameworkCore;
using ServiceApp.Api.Domain.Entities;
using ServiceApp.Api.Infrastructure.Persistence;

namespace ServiceApp.Api.Application.Security;

public static class ManagerBootstrap
{
    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length != 1)
        {
            Console.Error.WriteLine("Bootstrap takes no additional arguments.");
            return 1;
        }

        var login = Environment.GetEnvironmentVariable("SERVICEAPP_BOOTSTRAP_LOGIN")?.Trim();
        var name = Environment.GetEnvironmentVariable("SERVICEAPP_BOOTSTRAP_NAME")?.Trim();
        var password = Environment.GetEnvironmentVariable("SERVICEAPP_BOOTSTRAP_PASSWORD");
        if (login is null || login.Length is < 3 or > 100 || string.IsNullOrWhiteSpace(name) || name.Length > 200 ||
            string.IsNullOrWhiteSpace(password) || password.Length is < 8 or > 200)
        {
            Console.Error.WriteLine("Invalid bootstrap input. Check login, name and password requirements.");
            return 1;
        }

        try
        {
            var builder = WebApplication.CreateBuilder(Array.Empty<string>());
            var connectionString = builder.Configuration.GetConnectionString("ServiceApp") ?? "Data Source=serviceapp.api.db";
            var options = new DbContextOptionsBuilder<ServiceAppDbContext>().UseSqlite(connectionString).Options;
            await using var db = new ServiceAppDbContext(options);
            try
            {
                await DatabaseInitializer.EnsureFreshOrVerifyAsync(db);
            }
            catch (InvalidOperationException)
            {
                Console.Error.WriteLine("Bootstrap refused: SQLite integrity schema is missing, disabled, or has violations. Stop all writers, verify a backup, then see README and run migrate-legacy-db --backup-confirmed.");
                return 1;
            }
            await using var transaction = await db.Database.BeginTransactionAsync();
            if (await db.Users.AnyAsync(user => user.IsManager))
            {
                Console.Error.WriteLine("Bootstrap refused: a manager already exists.");
                return 1;
            }
            if (await db.Users.AnyAsync(user => user.Login == login))
            {
                Console.Error.WriteLine("Bootstrap refused: login already exists.");
                return 1;
            }
            db.Users.Add(new User { Login = login, Name = name, PasswordHash = new Pbkdf2PasswordHasher().Hash(password), IsManager = true });
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            Console.WriteLine("First manager created.");
            return 0;
        }
        catch (Exception)
        {
            Console.Error.WriteLine("Bootstrap failed; check database configuration and availability.");
            return 1;
        }
    }
}
