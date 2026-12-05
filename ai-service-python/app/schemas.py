from typing import Any, Literal
from pydantic import BaseModel, Field


class ConversationTurn(BaseModel):
    role: Literal["user", "assistant"]
    content: str


class HistoricalTicketInput(BaseModel):
    id: str
    title: str
    description: str
    category: str
    resolution: str = ""
    status: str = "Resolved"


class ChatRequest(BaseModel):
    query: str = Field(..., min_length=1, max_length=4000)
    conversation_history: list[ConversationTurn] = Field(default_factory=list)
    user_role: Literal["Employee", "SupportAgent", "Admin"] = "Employee"
    user_department: str = "General"
    top_k: int = Field(default=4, ge=1, le=10)


class Citation(BaseModel):
    document_id: str
    document_name: str
    section_title: str
    department: str
    access_level: str
    score: float
    excerpt: str


class SuggestedAction(BaseModel):
    action_type: Literal["create_ticket", "escalate_ticket", "none"]
    requires_approval: bool = True
    title: str
    description: str
    category: str = "General"
    priority: Literal["Low", "Medium", "High", "Critical"] = "Medium"
    reason: str = ""


class SimilarTicketMatch(BaseModel):
    ticket_id: str
    title: str
    category: str
    resolution: str
    score: float


class ChatResponse(BaseModel):
    answer: str
    grounded: bool
    blocked_by_security: bool = False
    security_flags: list[str] = Field(default_factory=list)
    citations: list[Citation] = Field(default_factory=list)
    similar_tickets: list[SimilarTicketMatch] = Field(default_factory=list)
    suggested_action: SuggestedAction | None = None
    model_mode: str


class IngestTextRequest(BaseModel):
    document_id: str
    document_name: str
    content: str = Field(..., min_length=1)
    department: str = "General"
    access_level: Literal["AllEmployees", "DepartmentOnly", "IT", "HR", "Finance", "AdminOnly"] = "AllEmployees"


class IngestResponse(BaseModel):
    document_id: str
    document_name: str
    chunks_indexed: int
    department: str
    access_level: str


class TicketAnalyzeRequest(BaseModel):
    title: str = Field(..., min_length=2, max_length=300)
    description: str = Field(..., min_length=3, max_length=5000)
    requester_department: str = "General"


class TicketAnalyzeResponse(BaseModel):
    category: str
    priority: Literal["Low", "Medium", "High", "Critical"]
    summary: str
    recommended_solution: str
    similar_tickets: list[SimilarTicketMatch] = Field(default_factory=list)
    confidence: float
    model_mode: str


class TicketIndexRequest(BaseModel):
    tickets: list[HistoricalTicketInput]


class WeeklyMetricInput(BaseModel):
    total_tickets: int
    resolved_tickets: int
    open_tickets: int
    escalated_tickets: int
    avg_resolution_hours: float
    by_category: dict[str, int] = Field(default_factory=dict)
    by_department: dict[str, int] = Field(default_factory=dict)
    top_issues: list[str] = Field(default_factory=list)


class WeeklySummaryResponse(BaseModel):
    summary: str
    highlights: list[str]
    recommendations: list[str]
    model_mode: str


class HealthResponse(BaseModel):
    status: str
    vector_store: str
    llm_mode: str
    indexed_chunks: int
    indexed_tickets: int
    extra: dict[str, Any] = Field(default_factory=dict)
