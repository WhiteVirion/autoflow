using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ServiceApp.Api.Application.Security;
using ServiceApp.Api.Infrastructure.Persistence;
using ServiceApp.Api.Tests.Infrastructure;

namespace ServiceApp.Api.Tests;

public sealed class SupportingEndpointTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public SupportingEndpointTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task User_creation_returns_a_safe_projection_and_stores_a_hash()
    {
        var password = "Correct horse battery staple";
        using var managerClient = await _factory.CreateManagerClientAsync();
        var login = "worker-" + Guid.NewGuid().ToString("N");
        var response = await managerClient.PostAsJsonAsync("/api/users", new
        {
            login,
            name = "Алексей Мастер",
            password,
            isManager = false
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.TryGetProperty("password", out _));
        Assert.False(body.TryGetProperty("passwordHash", out _));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ServiceAppDbContext>();
        var user = await db.Users.SingleAsync(item => item.Login == login);
        Assert.NotEqual(password, user.PasswordHash);
        Assert.True(scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Verify(password, user.PasswordHash));
    }

    [Fact]
    public async Task Service_request_supports_update_and_delete()
    {
        var createResponse = await _client.PostAsJsonAsync("/api/service-requests", new
        {
            clientName = "Клиент",
            problemDescription = "Проблема",
            vehicle = "Автомобиль",
            isUrgent = false,
            requestedAt = (DateTimeOffset?)null
        });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetInt32();

        using var managerClient = await _factory.CreateManagerClientAsync();
        var updateResponse = await managerClient.PutAsJsonAsync($"/api/service-requests/{id}", new
        {
            clientName = "Обновленный клиент",
            problemDescription = "Диагностика двигателя",
            vehicle = "Автомобиль",
            isUrgent = true,
            status = 1,
            requestedAt = DateTimeOffset.UtcNow
        });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Обновленный клиент", updated.GetProperty("clientName").GetString());
        Assert.Equal("InProgress", updated.GetProperty("status").GetString());

        var deleteResponse = await managerClient.DeleteAsync($"/api/service-requests/{id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/service-requests/{id}")).StatusCode);
    }

    [Fact]
    public async Task Report_can_be_created_for_an_existing_service_request()
    {
        var requestResponse = await _client.PostAsJsonAsync("/api/service-requests", new
        {
            clientName = "Клиент отчета",
            problemDescription = "ТО",
            vehicle = "Автомобиль",
            isUrgent = false,
            requestedAt = (DateTimeOffset?)null
        });
        var request = await requestResponse.Content.ReadFromJsonAsync<JsonElement>();
        var requestId = request.GetProperty("id").GetInt32();

        using var managerClient = await _factory.CreateManagerClientAsync();
        var reportResponse = await managerClient.PostAsJsonAsync("/api/reports", new
        {
            employeeName = "Сотрудник",
            services = "Замена масла",
            reportDate = (DateTimeOffset?)null,
            serviceRequestId = requestId
        });

        Assert.Equal(HttpStatusCode.Created, reportResponse.StatusCode);
        var report = await reportResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(requestId, report.GetProperty("serviceRequestId").GetInt32());
    }
}
