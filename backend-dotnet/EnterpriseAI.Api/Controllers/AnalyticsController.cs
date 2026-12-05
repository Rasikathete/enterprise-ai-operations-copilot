using EnterpriseAI.Api.Data;
using EnterpriseAI.Api.DTOs;
using EnterpriseAI.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseAI.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/analytics")]
public class AnalyticsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly AiClientService _ai;

    public AnalyticsController(AppDbContext db, AiClientService ai)
    {
        _db = db;
        _ai = ai;
    }

    [HttpGet("overview")]
    public async Task<ActionResult<AnalyticsOverviewDto>> GetOverview()
    {
        var overview = await ComputeOverviewAsync();
        return Ok(overview);
    }

    [Authorize(Roles = "Admin,SupportAgent")]
    [HttpPost("weekly-summary")]
    public async Task<ActionResult<WeeklySummaryDto>> GenerateWeeklySummary()
    {
        var overview = await ComputeOverviewAsync();
        var summary = await _ai.GenerateWeeklySummaryAsync(overview);
        return Ok(summary);
    }

    private async Task<AnalyticsOverviewDto> ComputeOverviewAsync()
    {
        var tickets = await _db.Tickets.ToListAsync();
        var total = tickets.Count;
        var resolved = tickets.Count(t => t.Status is "Resolved" or "Closed");
        var open = tickets.Count(t => t.Status is "Open" or "InProgress");
        var escalated = tickets.Count(t => t.Status == "Escalated");

        var rate = total > 0 ? Math.Round((double)resolved / total * 100, 1) : 0.0;
        var resolvedWithTime = tickets.Where(t => t.ResolvedAt.HasValue).ToList();
        var avgHours = resolvedWithTime.Count > 0
            ? Math.Round(resolvedWithTime.Average(t => Math.Max(0.5, (t.ResolvedAt!.Value - t.CreatedAt).TotalHours)), 1)
            : 0.0;

        var byCategory = tickets
            .GroupBy(t => t.Category)
            .ToDictionary(g => g.Key, g => g.Count());
        var byDepartment = tickets
            .GroupBy(t => t.Department)
            .ToDictionary(g => g.Key, g => g.Count());
        var byPriority = tickets
            .GroupBy(t => t.Priority)
            .ToDictionary(g => g.Key, g => g.Count());
        var topIssues = tickets
            .OrderByDescending(t => t.CreatedAt)
            .Take(5)
            .Select(t => $"{t.TicketCode}: {t.Title}")
            .ToList();

        return new AnalyticsOverviewDto(
            total,
            resolved,
            open,
            escalated,
            rate,
            avgHours,
            byCategory,
            byDepartment,
            byPriority,
            topIssues
        );
    }
}
