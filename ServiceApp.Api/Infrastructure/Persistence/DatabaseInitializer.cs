using Microsoft.EntityFrameworkCore;

namespace ServiceApp.Api.Infrastructure.Persistence;

public sealed class DatabaseInitializer(IServiceScopeFactory scopeFactory, ILogger<DatabaseInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ServiceAppDbContext>();
        await EnsureFreshOrVerifyAsync(db, cancellationToken);
        logger.LogInformation("ServiceApp SQLite database is ready");
    }

    public static async Task EnsureFreshOrVerifyAsync(ServiceAppDbContext db, CancellationToken cancellationToken = default)
    {
        var connection = (Microsoft.Data.Sqlite.SqliteConnection)db.Database.GetDbConnection();
        var settings = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connection.ConnectionString);
        var isMemory = settings.Mode == Microsoft.Data.Sqlite.SqliteOpenMode.Memory || settings.DataSource == ":memory:";
        if (isMemory || !File.Exists(settings.DataSource))
            await db.Database.EnsureCreatedAsync(cancellationToken);
        await VerifyIntegrityAsync(db, cancellationToken);
    }

    public static async Task VerifyIntegrityAsync(ServiceAppDbContext db, CancellationToken cancellationToken = default)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await LegacyDatabaseMigration.ValidateCurrentSchemaAsync((Microsoft.Data.Sqlite.SqliteConnection)db.Database.GetDbConnection());
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = "SELECT (SELECT foreign_keys FROM pragma_foreign_keys) = 1 AND (SELECT count(*) FROM pragma_foreign_key_list('Reports')) = 1 AND EXISTS (SELECT 1 FROM pragma_foreign_key_list('Reports') WHERE \"table\" = 'ServiceRequests' AND \"from\" = 'ServiceRequestId' AND \"to\" = 'Id' AND on_update = 'NO ACTION' AND on_delete = 'NO ACTION') AND NOT EXISTS (SELECT 1 FROM pragma_foreign_key_check)";
            if (Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken)) != 1)
            {
                throw new InvalidOperationException("SQLite integrity schema is missing, disabled, or has violations. Stop all writers, verify a backup, then see README and run migrate-legacy-db --backup-confirmed.");
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
