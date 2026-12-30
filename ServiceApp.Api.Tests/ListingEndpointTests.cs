using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ServiceApp.Api.Tests.Infrastructure;

namespace ServiceApp.Api.Tests;

public sealed class ListingEndpointTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public ListingEndpointTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Service_request_list_returns_created_requests()
    {
        var createResponse = await _client.PostAsJsonAsync("/api/service-requests", new
        {
            clientName = "Alice",
            problemDescription = "Engine noise",
            vehicle = "Car",
            isUrgent = false,
            requestedAt = DateTimeOffset.Parse("2026-01-02T12:00:00+00:00")
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var listResponse = await _client.GetAsync("/api/service-requests");

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var requests = await listResponse.Content.ReadFromJsonAsync<JsonElement[]>();
        Assert.NotNull(requests);
        Assert.Contains(requests, request => request.GetProperty("clientName").GetString() == "Alice");
    }

    [Fact]
    public async Task Report_list_returns_created_reports()
    {
        using var managerClient = await _factory.CreateManagerClientAsync();
        var createResponse = await managerClient.PostAsJsonAsync("/api/reports", new
        {
            employeeName = "Bob",
            services = "Oil change",
            reportDate = DateTimeOffset.Parse("2026-01-03T12:00:00+00:00"),
            serviceRequestId = (int?)null
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var listResponse = await managerClient.GetAsync("/api/reports");

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var reports = await listResponse.Content.ReadFromJsonAsync<JsonElement[]>();
        Assert.NotNull(reports);
        Assert.Contains(reports, report => report.GetProperty("employeeName").GetString() == "Bob");
    }
}
