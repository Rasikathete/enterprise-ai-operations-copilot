using System.ComponentModel.DataAnnotations;

namespace EnterpriseAI.Api.DTOs;

public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

public record RegisterRequest(
    [Required, MinLength(2), MaxLength(120)] string FullName,
    [Required, EmailAddress] string Email,
    [Required, MinLength(6)] string Password,
    [Required] string Department
);

public record AuthResponse(string Token, UserDto User);

public record UserDto(Guid Id, string FullName, string Email, string Role, string Department);

public record CreateTicketRequest(
    [Required, MinLength(4), MaxLength(200)] string Title,
    [Required, MinLength(10), MaxLength(5000)] string Description,
    string? Department
);

public record UpdateTicketRequest(
    string? Status,
    string? Priority,
    string? Category,
    Guid? AssignedToId,
    string? ResolutionNotes
);

public record AddCommentRequest([Required, MinLength(1), MaxLength(2000)] string Body);

public record EscalateTicketRequest([Required, MinLength(5), MaxLength(1000)] string Reason);

public record TicketCommentDto(Guid Id, string AuthorName, string AuthorRole, string Body, DateTime CreatedAt);

public record TicketDto(
    Guid Id,
    string TicketCode,
    string Title,
    string Description,
    string Category,
    string Priority,
    string Status,
    string Department,
    string RequesterName,
    string RequesterEmail,
    string? AssignedToName,
    string AiSummary,
    string RecommendedSolution,
    string SimilarTicketsJson,
    string ResolutionNotes,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? ResolvedAt,
    List<TicketCommentDto> Comments
);

public record AssistantTurnDto(string Role, string Content);

public record AssistantChatRequest(
    [Required, MinLength(1), MaxLength(4000)] string Query,
    List<AssistantTurnDto>? ConversationHistory
);

public record AiCitationDto(
    string DocumentId,
    string DocumentName,
    string SectionTitle,
    string Department,
    string AccessLevel,
    double Score,
    string Excerpt
);

public record AiSimilarTicketDto(
    string TicketId,
    string Title,
    string Category,
    string Resolution,
    double Score
);

public record PendingActionDto(
    Guid Id,
    string ActionType,
    string Title,
    string Description,
    string Category,
    string Priority,
    string Reason,
    string Status,
    Guid? CreatedTicketId,
    DateTime CreatedAt
);

public record AssistantChatResponse(
    string Answer,
    bool Grounded,
    bool BlockedBySecurity,
    List<string> SecurityFlags,
    List<AiCitationDto> Citations,
    List<AiSimilarTicketDto> SimilarTickets,
    PendingActionDto? PendingAction,
    string ModelMode
);

public record TicketAnalysisResult(
    string Category,
    string Priority,
    string Summary,
    string RecommendedSolution,
    List<AiSimilarTicketDto> SimilarTickets,
    double Confidence,
    string ModelMode
);

public record KnowledgeDocDto(
    Guid Id,
    string DocumentKey,
    string FileName,
    string Department,
    string AccessLevel,
    int ChunksCount,
    string UploadedByName,
    DateTime CreatedAt
);

public record AnalyticsOverviewDto(
    int TotalTickets,
    int ResolvedTickets,
    int OpenTickets,
    int EscalatedTickets,
    double ResolutionRatePercent,
    double AvgResolutionHours,
    Dictionary<string, int> ByCategory,
    Dictionary<string, int> ByDepartment,
    Dictionary<string, int> ByPriority,
    List<string> TopIssues
);

public record WeeklySummaryDto(
    string Summary,
    List<string> Highlights,
    List<string> Recommendations,
    string ModelMode
);
