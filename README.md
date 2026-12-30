# AutoFlow

**Русский** · [English](README.en.md)

Клиент оставляет заявку на обслуживание автомобиля. Менеджер входит в систему, меняет статус заявки и оформляет отчёт о работе.

`ASP.NET Core 8` · `EF Core` · `SQLite` · `React` · `TypeScript` · `xUnit`

## Запуск в PowerShell

Понадобятся .NET 8 SDK и Node.js 22.12+ с npm. В примере Python 3 генерирует случайный ключ JWT. Можно задать собственный секрет длиной от 32 символов. Выполните блоки в двух терминалах из корня проекта.

~~~powershell
$env:Jwt__SigningKey = (python -c "import secrets; print(secrets.token_hex(32))")
dotnet run --project ServiceApp.Api --launch-profile http
~~~

~~~powershell
cd ServiceApp.Web
npm ci
npm run dev
~~~

Откройте [веб-клиент](http://localhost:5173) или [Swagger](http://localhost:5234/swagger). Vite пересылает запросы к `/api` на порт 5234. При первом запуске API создаёт базу SQLite.

## Как проверить работу

1. Создайте заявку с вымышленными данными. Список заявок доступен без входа, поэтому используйте проект только для локальной демонстрации.
2. Остановите API и [создайте первого менеджера](ServiceApp.Api/README.md#first-manager-bootstrap). Запустите API снова.
3. Войдите как менеджер, измените статус заявки и откройте отчёты.

## Проверки

`dotnet test ServiceApp.Api.sln` проверяет API на изолированной базе. В каталоге `ServiceApp.Web` выполните `npm test` и `npm run build`.

[Устройство API и миграции](ServiceApp.Api/README.md) · [Настройка клиента](ServiceApp.Web/README.md)
