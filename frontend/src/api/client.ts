import type {
  AnalyticsOverview,
  AssistantChatResponse,
  AuditLogEntry,
  KnowledgeDoc,
  Ticket,
  TicketAnalysisResult,
  TicketComment,
  User,
  WeeklySummary,
} from "../types";

const API_BASE = import.meta.env.VITE_API_URL || "/api";

function getToken(): string | null {
  return localStorage.getItem("enterpriseai_token");
}

async function request<T>(path: string, options: RequestInit = {}): Promise<T> {
  const token = getToken();
  const headers = new Headers(options.headers || {});
  if (token) {
    headers.set("Authorization", `Bearer ${token}`);
  }
  if (!(options.body instanceof FormData) && !headers.has("Content-Type")) {
    headers.set("Content-Type", "application/json");
  }

  const resp = await fetch(`${API_BASE}${path}`, { ...options, headers });
  if (!resp.ok) {
    let message =
      resp.status === 500
        ? "Server or proxy error (500). Verify the ASP.NET Core API is running on http://localhost:5050."
        : `Request failed (${resp.status})`;
    try {
      const err = await resp.json();
      message = err.message || err.detail || err.title || message;
    } catch {
      // ignore json parse errors (e.g. Vite proxy ECONNREFUSED 500)
    }
    throw new Error(message);
  }
  if (resp.status === 204) return undefined as T;
  return resp.json() as Promise<T>;
}

export const api = {
  login: (email: string, password: string) =>
    request<{ token: string; user: User }>("/auth/login", {
      method: "POST",
      body: JSON.stringify({ email, password }),
    }),

  register: (fullName: string, email: string, password: string, department: string) =>
    request<{ token: string; user: User }>("/auth/register", {
      method: "POST",
      body: JSON.stringify({ fullName, email, password, department }),
    }),

  me: () => request<User>("/auth/me"),

  chat: (query: string, conversationHistory: { role: "user" | "assistant"; content: string }[]) =>
    request<AssistantChatResponse>("/assistant/chat", {
      method: "POST",
      body: JSON.stringify({ query, conversationHistory }),
    }),

  approveAction: (actionId: string) =>
    request<{ status: string; ticketId: string; ticketCode: string }>(`/assistant/actions/${actionId}/approve`, {
      method: "POST",
    }),

  rejectAction: (actionId: string) =>
    request<{ status: string }>(`/assistant/actions/${actionId}/reject`, {
      method: "POST",
    }),

  listTickets: (params?: { status?: string; priority?: string; search?: string }) => {
    const qs = new URLSearchParams();
    if (params?.status) qs.set("status", params.status);
    if (params?.priority) qs.set("priority", params.priority);
    if (params?.search) qs.set("search", params.search);
    const suffix = qs.toString() ? `?${qs.toString()}` : "";
    return request<Ticket[]>(`/tickets${suffix}`);
  },

  previewTicketAi: (title: string, description: string, department: string) =>
    request<TicketAnalysisResult>("/tickets/preview-ai", {
      method: "POST",
      body: JSON.stringify({ title, description, department }),
    }),

  createTicket: (title: string, description: string, department: string) =>
    request<Ticket>("/tickets", {
      method: "POST",
      body: JSON.stringify({ title, description, department }),
    }),

  updateTicket: (id: string, payload: { status?: string; priority?: string; resolutionNotes?: string }) =>
    request<Ticket>(`/tickets/${id}`, {
      method: "PATCH",
      body: JSON.stringify(payload),
    }),

  addComment: (id: string, body: string) =>
    request<TicketComment>(`/tickets/${id}/comments`, {
      method: "POST",
      body: JSON.stringify({ body }),
    }),

  escalateTicket: (id: string, reason: string) =>
    request<Ticket>(`/tickets/${id}/escalate`, {
      method: "POST",
      body: JSON.stringify({ reason }),
    }),

  listKnowledge: () => request<KnowledgeDoc[]>("/knowledge"),

  uploadKnowledge: (file: File, department: string, accessLevel: string) => {
    const form = new FormData();
    form.append("file", file);
    form.append("department", department);
    form.append("accessLevel", accessLevel);
    return request<KnowledgeDoc>("/knowledge/upload", { method: "POST", body: form });
  },

  deleteKnowledge: (id: string) => request<void>(`/knowledge/${id}`, { method: "DELETE" }),

  getAnalyticsOverview: () => request<AnalyticsOverview>("/analytics/overview"),

  generateWeeklySummary: () =>
    request<WeeklySummary>("/analytics/weekly-summary", { method: "POST" }),

  getAuditLogs: (limit = 50) => request<AuditLogEntry[]>(`/audit-logs?limit=${limit}`),
};
