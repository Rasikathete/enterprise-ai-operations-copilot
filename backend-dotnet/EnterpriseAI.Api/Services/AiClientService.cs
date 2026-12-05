using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using EnterpriseAI.Api.DTOs;

namespace EnterpriseAI.Api.Services;

public class AiClientService
{
    private readonly HttpClient _http;
    private readonly ILogger<AiClientService> _logger;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true
    };

    public AiClientService(HttpClient http, ILogger<AiClientService> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<PythonChatResult> ChatAsync(
        string query,
        List<AssistantTurnDto> history,
        string userRole,
        string userDepartment)
    {
        try
        {
            var payload = new
            {
                query,
                conversation_history = history.Select(h => new { role = h.Role, content = h.Content }),
                user_role = userRole,
                user_department = userDepartment,
                top_k = 4
            };
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var resp = await _http.PostAsync("/ai/chat", content);
            resp.EnsureSuccessStatusCode();
            var raw = await resp.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<PythonChatResult>(raw, JsonOpts) ?? new PythonChatResult();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AI Service chat call failed; returning graceful fallback.");
            return new PythonChatResult
            {
                Answer = "The EnterpriseAI Python RAG service is currently unreachable. You can still create or manage support tickets directly.",
                Grounded = false,
                ModelMode = "fallback-offline"
            };
        }
    }

    public async Task<TicketAnalysisResult> AnalyzeTicketAsync(string title, string description, string department)
    {
        try
        {
            var payload = new { title, description, requester_department = department };
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var resp = await _http.PostAsync("/ai/tickets/analyze", content);
            resp.EnsureSuccessStatusCode();
            var raw = await resp.Content.ReadAsStringAsync();
            var parsed = JsonSerializer.Deserialize<PythonTicketAnalyzeResult>(raw, JsonOpts);
            if (parsed is not null)
            {
                return new TicketAnalysisResult(
                    parsed.Category,
                    parsed.Priority,
                    parsed.Summary,
                    parsed.RecommendedSolution,
                    parsed.SimilarTickets.Select(s => new AiSimilarTicketDto(s.TicketId, s.Title, s.Category, s.Resolution, s.Score)).ToList(),
                    parsed.Confidence,
                    parsed.ModelMode
                );
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AI Service ticket analysis failed; using heuristic fallback.");
        }

        return new TicketAnalysisResult(
            "IT & Network",
            "Medium",
            title,
            "Assign to support engineer for manual triage.",
            new List<AiSimilarTicketDto>(),
            0.5,
            "dotnet-fallback"
        );
    }

    public async Task<int> IngestFileAsync(string documentId, string department, string accessLevel, IFormFile file)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(documentId), "document_id");
        form.Add(new StringContent(department), "department");
        form.Add(new StringContent(accessLevel), "access_level");

        using var stream = file.OpenReadStream();
        var fileContent = new StreamContent(stream);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(file.ContentType ?? "application/octet-stream");
        form.Add(fileContent, "file", file.FileName);

        var resp = await _http.PostAsync("/ai/documents/ingest-file", form);
        if (!resp.IsSuccessStatusCode)
        {
            var err = await resp.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"AI ingestion failed ({(int)resp.StatusCode}): {err}");
        }
        var raw = await resp.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(raw);
        return doc.RootElement.TryGetProperty("chunks_indexed", out var c) ? c.GetInt32() : 1;
    }

    public async Task DeleteDocumentAsync(string documentId)
    {
        try
        {
            await _http.DeleteAsync($"/ai/documents/{Uri.EscapeDataString(documentId)}");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to delete document {DocumentId} from AI service", documentId);
        }
    }

    public async Task IndexTicketAsync(string id, string title, string description, string category, string resolution, string status)
    {
        try
        {
            var payload = new
            {
                tickets = new[] { new { id, title, description, category, resolution, status } }
            };
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            await _http.PostAsync("/ai/tickets/index", content);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to index ticket {TicketId} into AI vector store", id);
        }
    }

    public async Task<WeeklySummaryDto> GenerateWeeklySummaryAsync(AnalyticsOverviewDto overview)
    {
        try
        {
            var payload = new
            {
                total_tickets = overview.TotalTickets,
                resolved_tickets = overview.ResolvedTickets,
                open_tickets = overview.OpenTickets,
                escalated_tickets = overview.EscalatedTickets,
                avg_resolution_hours = overview.AvgResolutionHours,
                by_category = overview.ByCategory,
                by_department = overview.ByDepartment,
                top_issues = overview.TopIssues
            };
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var resp = await _http.PostAsync("/ai/analytics/weekly-summary", content);
            resp.EnsureSuccessStatusCode();
            var raw = await resp.Content.ReadAsStringAsync();
            var parsed = JsonSerializer.Deserialize<PythonWeeklySummary>(raw, JsonOpts);
            if (parsed is not null)
            {
                return new WeeklySummaryDto(parsed.Summary, parsed.Highlights, parsed.Recommendations, parsed.ModelMode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AI weekly summary generation failed; returning computed summary.");
        }

        return new WeeklySummaryDto(
            $"Processed {overview.TotalTickets} tickets with {overview.ResolutionRatePercent}% resolution rate.",
            new List<string> { $"Average resolution time: {overview.AvgResolutionHours:F1}h" },
            new List<string> { "Review open escalations in the Ticket Management view." },
            "dotnet-fallback"
        );
    }
}

public class PythonChatResult
{
    public string Answer { get; set; } = string.Empty;
    public bool Grounded { get; set; }
    public bool BlockedBySecurity { get; set; }
    public List<string> SecurityFlags { get; set; } = new();
    public List<PythonCitation> Citations { get; set; } = new();
    public List<PythonSimilarTicket> SimilarTickets { get; set; } = new();
    public PythonSuggestedAction? SuggestedAction { get; set; }
    public string ModelMode { get; set; } = string.Empty;
}

public class PythonCitation
{
    public string DocumentId { get; set; } = string.Empty;
    public string DocumentName { get; set; } = string.Empty;
    public string SectionTitle { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string AccessLevel { get; set; } = string.Empty;
    public double Score { get; set; }
    public string Excerpt { get; set; } = string.Empty;
}

public class PythonSimilarTicket
{
    public string TicketId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Resolution { get; set; } = string.Empty;
    public double Score { get; set; }
}

public class PythonSuggestedAction
{
    public string ActionType { get; set; } = "none";
    public bool RequiresApproval { get; set; } = true;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = "General";
    public string Priority { get; set; } = "Medium";
    public string Reason { get; set; } = string.Empty;
}

public class PythonTicketAnalyzeResult
{
    public string Category { get; set; } = "IT & Network";
    public string Priority { get; set; } = "Medium";
    public string Summary { get; set; } = string.Empty;
    public string RecommendedSolution { get; set; } = string.Empty;
    public List<PythonSimilarTicket> SimilarTickets { get; set; } = new();
    public double Confidence { get; set; }
    public string ModelMode { get; set; } = string.Empty;
}

public class PythonWeeklySummary
{
    public string Summary { get; set; } = string.Empty;
    public List<string> Highlights { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
    public string ModelMode { get; set; } = string.Empty;
}
