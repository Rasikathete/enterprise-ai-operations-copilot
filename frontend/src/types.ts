export type UserRole = "Employee" | "SupportAgent" | "Admin";

export interface User {
  id: string;
  fullName: string;
  email: string;
  role: UserRole;
  department: string;
}

export interface TicketComment {
  id: string;
  authorName: string;
  authorRole: string;
  body: string;
  createdAt: string;
}

export interface SimilarTicketMatch {
  ticketId: string;
  title: string;
  category: string;
  resolution: string;
  score: number;
}

export interface Ticket {
  id: string;
  ticketCode: string;
  title: string;
  description: string;
  category: string;
  priority: "Low" | "Medium" | "High" | "Critical";
  status: "Open" | "InProgress" | "Escalated" | "Resolved" | "Closed";
  department: string;
  requesterName: string;
  requesterEmail: string;
  assignedToName?: string;
  aiSummary: string;
  recommendedSolution: string;
  similarTicketsJson: string;
  resolutionNotes: string;
  createdAt: string;
  updatedAt: string;
  resolvedAt?: string;
  comments: TicketComment[];
}

export interface Citation {
  documentId: string;
  documentName: string;
  sectionTitle: string;
  department: string;
  accessLevel: string;
  score: number;
  excerpt: string;
}

export interface PendingAction {
  id: string;
  actionType: string;
  title: string;
  description: string;
  category: string;
  priority: "Low" | "Medium" | "High" | "Critical";
  reason: string;
  status: "Pending" | "Approved" | "Rejected";
  createdTicketId?: string;
  createdAt: string;
}

export interface AssistantChatResponse {
  answer: string;
  grounded: boolean;
  blockedBySecurity: boolean;
  securityFlags: string[];
  citations: Citation[];
  similarTickets: SimilarTicketMatch[];
  pendingAction?: PendingAction;
  modelMode: string;
}

export interface TicketAnalysisResult {
  category: string;
  priority: "Low" | "Medium" | "High" | "Critical";
  summary: string;
  recommendedSolution: string;
  similarTickets: SimilarTicketMatch[];
  confidence: number;
  modelMode: string;
}

export interface KnowledgeDoc {
  id: string;
  documentKey: string;
  fileName: string;
  department: string;
  accessLevel: string;
  chunksCount: number;
  uploadedByName: string;
  createdAt: string;
}

export interface AnalyticsOverview {
  totalTickets: number;
  resolvedTickets: number;
  openTickets: number;
  escalatedTickets: number;
  resolutionRatePercent: number;
  avgResolutionHours: number;
  byCategory: Record<string, number>;
  byDepartment: Record<string, number>;
  byPriority: Record<string, number>;
  topIssues: string[];
}

export interface WeeklySummary {
  summary: string;
  highlights: string[];
  recommendations: string[];
  modelMode: string;
}

export interface AuditLogEntry {
  id: string;
  userEmail: string;
  userRole: string;
  action: string;
  entityType: string;
  entityId: string;
  details: string;
  timestamp: string;
}
