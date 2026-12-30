# ServiceApp ASP.NET Core API

This directory contains a separate ASP.NET Core Web API for the automotive service-station project. The legacy WPF client is outside this repository.

## Stack

- .NET 8 (`net8.0`)
- ASP.NET Core controllers with Swagger/OpenAPI in Development
- Entity Framework Core 8 with a local SQLite database
- PBKDF2-SHA256 password hashing; plaintext passwords are never persisted
- JWT bearer authentication with manager-role authorization
- xUnit integration tests using an isolated in-memory SQLite connection

## Local Development Configuration

The signing key is deliberately not stored in source control. Set `Jwt__SigningKey` to a random value of at least 32 characters before starting the API. The other JWT settings can remain in `appsettings.json` or be overridden with the corresponding environment variables.

PowerShell:

```powershell
$env:Jwt__SigningKey = "replace-with-a-random-local-key-at-least-32-characters"
dotnet run --project ServiceApp.Api/ServiceApp.Api.csproj --environment Development
```

Bash:

```bash
export Jwt__SigningKey='replace-with-a-random-local-key-at-least-32-characters'
dotnet run --project ServiceApp.Api/ServiceApp.Api.csproj --environment Development
```

The supported configuration names are `Jwt__Issuer`, `Jwt__Audience`, `Jwt__SigningKey`, and `Jwt__ExpirationMinutes`. Production must provide all required values through deployment configuration or a secret manager; the application has no production fallback signing key.

## Run

From `coursework`:

```bash
dotnet restore ServiceApp.Api/ServiceApp.Api.csproj
dotnet run --project ServiceApp.Api/ServiceApp.Api.csproj --environment Development
```

The API creates `ServiceApp.Api/serviceapp.api.db` on first start. Fresh SQLite databases use `EnsureCreated` and include a report-to-request foreign key. Existing pre-foreign-key databases are refused at startup and by bootstrap; upgrade them explicitly using the procedure below. Do not delete or recreate an existing database.

Swagger is available at `/swagger` in Development. Health/status is available at `GET /api/status`.

## First manager bootstrap

A fresh database has no manager. Run this **local command**, not an HTTP endpoint, on a trusted machine with the API stopped. Back up an existing database first. It creates a missing database/schema using `EnsureCreated`, but does not initialize an existing empty file; it refuses if *any* manager already exists or the login is already in use, and does not reset or promote existing users. The manager check and insert run in one SQLite write transaction. Stop other writers during provisioning.

From `ServiceApp.Api`, using Bash (including Git Bash on Windows):

```bash
read -r -p 'Manager login: ' SERVICEAPP_BOOTSTRAP_LOGIN
read -r -p 'Manager name: ' SERVICEAPP_BOOTSTRAP_NAME
read -r -s -p 'Manager password: ' SERVICEAPP_BOOTSTRAP_PASSWORD; printf '\n'
export SERVICEAPP_BOOTSTRAP_LOGIN SERVICEAPP_BOOTSTRAP_NAME SERVICEAPP_BOOTSTRAP_PASSWORD
dotnet run --no-launch-profile -- bootstrap-manager
unset SERVICEAPP_BOOTSTRAP_LOGIN SERVICEAPP_BOOTSTRAP_NAME SERVICEAPP_BOOTSTRAP_PASSWORD
```

Set these variables only in a trusted, local process environment; environment variables can be exposed to privileged users, child processes, crash dumps or diagnostics. Do not put values in commands, shell history, files or logs. Clear the variables even if the command fails. No JWT signing key is required for bootstrap. Login and name are trimmed; login must be 3–100 characters, name 1–200, and password must be 8–200 characters and not entirely whitespace (password is not trimmed). The exit code is zero on success and nonzero on refusal/error; messages never include the supplied values.

The command uses `ConnectionStrings:ServiceApp`; by default `Data Source=serviceapp.api.db` is relative to the current working directory. Run it from the API directory, or set `ConnectionStrings__ServiceApp` to the exact intended SQLite connection string before running. The bootstrap does not accept configuration overrides as command-line arguments and does not use a launch profile. If the API uses a launch profile, a non-default environment, or command-line overrides, explicitly set the matching `ASPNETCORE_ENVIRONMENT` and `ConnectionStrings__ServiceApp` for bootstrap. Verify the target path before provisioning; an incorrect path can create a different database. Then start the API with the same database configuration and its normal JWT key.

## Authentication and Authorization

Login is anonymous and returns a bearer access token plus safe user data:

```bash
curl -i -X POST http://localhost:5234/api/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"login":"manager-login","password":"your-password"}'
```

Use the returned `accessToken` for manager-only endpoints:

```bash
curl -i http://localhost:5234/api/users \
  -H "Authorization: Bearer YOUR_ACCESS_TOKEN"

curl -i -X POST http://localhost:5234/api/reports \
  -H 'Content-Type: application/json' \
  -H "Authorization: Bearer YOUR_ACCESS_TOKEN" \
  -d '{"employeeName":"Иван","services":"Замена масла","reportDate":null,"serviceRequestId":null}'
```

`/api/users` and `/api/reports` require a valid token with the `Manager` role. Service-request GET and POST remain public; PUT and DELETE require a manager token. Missing or invalid credentials receive 401; an authenticated non-manager receives 403. Deleting a request with a linked report returns 409 and leaves both records intact in the ordinary sequential case. A fresh database has no manager account: provisioning the first manager is an explicit deployment/bootstrap operation and is not exposed as an anonymous public endpoint.

**Integrity and compatibility:** Fresh databases enforce a nullable `Reports.ServiceRequestId` foreign key with `ON DELETE NO ACTION`; all SQLite writers must enable `PRAGMA foreign_keys=ON` on every connection. API startup and bootstrap refuse a missing/disabled constraint or detected foreign-key violations. A conflicting delete returns 409; a report whose request disappears returns 400.

## Upgrade an existing API SQLite database

1. Stop the API, bootstrap, WPF and **all other database writers and readers**. Identify the exact SQLite file and configuration used by the API; do not guess based on the current directory. This upgrade is for the old **API** `EnsureCreated` schema, not the separate WPF database.
2. Make and verify a restorable backup of the entire database before proceeding. Use SQLite's online backup facility, or checkpoint WAL and close all connections before copying the database file; an ordinary copy of a live database can omit WAL data. Keep the backup separately. The command does not create or verify a backup: the flag below is your explicit confirmation that you did so.
3. From `ServiceApp.Api`, set `ConnectionStrings__ServiceApp` to the exact API SQLite connection string (for example, `Data Source=C:/absolute/path/to/serviceapp.api.db`). Match `ASPNETCORE_ENVIRONMENT` if configuration depends on it. Then run:

   ```bash
   dotnet run --no-launch-profile -- migrate-legacy-db --backup-confirmed
   ```

   No JWT key is required. The command uses the same configuration rules as bootstrap, without launch profile or command-line configuration overrides. A missing database is refused, not created; an already-current database is a no-op. Exit code 0 means upgraded or already current; nonzero means refused or failed. Do not restart writers until you have checked the result.
4. If orphan reports, unsupported tables/schema, disabled or incompatible constraints, or database errors are reported, do not delete rows or force the migration. Investigate and resolve explicitly with the backup available, then retry. The migration uses a single SQLite write transaction and checks foreign keys before commit; failed changes roll back. Report IDs, rows, report indexes and the AUTOINCREMENT sequence are preserved. It rejects views, triggers, additional tables and schema variants it does not recognize. After success start the API against that same file and validate your application. Restore from the verified backup only with all connections stopped if recovery is needed.


## Main endpoints

- `POST /api/auth/login`
- `GET|POST /api/service-requests` and `GET /api/service-requests/{id}` (public)
- `PUT|DELETE /api/service-requests/{id}` (manager only)
- `GET|POST /api/users` and `GET /api/users/{id}` (manager only)
- `GET|POST /api/reports` and `GET /api/reports/{id}` (manager only)

## Test and build

```bash
dotnet test ServiceApp.Api.sln
dotnet format ServiceApp.Api.sln --verify-no-changes
dotnet build ServiceApp.Api.sln --configuration Release
```

The test project supplies an isolated JWT signing key and replaces the file database with an isolated SQLite in-memory database, so tests require no external service.
