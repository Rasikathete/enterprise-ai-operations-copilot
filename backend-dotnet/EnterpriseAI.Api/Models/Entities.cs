using System.ComponentModel.DataAnnotations;

namespace EnterpriseAI.Api.Models;

public class AppUser
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required, MaxLength(120)] public string FullName { get; set; } = string.Empty;
    [Required, MaxLength(160)] public string Email { get; set; } = string.Empty;
    [Required] public string PasswordHash { get; set; } = string.Empty;
    [Required, MaxLength(30)] public string Role { get; set; } = "Employee"; // Employee | SupportAgent | Admin
    [Required, MaxLength(60)] public string Department { get; set; } = "Engineering";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Ticket
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required, MaxLength(20)] public string TicketCode { get; set; } = string.Empty;
    [Required, MaxLength(200)] public string Title { get; set; } = string.Empty;
    [Required, MaxLength(5000)] public string Description { get; set; } = string.Empty;
    [MaxLength(60)] public string Category { get; set; } = "IT & Network";
    [MaxLength(20)] public string Priority { get; set; } = "Medium"; // Low | Medium | High | Critical
    [MaxLength(30)] public string Status { get; set; } = "Open"; // Open | InProgress | Escalated | Resolved | Closed
    [MaxLength(60)] public string Department { get; set; } = "Engineering";

    public Guid RequesterId { get; set; }
    public AppUser? Requester { get; set; }

    public Guid? AssignedToId { get; set; }
    public AppUser? AssignedTo { get; set; }

    public string AiSummary { get; set; } = string.Empty;
    public string RecommendedSolution { get; set; } = string.Empty;
    public string SimilarTicketsJson { get; set; } = "[]";
    public string ResolutionNotes { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }

    public List<TicketComment> Comments { get; set; } = new();
}

public class TicketComment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TicketId { get; set; }
    public Ticket? Ticket { get; set; }
    public Guid AuthorId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorRole { get; set; } = string.Empty;
    [Required, MaxLength(2000)] public string Body { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class KnowledgeDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required, MaxLength(120)] public string DocumentKey { get; set; } = string.Empty;
    [Required, MaxLength(255)] public string FileName { get; set; } = string.Empty;
    [MaxLength(60)] public string Department { get; set; } = "General";
    [MaxLength(40)] public string AccessLevel { get; set; } = "AllEmployees";
    public int ChunksCount { get; set; }
    public Guid UploadedById { get; set; }
    public string UploadedByName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public string UserEmail { get; set; } = string.Empty;
    public string UserRole { get; set; } = string.Empty;
    [Required, MaxLength(80)] public string Action { get; set; } = string.Empty;
    [MaxLength(60)] public string EntityType { get; set; } = string.Empty;
    [MaxLength(80)] public string EntityId { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class PendingAction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    [MaxLength(40)] public string ActionType { get; set; } = "create_ticket";
    [MaxLength(200)] public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    [MaxLength(60)] public string Category { get; set; } = "IT & Network";
    [MaxLength(20)] public string Priority { get; set; } = "Medium";
    public string Reason { get; set; } = string.Empty;
    [MaxLength(20)] public string Status { get; set; } = "Pending"; // Pending | Approved | Rejected
    public Guid? CreatedTicketId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
