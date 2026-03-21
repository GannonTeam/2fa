using System.Net;
using System.Text.Json;

namespace Backend.Tests;

/// <summary>
/// Integration tests for the GET /health minimal API endpoint.
/// Uses the standard CustomWebApplicationFactory (InMemory EF Core provider).
/// EF Core's InMemory provider always returns true for CanConnectAsync(), so
/// the healthy path is fully testable without any external infrastructure.
///
/// The 503 (unreachable database) path is intentionally not tested here.
/// Forcing CanConnectAsync() to return false would require either a custom EF Core
/// provider or a database interceptor — disproportionate effort for a simple probe.
/// </summary>
public class HealthEndpointTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public HealthEndpointTests()
    {
        _factory = new CustomWebApplicationFactory();
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Health_WhenDbReachable_Returns200WithHealthyStatus()
    {
        // Act
        var response = await _client.GetAsync("/health");

        // Assert — status code
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Assert — response body contains expected JSON fields
        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        Assert.Equal("healthy", root.GetProperty("status").GetString());
        Assert.Equal("reachable", root.GetProperty("db").GetString());
    }
}
