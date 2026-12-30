using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ServiceApp.Api.Application.Security;
using ServiceApp.Api.Domain.Entities;
using ServiceApp.Api.Infrastructure.Persistence;
using ServiceApp.Api.Tests.Infrastructure;

namespace ServiceApp.Api.Tests;

public sealed class ServiceRequestMutationTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    public ServiceRequestMutationTests(ApiFactory factory) => _factory = factory;

    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task Anonymous_mutation_is_unauthorized(string method)
    {
        using var client = _factory.CreateClient();
        var id = await CreateRequestAsync(client);
        using var response = await MutateAsync(client, method, id);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var get = await client.GetAsync($"/api/service-requests/{id}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal("Client", (await get.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clientName").GetString());
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task Staff_mutation_is_forbidden(string method)
    {
        using var anonymous = _factory.CreateClient();
        var id = await CreateRequestAsync(anonymous);
        var login = "worker-" + Guid.NewGuid().ToString("N");
        const string password = "integration-test-password";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ServiceAppDbContext>();
            db.Users.Add(new User
            {
                Login = login,
                Name = "Worker",
                IsManager = false,
                PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(password)
            });
            await db.SaveChangesAsync();
        }
        using var staff = _factory.CreateClient();
        using var loginResponse = await staff.PostAsJsonAsync("/api/auth/login", new { login, password });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var token = (await loginResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
        staff.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        Assert.Equal(HttpStatusCode.Forbidden, (await MutateAsync(staff, method, id)).StatusCode);
        using var get = await anonymous.GetAsync($"/api/service-requests/{id}");
        Assert.Equal("Client", (await get.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clientName").GetString());
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task Invalid_token_mutation_is_unauthorized(string method)
    {
        using var client = _factory.CreateClient();
        var id = await CreateRequestAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid-token");
        Assert.Equal(HttpStatusCode.Unauthorized, (await MutateAsync(client, method, id)).StatusCode);
    }

    [Fact]
    public async Task Deleting_a_request_with_a_report_returns_conflict_and_preserves_both()
    {
        using var anonymous = _factory.CreateClient();
        var id = await CreateRequestAsync(anonymous);
        using var manager = await _factory.CreateManagerClientAsync();
        using var reportResponse = await manager.PostAsJsonAsync("/api/reports", new
        {
            employeeName = "Employee",
            services = "Service",
            serviceRequestId = id
        });
        Assert.Equal(HttpStatusCode.Created, reportResponse.StatusCode);
        var reportId = (await reportResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.Conflict, (await manager.DeleteAsync($"/api/service-requests/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync($"/api/service-requests/{id}")).StatusCode);
        using var reportGet = await manager.GetAsync($"/api/reports/{reportId}");
        Assert.Equal(HttpStatusCode.OK, reportGet.StatusCode);
        Assert.Equal(id, (await reportGet.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("serviceRequestId").GetInt32());
    }

    private static async Task<int> CreateRequestAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/service-requests", new
        {
            clientName = "Client",
            problemDescription = "Repair",
            vehicle = "Car",
            isUrgent = false
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private static Task<HttpResponseMessage> MutateAsync(HttpClient client, string method, int id) => method == "PUT"
        ? client.PutAsJsonAsync($"/api/service-requests/{id}", new
        {
            clientName = "Changed",
            problemDescription = "Repair",
            vehicle = "Car",
            isUrgent = false,
            status = 1,
            requestedAt = DateTimeOffset.UtcNow
        })
        : client.DeleteAsync($"/api/service-requests/{id}");
}
