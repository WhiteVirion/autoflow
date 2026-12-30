# AutoFlow

[Русский](README.md) · **English**

Customers submit vehicle service requests. Managers sign in to update statuses and prepare service reports.

`ASP.NET Core 8` · `EF Core` · `SQLite` · `React` · `TypeScript` · `xUnit`

## Run locally

Install .NET 8 SDK and Node.js 22.12+ with npm. The example uses Python 3 to generate a JWT signing key. You can supply your own random secret of at least 32 characters. Run the blocks in separate PowerShell terminals at the repository root.

~~~powershell
$env:Jwt__SigningKey = (python -c "import secrets; print(secrets.token_hex(32))")
dotnet run --project ServiceApp.Api --launch-profile http
~~~

~~~powershell
cd ServiceApp.Web
npm ci
npm run dev
~~~

Open the [web app](http://localhost:5173) or [Swagger](http://localhost:5234/swagger). Vite proxies `/api` to port 5234. The API creates SQLite storage on first launch.

## Walkthrough

1. Submit a request with fictional details. Request listings are public. Keep this demo local.
2. Stop the API, [bootstrap the first manager](ServiceApp.Api/README.md#first-manager-bootstrap) and restart the API.
3. Sign in, update the request and open reports.

## Checks

Run `dotnet test ServiceApp.Api.sln` at the root, then `npm test` and `npm run build` inside `ServiceApp.Web`.

[API and migrations](ServiceApp.Api/README.md) · [Client setup](ServiceApp.Web/README.md)
