using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ServiceApp.Api.Infrastructure.Persistence;

public static class LegacyDatabaseMigration
{
    private const string ForeignKey = "CONSTRAINT \"FK_Reports_ServiceRequests_ServiceRequestId\" FOREIGN KEY (\"ServiceRequestId\") REFERENCES \"ServiceRequests\" (\"Id\")";

    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length != 2 || args[1] != "--backup-confirmed")
        {
            Console.Error.WriteLine("Back up and verify the database first; then pass --backup-confirmed.");
            return 1;
        }
        try
        {
            var builder = WebApplication.CreateBuilder(Array.Empty<string>());
            var settings = new SqliteConnectionStringBuilder(builder.Configuration.GetConnectionString("ServiceApp") ?? "Data Source=serviceapp.api.db");
            if (settings.Mode == SqliteOpenMode.Memory || string.IsNullOrWhiteSpace(settings.DataSource) || settings.DataSource == ":memory:")
                throw new InvalidOperationException("A pre-existing SQLite file is required.");
            settings.Mode = SqliteOpenMode.ReadWrite;
            settings.ForeignKeys = true;
            settings.Pooling = false;
            await using var connection = new SqliteConnection(settings.ToString());
            await connection.OpenAsync();
            using var transaction = connection.BeginTransaction(deferred: false);
            var expected = await CreateExpectedSchemaAsync();
            var tables = new Dictionary<string, string>(StringComparer.Ordinal);
            var indexes = new List<string>();
            using (var cmd = connection.CreateCommand())
            {
                cmd.Transaction = transaction;
                cmd.CommandText = "SELECT type,name,tbl_name,sql FROM sqlite_master WHERE lower(substr(name,1,7)) <> 'sqlite_'";
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var type = reader.GetString(0);
                    var name = reader.GetString(1);
                    var table = reader.GetString(2);
                    if (type == "table" && !reader.IsDBNull(3)) tables.Add(name, reader.GetString(3));
                    else if (type == "index" && table == "Reports" && !reader.IsDBNull(3)) indexes.Add(reader.GetString(3));
                    else if (type != "index" || !expected.ContainsKey(table)) throw new InvalidOperationException("Unsupported schema object.");
                }
            }
            if (tables.Count != expected.Count || expected.Any(pair => !tables.TryGetValue(pair.Key, out var sql) || Normalize(pair.Key == "Reports" ? RemoveForeignKey(sql) : sql) != Normalize(pair.Key == "Reports" ? RemoveForeignKey(pair.Value) : pair.Value)))
                throw new InvalidOperationException("Unsupported database schema.");

            var fkCount = Convert.ToInt64(await ScalarAsync(connection, transaction, "SELECT count(*) FROM pragma_foreign_key_list('Reports')"));
            await ValidateRequiredIndexesAsync(connection, transaction, fkCount == 0);
            var correctFk = Convert.ToInt64(await ScalarAsync(connection, transaction, "SELECT count(*) FROM pragma_foreign_key_list('Reports') WHERE \"table\"='ServiceRequests' AND \"from\"='ServiceRequestId' AND \"to\"='Id' AND on_update='NO ACTION' AND on_delete='NO ACTION'"));
            if (fkCount != 0 && (fkCount != 1 || correctFk != 1)) throw new InvalidOperationException("Unsupported foreign key.");
            if (Convert.ToInt64(await ScalarAsync(connection, transaction, "SELECT count(*) FROM Reports r LEFT JOIN ServiceRequests s ON s.Id=r.ServiceRequestId WHERE r.ServiceRequestId IS NOT NULL AND s.Id IS NULL")) != 0)
                throw new InvalidOperationException("Orphan reports exist; resolve them explicitly before migration.");
            if (Convert.ToInt64(await ScalarAsync(connection, transaction, "SELECT count(*) FROM pragma_foreign_key_check")) != 0)
                throw new InvalidOperationException("Foreign-key violations exist.");
            if (fkCount == 0)
            {
                var sequence = await ScalarAsync(connection, transaction, "SELECT seq FROM sqlite_sequence WHERE name='Reports'");
                var ddl = tables["Reports"];
                var openParen = ddl.IndexOf('(');
                var closeParen = ddl.LastIndexOf(')');
                var create = "CREATE TABLE \"__ReportsUpgrade\" " + ddl[openParen..closeParen] + ", " + ForeignKey + ")";
                await ExecuteAsync(connection, transaction, create);
                await ExecuteAsync(connection, transaction, "INSERT INTO __ReportsUpgrade SELECT * FROM Reports; DROP TABLE Reports; ALTER TABLE __ReportsUpgrade RENAME TO Reports;");
                foreach (var index in indexes) await ExecuteAsync(connection, transaction, index);
                await ExecuteAsync(connection, transaction, "CREATE INDEX IF NOT EXISTS \"IX_Reports_ServiceRequestId\" ON \"Reports\" (\"ServiceRequestId\")");
                if (sequence is not null && sequence is not DBNull)
                {
                    using var cmd = connection.CreateCommand();
                    cmd.Transaction = transaction;
                    cmd.CommandText = "UPDATE sqlite_sequence SET seq=$seq WHERE name='Reports'; INSERT INTO sqlite_sequence(name,seq) SELECT 'Reports',$seq WHERE NOT EXISTS (SELECT 1 FROM sqlite_sequence WHERE name='Reports')";
                    cmd.Parameters.AddWithValue("$seq", sequence);
                    await cmd.ExecuteNonQueryAsync();
                }
                if (Convert.ToInt64(await ScalarAsync(connection, transaction, "SELECT count(*) FROM pragma_foreign_key_list('Reports') WHERE \"table\"='ServiceRequests' AND \"from\"='ServiceRequestId' AND \"to\"='Id' AND on_delete='NO ACTION'")) != 1 || Convert.ToInt64(await ScalarAsync(connection, transaction, "SELECT count(*) FROM pragma_foreign_key_check")) != 0)
                    throw new InvalidOperationException("Foreign-key verification failed.");
            }
            transaction.Commit();
            Console.WriteLine(fkCount == 0 ? "Legacy database upgraded." : "Database is already current; no changes made.");
            return 0;
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException or ArgumentException)
        {
            Console.Error.WriteLine("Migration refused or failed. No migration was committed. " + (ex is InvalidOperationException ? ex.Message : "Check the file, schema and writer availability."));
            return 1;
        }
    }

    private static string Normalize(string sql)
    {
        var result = new System.Text.StringBuilder();
        for (var i = 0; i < sql.Length; i++)
        {
            var c = sql[i];
            if (IsSqliteWhitespace(c))
            {
                var previous = i > 0 ? sql[i - 1] : '\0';
                while (i + 1 < sql.Length && IsSqliteWhitespace(sql[i + 1])) i++;
                var next = i + 1 < sql.Length ? sql[i + 1] : '\0';
                if (IsWord(previous) && IsWord(next)) result.Append(' ');
                continue;
            }
            if (i + 1 < sql.Length && ((c == '-' && sql[i + 1] == '-') || (c == '/' && sql[i + 1] == '*')))
                throw new InvalidOperationException("Unsupported SQL comment in schema.");
            result.Append(c);
            if (c is not ('\'' or '"' or '`' or '[')) continue;
            var end = c == '[' ? ']' : c;
            var closed = false;
            while (++i < sql.Length)
            {
                result.Append(sql[i]);
                if (sql[i] != end) continue;
                if (c != '[' && i + 1 < sql.Length && sql[i + 1] == end)
                {
                    result.Append(sql[++i]);
                    continue;
                }
                closed = true;
                break;
            }
            if (!closed) throw new InvalidOperationException("Unterminated SQL quote in schema.");
        }
        return result.ToString().TrimEnd(';');
    }

    private static bool IsSqliteWhitespace(char c) => c is ' ' or '\t' or '\n' or '\r' or '\f';
    private static bool IsWord(char c) => char.IsLetterOrDigit(c) || c is '_' or '$';
    private static string RemoveForeignKey(string sql) => Regex.Replace(sql, @",\s*CONSTRAINT\s+""FK_Reports_ServiceRequests_ServiceRequestId""\s+FOREIGN\s+KEY\s*\(""ServiceRequestId""\)\s+REFERENCES\s+""ServiceRequests""\s*\(""Id""\)(?:\s+ON\s+DELETE\s+NO\s+ACTION)?", "", RegexOptions.IgnoreCase);

    internal static async Task ValidateCurrentSchemaAsync(SqliteConnection connection)
    {
        var expected = await CreateExpectedSchemaAsync();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT name,sql FROM sqlite_master WHERE type='table' AND lower(substr(name,1,7)) <> 'sqlite_'";
        using var reader = await cmd.ExecuteReaderAsync();
        var actual = new Dictionary<string, string>(StringComparer.Ordinal);
        while (await reader.ReadAsync()) actual.Add(reader.GetString(0), reader.GetString(1));
        if (actual.Count != expected.Count || expected.Any(pair => !actual.TryGetValue(pair.Key, out var sql) || Normalize(sql) != Normalize(pair.Value)))
            throw new InvalidOperationException("Unsupported database schema; see migrate-legacy-db instructions.");
        await reader.DisposeAsync();
        await ValidateRequiredIndexesAsync(connection, null, false);
    }

    private static async Task ValidateRequiredIndexesAsync(SqliteConnection connection, SqliteTransaction? transaction, bool legacy)
    {
        await using var db = new ServiceAppDbContext(new DbContextOptionsBuilder<ServiceAppDbContext>().UseSqlite("Data Source=:memory:").Options);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        using var expected = db.Database.GetDbConnection().CreateCommand();
        expected.CommandText = "SELECT name,tbl_name,sql FROM sqlite_master WHERE type='index' AND sql IS NOT NULL";
        using var reader = await expected.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var name = reader.GetString(0);
            using var actual = connection.CreateCommand();
            actual.Transaction = transaction;
            actual.CommandText = "SELECT tbl_name,sql FROM sqlite_master WHERE name=$name COLLATE NOCASE";
            actual.Parameters.AddWithValue("$name", name);
            using var index = await actual.ExecuteReaderAsync();
            if (!await index.ReadAsync())
            {
                if (legacy && name == "IX_Reports_ServiceRequestId") continue;
                throw new InvalidOperationException("Required index is missing; see migrate-legacy-db instructions.");
            }
            if (index.IsDBNull(1) || index.GetString(0) != reader.GetString(1) || Normalize(index.GetString(1)) != Normalize(reader.GetString(2)))
                throw new InvalidOperationException("Required index is incorrectly defined; see migrate-legacy-db instructions.");
        }
    }

    private static async Task<Dictionary<string, string>> CreateExpectedSchemaAsync()
    {
        await using var db = new ServiceAppDbContext(new DbContextOptionsBuilder<ServiceAppDbContext>().UseSqlite("Data Source=:memory:").Options);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        using var cmd = db.Database.GetDbConnection().CreateCommand();
        cmd.CommandText = "SELECT name,sql FROM sqlite_master WHERE type='table' AND lower(substr(name,1,7)) <> 'sqlite_'";
        using var reader = await cmd.ExecuteReaderAsync();
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        while (await reader.ReadAsync()) result.Add(reader.GetString(0), reader.GetString(1));
        return result;
    }
    private static async Task<object?> ScalarAsync(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        using var cmd = connection.CreateCommand(); cmd.Transaction = transaction; cmd.CommandText = sql;
        return await cmd.ExecuteScalarAsync();
    }
    private static async Task ExecuteAsync(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        using var cmd = connection.CreateCommand(); cmd.Transaction = transaction; cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }
}
