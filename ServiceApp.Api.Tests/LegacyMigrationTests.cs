using System.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ServiceApp.Api.Infrastructure.Persistence;
using Xunit;

namespace ServiceApp.Api.Tests;

public sealed class LegacyMigrationTests
{
    private static async Task<(int Code, string Output)> RunAsync(string path, bool confirmBackup = true)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(typeof(Program).Assembly.Location);
        start.ArgumentList.Add("migrate-legacy-db");
        if (confirmBackup) start.ArgumentList.Add("--backup-confirmed");
        start.Environment["ConnectionStrings__ServiceApp"] = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString();
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await stdout + await stderr);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Nonbreaking_space_in_column_type_is_refused(bool startup)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        try
        {
            var options = new DbContextOptionsBuilder<ServiceAppDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options;
            await using (var db = new ServiceAppDbContext(options))
            {
                await db.Database.EnsureCreatedAsync();
                var foreignKey = startup ? ", CONSTRAINT \"FK_Reports_ServiceRequests_ServiceRequestId\" FOREIGN KEY (\"ServiceRequestId\") REFERENCES \"ServiceRequests\" (\"Id\")" : "";
                await db.Database.ExecuteSqlRawAsync("DROP TABLE Reports; CREATE TABLE \"Reports\" (\"Id\" INTEGER NOT NULL CONSTRAINT \"PK_Reports\" PRIMARY KEY AUTOINCREMENT, \"EmployeeName\" TEXT\u00a0NOT NULL, \"Services\" TEXT NOT NULL, \"ReportDate\" TEXT NOT NULL, \"ServiceRequestId\" INTEGER NULL" + foreignKey + ");" + (startup ? " CREATE INDEX \"IX_Reports_ServiceRequestId\" ON \"Reports\" (\"ServiceRequestId\");" : ""));
                await db.Database.ExecuteSqlRawAsync("INSERT INTO Reports (EmployeeName, Services, ReportDate) VALUES (NULL, 's', '2026-01-01')");
                await using var command = db.Database.GetDbConnection().CreateCommand();
                await db.Database.OpenConnectionAsync();
                command.CommandText = "SELECT \"notnull\" FROM pragma_table_info('Reports') WHERE name='EmployeeName'";
                Assert.Equal(0L, (long)(await command.ExecuteScalarAsync())!);
            }
            var before = await File.ReadAllBytesAsync(path);
            if (startup)
            {
                using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                {
                    builder.UseSetting("ConnectionStrings:ServiceApp", $"Data Source={path};Pooling=False");
                    builder.UseSetting("Jwt:Issuer", "test");
                    builder.UseSetting("Jwt:Audience", "test");
                    builder.UseSetting("Jwt:SigningKey", "test-signing-key-that-is-at-least-32-bytes-long");
                    builder.UseSetting("Jwt:ExpirationMinutes", "60");
                });
                var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
                Assert.Contains("Unsupported database schema", error.Message);
            }
            else
            {
                var result = await RunAsync(path);
                Assert.NotEqual(0, result.Code);
                Assert.Contains("Unsupported database schema", result.Output);
            }
            Assert.Equal(before, await File.ReadAllBytesAsync(path));
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Renamed_login_with_embedded_space_is_refused(bool startup)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        try
        {
            var options = new DbContextOptionsBuilder<ServiceAppDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options;
            await using (var db = new ServiceAppDbContext(options))
            {
                await db.Database.EnsureCreatedAsync();
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE Users RENAME COLUMN Login TO \"Lo gin\"");
            }
            var before = await File.ReadAllBytesAsync(path);
            if (startup)
            {
                using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                {
                    builder.UseSetting("ConnectionStrings:ServiceApp", $"Data Source={path};Pooling=False");
                    builder.UseSetting("Jwt:Issuer", "test");
                    builder.UseSetting("Jwt:Audience", "test");
                    builder.UseSetting("Jwt:SigningKey", "test-signing-key-that-is-at-least-32-bytes-long");
                    builder.UseSetting("Jwt:ExpirationMinutes", "60");
                });
                var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
                Assert.Contains("Unsupported database schema", error.Message);
            }
            else
            {
                var result = await RunAsync(path);
                Assert.NotEqual(0, result.Code);
                Assert.Contains("Unsupported database schema", result.Output);
            }
            Assert.Equal(before, await File.ReadAllBytesAsync(path));
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("SELECT \"Lo gin\"", "SELECT \"Login\"")]
    [InlineData("SELECT 'a b'", "SELECT 'ab'")]
    [InlineData("SELECT `Lo gin`", "SELECT `Login`")]
    [InlineData("SELECT [Lo gin]", "SELECT [Login]")]
    [InlineData("SELECT \"a\"\" b\"", "SELECT \"a\"\"b\"")]
    [InlineData("SELECT 'a'' b'", "SELECT 'a''b'")]
    [InlineData("SELECT `a`` b`", "SELECT `a``b`")]
    public void Normalization_preserves_quoted_whitespace(string first, string second)
    {
        var normalize = typeof(LegacyDatabaseMigration).GetMethod("Normalize", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        Assert.NotEqual(normalize.Invoke(null, [first]), normalize.Invoke(null, [second]));
    }

    [Theory]
    [InlineData("SELECT 'unterminated")]
    [InlineData("SELECT \"unterminated")]
    [InlineData("SELECT `unterminated")]
    [InlineData("SELECT [unterminated")]
    [InlineData("SELECT /* comment */ 1")]
    [InlineData("SELECT -- comment\n1")]
    public void Normalization_refuses_malformed_quotes_and_comments(string sql)
    {
        var normalize = typeof(LegacyDatabaseMigration).GetMethod("Normalize", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var error = Assert.Throws<System.Reflection.TargetInvocationException>(() => normalize.Invoke(null, [sql]));
        Assert.IsType<InvalidOperationException>(error.InnerException);
    }

    [Fact]
    public async Task Backup_confirmation_is_required()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        try
        {
            var options = new DbContextOptionsBuilder<ServiceAppDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options;
            await using (var db = new ServiceAppDbContext(options)) await db.Database.EnsureCreatedAsync();
            var before = await File.ReadAllBytesAsync(path);
            var result = await RunAsync(path, confirmBackup: false);
            Assert.NotEqual(0, result.Code);
            Assert.Contains("backup", result.Output, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(before, await File.ReadAllBytesAsync(path));
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("orphan")]
    [InlineData("unknown")]
    [InlineData("extra-table")]
    [InlineData("sqliteX-child")]
    [InlineData("sqliteX-trigger")]
    [InlineData("missing-login-index")]
    [InlineData("wrong-login-index")]
    [InlineData("report-index-collision")]
    public async Task Refused_databases_retain_schema_and_data(string kind)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        try
        {
            var options = new DbContextOptionsBuilder<ServiceAppDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options;
            await using (var db = new ServiceAppDbContext(options))
            {
                await db.Database.EnsureCreatedAsync();
                await db.Database.ExecuteSqlRawAsync("DROP TABLE Reports; CREATE TABLE \"Reports\" (\"Id\" INTEGER NOT NULL CONSTRAINT \"PK_Reports\" PRIMARY KEY AUTOINCREMENT, \"EmployeeName\" TEXT NOT NULL, \"Services\" TEXT NOT NULL, \"ReportDate\" TEXT NOT NULL, \"ServiceRequestId\" INTEGER NULL); INSERT INTO Reports VALUES (42,'e','s','2026-01-01',NULL)");
                if (kind == "orphan") await db.Database.ExecuteSqlRawAsync("UPDATE Reports SET ServiceRequestId=999");
                if (kind == "unknown") await db.Database.ExecuteSqlRawAsync("ALTER TABLE Reports ADD COLUMN Extra TEXT");
                if (kind == "extra-table") await db.Database.ExecuteSqlRawAsync("CREATE TABLE Extra (Id INTEGER)");
                if (kind == "sqliteX-child") await db.Database.ExecuteSqlRawAsync("CREATE TABLE sqliteX_child (Id INTEGER, ReportId INTEGER REFERENCES Reports(Id) ON DELETE CASCADE); INSERT INTO sqliteX_child VALUES (1,42)");
                if (kind == "sqliteX-trigger") await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER sqliteX_guard BEFORE DELETE ON Reports BEGIN SELECT RAISE(ABORT,'guard'); END");
                if (kind == "missing-login-index") await db.Database.ExecuteSqlRawAsync("DROP INDEX IX_Users_Login");
                if (kind == "wrong-login-index") await db.Database.ExecuteSqlRawAsync("DROP INDEX IX_Users_Login; CREATE INDEX IX_Users_Login ON Users(Login)");
                if (kind == "report-index-collision") await db.Database.ExecuteSqlRawAsync("CREATE INDEX IX_Reports_ServiceRequestId ON Users(Login)");
            }
            await using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
            await connection.OpenAsync();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT group_concat(type || ':' || name || ':' || coalesce(sql,''), '|') FROM (SELECT * FROM sqlite_master ORDER BY name)";
            var before = await cmd.ExecuteScalarAsync();
            var result = await RunAsync(path);
            Assert.NotEqual(0, result.Code);
            Assert.Equal(before, await cmd.ExecuteScalarAsync());
            cmd.CommandText = "SELECT count(*) FROM Reports WHERE Id=42 AND EmployeeName='e'";
            Assert.Equal(1L, (long)(await cmd.ExecuteScalarAsync())!);
            if (kind == "sqliteX-child")
            {
                cmd.CommandText = "SELECT count(*) FROM sqliteX_child WHERE Id=1 AND ReportId=42";
                Assert.Equal(1L, (long)(await cmd.ExecuteScalarAsync())!);
            }
            cmd.CommandText = "SELECT count(*) FROM pragma_foreign_key_list('Reports')";
            Assert.Equal(0L, (long)(await cmd.ExecuteScalarAsync())!);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task Missing_database_is_not_created_and_fresh_database_is_noop()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        try
        {
            Assert.NotEqual(0, (await RunAsync(path)).Code);
            Assert.False(File.Exists(path));
            var options = new DbContextOptionsBuilder<ServiceAppDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options;
            await using (var db = new ServiceAppDbContext(options)) await db.Database.EnsureCreatedAsync();
            var before = await File.ReadAllBytesAsync(path);
            var result = await RunAsync(path);
            Assert.True(result.Code == 0, result.Output);
            Assert.Equal(before, await File.ReadAllBytesAsync(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task Populated_legacy_database_is_upgraded_without_losing_rows_or_indexes()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        try
        {
            var options = new DbContextOptionsBuilder<ServiceAppDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options;
            await using (var db = new ServiceAppDbContext(options))
            {
                await db.Database.EnsureCreatedAsync();
                await db.Database.ExecuteSqlRawAsync("DROP TABLE Reports; CREATE TABLE \"Reports\" (\"Id\" INTEGER NOT NULL CONSTRAINT \"PK_Reports\" PRIMARY KEY AUTOINCREMENT, \"EmployeeName\" TEXT NOT NULL, \"Services\" TEXT NOT NULL, \"ReportDate\" TEXT NOT NULL, \"ServiceRequestId\" INTEGER NULL); CREATE INDEX IX_custom ON Reports(Services); CREATE INDEX sqliteX_guard ON Reports(EmployeeName); INSERT INTO ServiceRequests (Id, ClientName, ProblemDescription, Vehicle, Status, CreatedAt, RequestedAt, IsUrgent) VALUES (10,'c','p','v','New','2026-01-01','2026-01-01',0); INSERT INTO Reports VALUES (42,'e','s','2026-01-01',10); INSERT INTO Reports VALUES (99,'e','s','2026-01-01',NULL); DELETE FROM Reports WHERE Id=99;");
            }
            var results = await Task.WhenAll(RunAsync(path), RunAsync(path));
            Assert.All(results, result => Assert.True(result.Code == 0, result.Output));
            await using var connection = new SqliteConnection($"Data Source={path};Pooling=False;Foreign Keys=True");
            await connection.OpenAsync();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT count(*) FROM Reports WHERE Id=42 AND ServiceRequestId=10 AND EmployeeName='e'";
            Assert.Equal(1L, (long)(await cmd.ExecuteScalarAsync())!);
            cmd.CommandText = "SELECT count(*) FROM pragma_foreign_key_list('Reports') WHERE \"table\"='ServiceRequests' AND \"from\"='ServiceRequestId' AND on_delete='NO ACTION'";
            Assert.Equal(1L, (long)(await cmd.ExecuteScalarAsync())!);
            cmd.CommandText = "SELECT count(*) FROM sqlite_master WHERE type='index' AND name='IX_custom'";
            Assert.Equal(1L, (long)(await cmd.ExecuteScalarAsync())!);
            cmd.CommandText = "SELECT count(*) FROM sqlite_master WHERE type='index' AND name='sqliteX_guard'";
            Assert.Equal(1L, (long)(await cmd.ExecuteScalarAsync())!);
            await using (var db = new ServiceAppDbContext(options)) await DatabaseInitializer.VerifyIntegrityAsync(db);
            cmd.CommandText = "SELECT seq FROM sqlite_sequence WHERE name='Reports'";
            Assert.Equal(99L, (long)(await cmd.ExecuteScalarAsync())!);
            cmd.CommandText = "INSERT INTO Reports (EmployeeName,Services,ReportDate,ServiceRequestId) VALUES ('e','s','2026-01-01',12345)";
            await Assert.ThrowsAsync<SqliteException>(() => cmd.ExecuteNonQueryAsync());
            Assert.Equal(0, (await RunAsync(path)).Code);
        }
        finally { File.Delete(path); }
    }
}
