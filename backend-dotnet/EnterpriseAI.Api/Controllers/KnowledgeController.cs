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
[Route("api/knowledge")]
public class KnowledgeController : ControllerBase
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".docx", ".txt", ".md"
    };

    private readonly AppDbContext _db;
    private readonly AiClientService _ai;
    private readonly AuditService _audit;

    public KnowledgeController(AppDbContext db, AiClientService ai, AuditService audit)
    {
        _db = db;
        _ai = ai;
        _audit = audit;
    }

    [HttpGet]
    public async Task<ActionResult<List<KnowledgeDocDto>>> List()
    {
        var role = User.GetRole();
        var dept = User.GetDepartment();

        var docs = await _db.KnowledgeDocuments.OrderByDescending(d => d.CreatedAt).ToListAsync();
        var visible = docs.Where(d =>
            role == "Admin" ||
            (role == "SupportAgent" && d.AccessLevel != "AdminOnly") ||
            d.AccessLevel == "AllEmployees" ||
            (d.AccessLevel == "DepartmentOnly" && string.Equals(d.Department, dept, StringComparison.OrdinalIgnoreCase))
        );

        return Ok(visible.Select(d => new KnowledgeDocDto(
            d.Id, d.DocumentKey, d.FileName, d.Department, d.AccessLevel, d.ChunksCount, d.UploadedByName, d.CreatedAt
        )).ToList());
    }

    [Authorize(Roles = "Admin,SupportAgent")]
    [HttpPost("upload")]
    [RequestSizeLimit(15 * 1024 * 1024)]
    public async Task<ActionResult<KnowledgeDocDto>> Upload(
        [FromForm] IFormFile file,
        [FromForm] string department = "General",
        [FromForm] string accessLevel = "AllEmployees")
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { message = "Uploaded file is empty." });

        var ext = Path.GetExtension(file.FileName);
        if (!AllowedExtensions.Contains(ext))
            return BadRequest(new { message = $"Unsupported file type '{ext}'. Allowed: .pdf, .docx, .txt, .md" });

        if (accessLevel == "AdminOnly" && User.GetRole() != "Admin")
            return Forbid();

        var docKey = $"doc-{Guid.NewGuid().ToString("N")[..10]}";
        var chunksIndexed = await _ai.IngestFileAsync(docKey, department, accessLevel, file);

        var entity = new KnowledgeDocument
        {
            DocumentKey = docKey,
            FileName = file.FileName,
            Department = department,
            AccessLevel = accessLevel,
            ChunksCount = chunksIndexed,
            UploadedById = User.GetUserId(),
            UploadedByName = User.GetFullName()
        };
        _db.KnowledgeDocuments.Add(entity);
        await _db.SaveChangesAsync();

        await _audit.LogAsync(
            User.GetUserId(),
            User.GetEmail(),
            User.GetRole(),
            "KNOWLEDGE_UPLOADED",
            "KnowledgeDocument",
            docKey,
            $"File={file.FileName}, Dept={department}, Access={accessLevel}, Chunks={chunksIndexed}"
        );

        return Ok(new KnowledgeDocDto(
            entity.Id, entity.DocumentKey, entity.FileName, entity.Department, entity.AccessLevel,
            entity.ChunksCount, entity.UploadedByName, entity.CreatedAt
        ));
    }

    [Authorize(Roles = "Admin,SupportAgent")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var doc = await _db.KnowledgeDocuments.FindAsync(id);
        if (doc is null) return NotFound();
        if (doc.AccessLevel == "AdminOnly" && User.GetRole() != "Admin") return Forbid();

        await _ai.DeleteDocumentAsync(doc.DocumentKey);
        _db.KnowledgeDocuments.Remove(doc);
        await _db.SaveChangesAsync();

        await _audit.LogAsync(
            User.GetUserId(),
            User.GetEmail(),
            User.GetRole(),
            "KNOWLEDGE_DELETED",
            "KnowledgeDocument",
            doc.DocumentKey,
            $"Deleted {doc.FileName}"
        );

        return NoContent();
    }
}
