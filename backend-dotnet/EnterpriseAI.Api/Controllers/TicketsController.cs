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
[Route("api/tickets")]
public class TicketsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly AiClientService _ai;
    private readonly AuditService _audit;

    public TicketsController(AppDbContext db, AiClientService ai, AuditService audit)
    {
        _db = db;
        _ai = ai;
        _audit = audit;
    }

    [HttpGet]
    public async Task<ActionResult<List<TicketDto>>> GetAll([FromQuery] string? status, [FromQuery] string? priority, [FromQuery] string? search)
    {
        var userId = User.GetUserId();
        var role = User.GetRole();

        var query = _db.Tickets
            .Include(t => t.Requester)
            .Include(t => t.AssignedTo)
            .Include(t => t.Comments.OrderBy(c => c.CreatedAt))
            .AsQueryable();

        if (role == "Employee")
        {
            query = query.Where(t => t.RequesterId == userId);
        }

        if (!string.IsNullOrWhiteSpace(status) && status != "All")
            query = query.Where(t => t.Status == status);
        if (!string.IsNullOrWhiteSpace(priority) && priority != "All")
            query = query.Where(t => t.Priority == priority);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(t =>
                t.Title.ToLower().Contains(term) ||
                t.Description.ToLower().Contains(term) ||
                t.TicketCode.ToLower().Contains(term));
        }

        var tickets = await query.OrderByDescending(t => t.CreatedAt).ToListAsync();
        return Ok(tickets.Select(MapDto).ToList());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TicketDto>> GetById(Guid id)
    {
        var ticket = await _db.Tickets
            .Include(t => t.Requester)
            .Include(t => t.AssignedTo)
            .Include(t => t.Comments.OrderBy(c => c.CreatedAt))
            .FirstOrDefaultAsync(t => t.Id == id);

        if (ticket is null) return NotFound();
        if (User.GetRole() == "Employee" && ticket.RequesterId != User.GetUserId())
            return Forbid();

        return Ok(MapDto(ticket));
    }

    [HttpPost("preview-ai")]
    public async Task<ActionResult<TicketAnalysisResult>> PreviewAiTriage([FromBody] CreateTicketRequest req)
    {
        var dept = string.IsNullOrWhiteSpace(req.Department) ? User.GetDepartment() : req.Department.Trim();
        var analysis = await _ai.AnalyzeTicketAsync(req.Title, req.Description, dept);
        return Ok(analysis);
    }

    [HttpPost]
    public async Task<ActionResult<TicketDto>> Create([FromBody] CreateTicketRequest req)
    {
        var userId = User.GetUserId();
        var dept = string.IsNullOrWhiteSpace(req.Department) ? User.GetDepartment() : req.Department.Trim();

        var analysis = await _ai.AnalyzeTicketAsync(req.Title, req.Description, dept);
        var count = await _db.Tickets.CountAsync() + 1001;

        var ticket = new Ticket
        {
            TicketCode = $"TKT-{count}",
            Title = req.Title.Trim(),
            Description = req.Description.Trim(),
            Category = analysis.Category,
            Priority = analysis.Priority,
            Status = "Open",
            Department = dept,
            RequesterId = userId,
            AiSummary = analysis.Summary,
            RecommendedSolution = analysis.RecommendedSolution,
            SimilarTicketsJson = JsonSerializer.Serialize(analysis.SimilarTickets),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _db.Tickets.Add(ticket);
        await _db.SaveChangesAsync();

        await _audit.LogAsync(
            userId,
            User.GetEmail(),
            User.GetRole(),
            "TICKET_CREATED",
            "Ticket",
            ticket.TicketCode,
            $"Category={ticket.Category}, Priority={ticket.Priority}"
        );

        var loaded = await _db.Tickets
            .Include(t => t.Requester)
            .Include(t => t.AssignedTo)
            .Include(t => t.Comments)
            .FirstAsync(t => t.Id == ticket.Id);

        return CreatedAtAction(nameof(GetById), new { id = ticket.Id }, MapDto(loaded));
    }

    [Authorize(Roles = "SupportAgent,Admin")]
    [HttpPatch("{id:guid}")]
    public async Task<ActionResult<TicketDto>> Update(Guid id, [FromBody] UpdateTicketRequest req)
    {
        var ticket = await _db.Tickets
            .Include(t => t.Requester)
            .Include(t => t.AssignedTo)
            .Include(t => t.Comments)
            .FirstOrDefaultAsync(t => t.Id == id);
        if (ticket is null) return NotFound();

        if (!string.IsNullOrWhiteSpace(req.Status)) ticket.Status = req.Status;
        if (!string.IsNullOrWhiteSpace(req.Priority)) ticket.Priority = req.Priority;
        if (!string.IsNullOrWhiteSpace(req.Category)) ticket.Category = req.Category;
        if (req.AssignedToId.HasValue) ticket.AssignedToId = req.AssignedToId;
        if (!string.IsNullOrWhiteSpace(req.ResolutionNotes)) ticket.ResolutionNotes = req.ResolutionNotes;

        ticket.UpdatedAt = DateTime.UtcNow;
        if (ticket.Status == "Resolved" && ticket.ResolvedAt is null)
        {
            ticket.ResolvedAt = DateTime.UtcNow;
            await _ai.IndexTicketAsync(
                ticket.TicketCode,
                ticket.Title,
                ticket.Description,
                ticket.Category,
                string.IsNullOrWhiteSpace(ticket.ResolutionNotes) ? ticket.RecommendedSolution : ticket.ResolutionNotes,
                ticket.Status
            );
        }

        await _db.SaveChangesAsync();
        await _audit.LogAsync(
            User.GetUserId(),
            User.GetEmail(),
            User.GetRole(),
            "TICKET_UPDATED",
            "Ticket",
            ticket.TicketCode,
            $"Status={ticket.Status}, Priority={ticket.Priority}"
        );

        return Ok(MapDto(ticket));
    }

    [HttpPost("{id:guid}/comments")]
    public async Task<ActionResult<TicketCommentDto>> AddComment(Guid id, [FromBody] AddCommentRequest req)
    {
        var ticket = await _db.Tickets.FindAsync(id);
        if (ticket is null) return NotFound();
        if (User.GetRole() == "Employee" && ticket.RequesterId != User.GetUserId())
            return Forbid();

        var comment = new TicketComment
        {
            TicketId = id,
            AuthorId = User.GetUserId(),
            AuthorName = User.GetFullName(),
            AuthorRole = User.GetRole(),
            Body = req.Body.Trim(),
            CreatedAt = DateTime.UtcNow
        };
        ticket.UpdatedAt = DateTime.UtcNow;
        _db.TicketComments.Add(comment);
        await _db.SaveChangesAsync();

        return Ok(new TicketCommentDto(comment.Id, comment.AuthorName, comment.AuthorRole, comment.Body, comment.CreatedAt));
    }

    [HttpPost("{id:guid}/escalate")]
    public async Task<ActionResult<TicketDto>> Escalate(Guid id, [FromBody] EscalateTicketRequest req)
    {
        var ticket = await _db.Tickets
            .Include(t => t.Requester)
            .Include(t => t.AssignedTo)
            .Include(t => t.Comments)
            .FirstOrDefaultAsync(t => t.Id == id);
        if (ticket is null) return NotFound();
        if (User.GetRole() == "Employee" && ticket.RequesterId != User.GetUserId())
            return Forbid();

        ticket.Status = "Escalated";
        if (ticket.Priority is "Low" or "Medium") ticket.Priority = "High";
        ticket.UpdatedAt = DateTime.UtcNow;

        _db.TicketComments.Add(new TicketComment
        {
            TicketId = ticket.Id,
            AuthorId = User.GetUserId(),
            AuthorName = User.GetFullName(),
            AuthorRole = User.GetRole(),
            Body = $"[ESCALATED TO HUMAN AGENT] Reason: {req.Reason.Trim()}",
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        await _audit.LogAsync(
            User.GetUserId(),
            User.GetEmail(),
            User.GetRole(),
            "TICKET_ESCALATED",
            "Ticket",
            ticket.TicketCode,
            req.Reason.Trim()
        );

        return Ok(MapDto(ticket));
    }

    private static TicketDto MapDto(Ticket t) => new(
        t.Id,
        t.TicketCode,
        t.Title,
        t.Description,
        t.Category,
        t.Priority,
        t.Status,
        t.Department,
        t.Requester?.FullName ?? "Unknown",
        t.Requester?.Email ?? "",
        t.AssignedTo?.FullName,
        t.AiSummary,
        t.RecommendedSolution,
        t.SimilarTicketsJson,
        t.ResolutionNotes,
        t.CreatedAt,
        t.UpdatedAt,
        t.ResolvedAt,
        t.Comments.Select(c => new TicketCommentDto(c.Id, c.AuthorName, c.AuthorRole, c.Body, c.CreatedAt)).ToList()
    );
}
