using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace EnterpriseAI.Tests;

public class TestApiFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"enterpriseai_test_{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = "Sqlite",
                ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}",
                ["AiService:BaseUrl"] = "http://127.0.0.1:59999" // triggers clean offline fallback in unit tests
            });
        });
    }

    public new void Dispose()
    {
        base.Dispose();
        try { if (File.Exists(_dbPath)) File.Delete(_dbPath); } catch { }
    }
}

public class ApiIntegrationTests : IClassFixture<TestApiFactory>
{
    private readonly HttpClient _client;

    public ApiIntegrationTests(TestApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<string> LoginAsAsync(string email, string password = "Password123!")
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new { email, password });
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("token").GetString()!;
    }

    [Fact]
    public async Task HealthEndpoint_ReturnsHealthy()
    {
        var resp = await _client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoints_RequireJwt()
    {
        var resp = await _client.GetAsync("/api/tickets");
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task Employee_CannotAccessAdminAuditLogs_ButAdminCan()
    {
        var empToken = await LoginAsAsync("employee@enterprise.ai");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", empToken);
        var empResp = await _client.GetAsync("/api/audit-logs");
        Assert.Equal(HttpStatusCode.Forbidden, empResp.StatusCode);

        var adminToken = await LoginAsAsync("admin@enterprise.ai");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var adminResp = await _client.GetAsync("/api/audit-logs");
        Assert.Equal(HttpStatusCode.OK, adminResp.StatusCode);
    }

    [Fact]
    public async Task TicketLifecycle_CreateCommentAndEscalate_Works()
    {
        var empToken = await LoginAsAsync("employee@enterprise.ai");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", empToken);

        var createResp = await _client.PostAsJsonAsync("/api/tickets", new
        {
            title = "Unable to connect to corporate VPN",
            description = "Cisco AnyConnect times out during Okta MFA verification on Windows 11.",
            department = "Engineering"
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<JsonElement>();
        var ticketId = created.GetProperty("id").GetString();

        var commentResp = await _client.PostAsJsonAsync($"/api/tickets/{ticketId}/comments", new
        {
            body = "Attached diagnostics screenshot and restarted VPN agent."
        });
        Assert.Equal(HttpStatusCode.OK, commentResp.StatusCode);

        var escalateResp = await _client.PostAsJsonAsync($"/api/tickets/{ticketId}/escalate", new
        {
            reason = "Blocking production hotfix deployment."
        });
        Assert.Equal(HttpStatusCode.OK, escalateResp.StatusCode);
        var escalated = await escalateResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Escalated", escalated.GetProperty("status").GetString());
    }

    [Fact]
    public async Task KnowledgeRbac_HidesAdminOnlyDocsFromEmployee()
    {
        var empToken = await LoginAsAsync("employee@enterprise.ai");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", empToken);
        var empDocs = await _client.GetFromJsonAsync<JsonElement>("/api/knowledge");
        Assert.DoesNotContain(empDocs.EnumerateArray(), d => d.GetProperty("accessLevel").GetString() == "AdminOnly");

        var adminToken = await LoginAsAsync("admin@enterprise.ai");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var adminDocs = await _client.GetFromJsonAsync<JsonElement>("/api/knowledge");
        Assert.Contains(adminDocs.EnumerateArray(), d => d.GetProperty("accessLevel").GetString() == "AdminOnly");
    }
}
