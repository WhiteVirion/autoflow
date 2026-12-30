using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ServiceApp.Api.Contracts.Reports;
using ServiceApp.Api.Controllers;
using ServiceApp.Api.Domain.Entities;
using ServiceApp.Api.Infrastructure.Persistence;
using Xunit;

namespace ServiceApp.Api.Tests;

public sealed class ReferentialIntegrityTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Constraint_race_returns_client_error(bool creatingReport)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        var interceptor = new RaceInterceptor();
        var options = new DbContextOptionsBuilder<ServiceAppDbContext>().UseSqlite(connection).AddInterceptors(interceptor).Options;
        await using var db = new ServiceAppDbContext(options);
        await db.Database.EnsureCreatedAsync();
        db.ServiceRequests.Add(new ServiceRequest { ClientName = "Client", ProblemDescription = "Repair", Vehicle = "Car" });
        await db.SaveChangesAsync();
        interceptor.Sql = creatingReport
            ? "DELETE FROM ServiceRequests WHERE Id=1"
            : "INSERT INTO Reports (EmployeeName, Services, ReportDate, ServiceRequestId) VALUES ('employee','service','2026-01-01',1)";
        if (creatingReport)
        {
            var result = await new ReportsController(db).Create(new CreateReportRequest("employee", "service", null, 1), CancellationToken.None);
            Assert.IsType<BadRequestObjectResult>(result.Result);
        }
        else
        {
            var result = await new ServiceRequestsController(db).Delete(1, CancellationToken.None);
            Assert.IsType<ConflictObjectResult>(result);
        }
    }

    private sealed class RaceInterceptor : SaveChangesInterceptor
    {
        public string? Sql { get; set; }
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Sql is not null)
            {
                using var command = eventData.Context!.Database.GetDbConnection().CreateCommand();
                command.CommandText = Sql;
                Sql = null;
                command.ExecuteNonQuery();
            }
            return ValueTask.FromResult(result);
        }
    }

    [Fact]
    public async Task Startup_refuses_legacy_schema_without_modifying_report_data()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        await using var provider = new ServiceCollection()
            .AddDbContext<ServiceAppDbContext>(options => options.UseSqlite(connection))
            .BuildServiceProvider();
        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ServiceAppDbContext>();
            await db.Database.EnsureCreatedAsync();
            await db.Database.ExecuteSqlRawAsync("DROP TABLE Reports");
            await db.Database.ExecuteSqlRawAsync("CREATE TABLE Reports (Id INTEGER PRIMARY KEY, ServiceRequestId INTEGER)");
            await db.Database.ExecuteSqlRawAsync("INSERT INTO Reports VALUES (1, 999)");
        }
        var initializer = new DatabaseInitializer(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<DatabaseInitializer>.Instance);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => initializer.StartAsync(CancellationToken.None));
        Assert.Contains("migrate-legacy-db", error.Message);
        var command = connection.CreateCommand();
        command.CommandText = "SELECT ServiceRequestId FROM Reports WHERE Id=1";
        Assert.Equal(999L, (long)(await command.ExecuteScalarAsync())!);
    }

    [Theory]
    [InlineData("missing-index")]
    [InlineData("missing-table")]
    [InlineData("composite-fk")]
    public async Task Startup_rejects_incomplete_or_composite_schema(string kind)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ServiceAppDbContext>().UseSqlite(connection).Options;
        await using var db = new ServiceAppDbContext(options);
        await db.Database.EnsureCreatedAsync();
        if (kind == "missing-index") await db.Database.ExecuteSqlRawAsync("DROP INDEX IX_Users_Login");
        if (kind == "missing-table") await db.Database.ExecuteSqlRawAsync("DROP TABLE Users");
        if (kind == "composite-fk") await db.Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX IX_pair ON ServiceRequests(Id,ClientName); DROP TABLE Reports; CREATE TABLE Reports (Id INTEGER PRIMARY KEY, ServiceRequestId INTEGER, Other TEXT, FOREIGN KEY (ServiceRequestId, Other) REFERENCES ServiceRequests(Id, ClientName))");
        await Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseInitializer.VerifyIntegrityAsync(db));
    }

    [Fact]
    public async Task Fresh_database_rejects_orphan_reports_at_sqlite_boundary()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ServiceAppDbContext>().UseSqlite(connection).Options;
        await using var db = new ServiceAppDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO Reports (EmployeeName, Services, ReportDate, ServiceRequestId) VALUES ('employee', 'service', '2026-01-01', 12345)";
        var error = await Assert.ThrowsAsync<SqliteException>(() => command.ExecuteNonQueryAsync());
        Assert.Equal(787, error.SqliteExtendedErrorCode);
    }
}
