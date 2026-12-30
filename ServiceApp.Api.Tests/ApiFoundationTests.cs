using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ServiceApp.Api.Tests.Infrastructure;

namespace ServiceApp.Api.Tests;

public sealed class ApiFoundationTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public ApiFoundationTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Status_endpoint_reports_a_healthy_api()
    {
        var response = await _client.GetAsync("/api/status");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var status = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ok", status.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Service_request_can_be_created_and_read_back()
    {
        var command = new
        {
            clientName = "Иван Петров",
            problemDescription = "Не заводится двигатель",
            vehicle = "Toyota Corolla 2012",
            isUrgent = true,
            requestedAt = (DateTimeOffset?)null
        };

        var createResponse = await _client.PostAsJsonAsync("/api/service-requests", command);

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetInt32();
        Assert.True(id > 0);
        Assert.Equal(command.clientName, created.GetProperty("clientName").GetString());
        Assert.Equal(command.vehicle, created.GetProperty("vehicle").GetString());
        Assert.True(created.GetProperty("isUrgent").GetBoolean());

        var getResponse = await _client.GetAsync($"/api/service-requests/{id}");

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var loaded = await getResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(id, loaded.GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Service_request_creation_rejects_missing_required_fields()
    {
        var command = new { clientName = "", problemDescription = "", vehicle = "", isUrgent = false, requestedAt = (DateTimeOffset?)null };

        var response = await _client.PostAsJsonAsync("/api/service-requests", command);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
