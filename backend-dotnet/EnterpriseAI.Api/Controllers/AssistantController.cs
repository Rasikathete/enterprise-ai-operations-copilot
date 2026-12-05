using System.Text.Json;
using EnterpriseAI.Api.Data;
using EnterpriseAI.Api.DTOs;
using EnterpriseAI.Api.Models;
using EnterpriseAI.Api.Security;
using EnterpriseAI.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseAI.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/assistant")]
public class AssistantController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly AiClientService _ai;
    private readonly AuditService _audit;

    public AssistantController(AppDbContext db, AiClientService ai, AuditService audit)
    {
        _db = db;
        _ai = ai;
        _audit = audit;
    }

    [HttpPost("chat")]
    public async Task<ActionResult<AssistantChatResponse>> Chat([FromBody] AssistantChatRequest req)
    {
        var userId = User.GetUserId();
        var role = User.GetRole();
        var dept = User.GetDepartment();

        var aiResult = await _ai.ChatAsync(
            req.Query,
            req.ConversationHistory ?? new List<AssistantTurnDto>(),
            role,
            dept
        );

        if (aiResult.BlockedBySecurity)
        {
            await _audit.LogAsync(
                userId,
                User.GetEmail(),
                role,
                "PROMPT_INJECTION_BLOCKED",
                "Assistant",
                "SecurityGuard",
                $"Flags: {string.Join(", ", aiResult.SecurityFlags)}"
            );
        }

        PendingActionDto? pendingDto = null;
        if (aiResult.SuggestedAction is not null && aiResult.SuggestedAction.ActionType != "none")
        {
            var action = new PendingAction
            {
                UserId = userId,
                ActionType = aiResult.SuggestedAction.ActionType,
                Title = aiResult.SuggestedAction.Title,
                Description = aiResult.SuggestedAction.Description,
                Category = aiResult.SuggestedAction.Category,
                Priority = aiResult.SuggestedAction.Priority,
                Reason = aiResult.SuggestedAction.Reason,
                Status = "Pending"
            };
            _db.PendingActions.Add(action);
            await _db.SaveChangesAsync();

            pendingDto = new PendingActionDto(
                action.Id,
                action.ActionType,
                action.Title,
                action.Description,
                action.Category,
                action.Priority,
                action.Reason,
                action.Status,
                action.CreatedTicketId,
                action.CreatedAt
            );
        }

        return Ok(new AssistantChatResponse(
            aiResult.Answer,
            aiResult.Grounded,
            aiResult.BlockedBySecurity,
            aiResult.SecurityFlags,
            aiResult.Citations.Select(c => new AiCitationDto(
                c.DocumentId, c.DocumentName, c.SectionTitle, c.Department, c.AccessLevel, c.Score, c.Excerpt
            )).ToList(),
            aiResult.SimilarTickets.Select(s => new AiSimilarTicketDto(
                s.TicketId, s.Title, s.Category, s.Resolution, s.Score
            )).ToList(),
            pendingDto,
            aiResult.ModelMode
        ));
    }

    [HttpGet("actions/pending")]
    public async Task<ActionResult<List<PendingActionDto>>> GetPendingActions()
    {
        var userId = User.GetUserId();
        var items = await _db.PendingActions
            .Where(a => a.UserId == userId && a.Status == "Pending")
            .OrderByDescending(a => a.CreatedAt)
            .Take(10)
            .ToListAsync();

        return Ok(items.Select(a => new PendingActionDto(
            a.Id, a.ActionType, a.Title, a.Description, a.Category, a.Priority, a.Reason, a.Status, a.CreatedTicketId, a.CreatedAt
        )).ToList());
    }

    [HttpPost("actions/{actionId:guid}/approve")]
    public async Task<ActionResult<object>> ApproveAction(Guid actionId)
    {
        var userId = User.GetUserId();
        var action = await _db.PendingActions.FirstOrDefaultAsync(a => a.Id == actionId);
        if (action is null) return NotFound();
        if (action.UserId != userId && User.GetRole() != "Admin") return Forbid();
        if (action.Status != "Pending") return BadRequest(new { message = $"Action already {action.Status}." });

        var analysis = await _ai.AnalyzeTicketAsync(action.Title, action.Description, User.GetDepartment());
        var count = await _db.Tickets.CountAsync() + 1001;

        var ticket = new Ticket
        {
            TicketCode = $"TKT-{count}",
            Title = action.Title,
            Description = action.Description,
            Category = action.Category,
            Priority = action.Priority,
            Status = "Open",
            Department = User.GetDepartment(),
            RequesterId = action.UserId,
            AiSummary = analysis.Summary,
            RecommendedSolution = analysis.RecommendedSolution,
            SimilarTicketsJson = JsonSerializer.Serialize(analysis.SimilarTickets)
        };
        _db.Tickets.Add(ticket);

        action.Status = "Approved";
        action.CreatedTicketId = ticket.Id;
        await _db.SaveChangesAsync();

        await _audit.LogAsync(
            userId,
            User.GetEmail(),
            User.GetRole(),
            "AI_ACTION_APPROVED",
            "Ticket",
            ticket.TicketCode,
            $"Human approved AI suggested action ({action.ActionType}) creating {ticket.TicketCode}"
        );

        return Ok(new { status = "Approved", ticketId = ticket.Id, ticketCode = ticket.TicketCode });
    }

    [HttpPost("actions/{actionId:guid}/reject")]
    public async Task<ActionResult<object>> RejectAction(Guid actionId)
    {
        var userId = User.GetUserId();
        var action = await _db.PendingActions.FirstOrDefaultAsync(a => a.Id == actionId);
        if (action is null) return NotFound();
        if (action.UserId != userId && User.GetRole() != "Admin") return Forbid();

        action.Status = "Rejected";
        await _db.SaveChangesAsync();

        await _audit.LogAsync(
            userId,
            User.GetEmail(),
            User.GetRole(),
            "AI_ACTION_REJECTED",
            "PendingAction",
            action.Id.ToString(),
            $"User dismissed AI suggested action: {action.Title}"
        );

        return Ok(new { status = "Rejected" });
    }
}
