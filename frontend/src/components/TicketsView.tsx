import React, { useEffect, useState } from "react";
import {
  AlertOctagon,
  MessageSquare,
  Plus,
  Search,
  Sparkles,
  X,
} from "lucide-react";
import { api } from "../api/client";
import type { SimilarTicketMatch, Ticket, TicketAnalysisResult, User } from "../types";

export const TicketsView: React.FC<{ user: User }> = ({ user }) => {
  const [tickets, setTickets] = useState<Ticket[]>([]);
  const [statusFilter, setStatusFilter] = useState("All");
  const [search, setSearch] = useState("");
  const [selected, setSelected] = useState<Ticket | null>(null);
  const [showCreate, setShowCreate] = useState(false);

  // Create modal state
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [department, setDepartment] = useState(user.department);
  const [aiPreview, setAiPreview] = useState<TicketAnalysisResult | null>(null);
  const [submitting, setSubmitting] = useState(false);

  // Drawer interactions
  const [commentBody, setCommentBody] = useState("");
  const [escalateReason, setEscalateReason] = useState("");

  const loadTickets = async () => {
    const data = await api.listTickets({ status: statusFilter, search });
    setTickets(data);
    if (selected) {
      const updated = data.find((t) => t.id === selected.id);
      if (updated) setSelected(updated);
    }
  };

  useEffect(() => {
    loadTickets();
  }, [statusFilter]);

  const handlePreviewAi = async () => {
    if (title.trim().length < 4 || description.trim().length < 10) return;
    const res = await api.previewTicketAi(title, description, department);
    setAiPreview(res);
  };

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    setSubmitting(true);
    try {
      await api.createTicket(title, description, department);
      setTitle("");
      setDescription("");
      setAiPreview(null);
      setShowCreate(false);
      await loadTickets();
    } finally {
      setSubmitting(false);
    }
  };

  const handleStatusChange = async (ticketId: string, status: string) => {
    await api.updateTicket(ticketId, { status });
    await loadTickets();
  };

  const handleAddComment = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selected || !commentBody.trim()) return;
    await api.addComment(selected.id, commentBody);
    setCommentBody("");
    await loadTickets();
  };

  const handleEscalate = async () => {
    if (!selected || !escalateReason.trim()) return;
    await api.escalateTicket(selected.id, escalateReason);
    setEscalateReason("");
    await loadTickets();
  };

  const parseSimilar = (json: string): SimilarTicketMatch[] => {
    try {
      return JSON.parse(json) as SimilarTicketMatch[];
    } catch {
      return [];
    }
  };

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">AI-Powered Ticket Management</h1>
          <p className="text-sm text-slate-500">
            Auto-categorization, priority prediction, semantic ticket matching &amp; escalation workflows
          </p>
        </div>
        <button
          onClick={() => setShowCreate(true)}
          className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl bg-indigo-600 hover:bg-indigo-700 text-white text-sm font-semibold shadow-sm"
        >
          <Plus className="w-4 h-4" />
          New Support Ticket
        </button>
      </div>

      {/* Filters */}
      <div className="bg-white rounded-2xl border border-slate-200 p-4 flex flex-wrap items-center gap-3 shadow-sm">
        <div className="relative flex-1 min-w-[220px]">
          <Search className="w-4 h-4 text-slate-400 absolute left-3 top-2.5" />
          <input
            type="text"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            onKeyDown={(e) => e.key === "Enter" && loadTickets()}
            placeholder="Search tickets by code, title, or description..."
            className="w-full pl-9 pr-3 py-2 text-sm border border-slate-300 rounded-lg outline-none focus:ring-2 focus:ring-indigo-500"
          />
        </div>
        <select
          value={statusFilter}
          onChange={(e) => setStatusFilter(e.target.value)}
          className="px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white"
        >
          <option value="All">All Statuses</option>
          <option value="Open">Open</option>
          <option value="InProgress">In Progress</option>
          <option value="Escalated">Escalated</option>
          <option value="Resolved">Resolved</option>
        </select>
        <button
          onClick={loadTickets}
          className="px-4 py-2 text-sm font-semibold rounded-lg bg-slate-100 hover:bg-slate-200 text-slate-700"
        >
          Apply
        </button>
      </div>

      {/* Table */}
      <div className="bg-white rounded-2xl border border-slate-200 shadow-sm overflow-x-auto">
        <table className="w-full text-left border-collapse">
          <thead>
            <tr className="border-b border-slate-200 bg-slate-50 text-[11px] font-semibold uppercase tracking-wider text-slate-500">
              <th className="py-3 px-4">Code</th>
              <th className="py-3 px-4">Title &amp; AI Summary</th>
              <th className="py-3 px-4">Category</th>
              <th className="py-3 px-4">Priority</th>
              <th className="py-3 px-4">Status</th>
              <th className="py-3 px-4">Department</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-100 text-sm">
            {tickets.map((t) => (
              <tr
                key={t.id}
                onClick={() => setSelected(t)}
                className="hover:bg-indigo-50/40 cursor-pointer transition"
              >
                <td className="py-3.5 px-4 font-mono text-xs font-bold text-indigo-700">
                  {t.ticketCode}
                </td>
                <td className="py-3.5 px-4">
                  <div className="font-semibold text-slate-900">{t.title}</div>
                  <div className="text-xs text-slate-500 line-clamp-1">{t.aiSummary}</div>
                </td>
                <td className="py-3.5 px-4 text-xs font-medium text-slate-700">{t.category}</td>
                <td className="py-3.5 px-4">
                  <PriorityBadge priority={t.priority} />
                </td>
                <td className="py-3.5 px-4">
                  <StatusBadge status={t.status} />
                </td>
                <td className="py-3.5 px-4 text-xs text-slate-600">{t.department}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      {/* Create Ticket Modal */}
      {showCreate && (
        <div className="fixed inset-0 bg-slate-900/50 z-50 flex items-center justify-center p-4">
          <div className="bg-white rounded-2xl max-w-2xl w-full p-6 shadow-2xl space-y-4">
            <div className="flex items-center justify-between">
              <h2 className="text-lg font-bold text-slate-900">Create Support Ticket</h2>
              <button onClick={() => setShowCreate(false)} className="text-slate-400 hover:text-slate-700">
                <X className="w-5 h-5" />
              </button>
            </div>
            <form onSubmit={handleCreate} className="space-y-4">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Title</label>
                <input
                  required
                  minLength={4}
                  value={title}
                  onChange={(e) => setTitle(e.target.value)}
                  placeholder="e.g., VPN authentication timeout on macOS"
                  className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg"
                />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Description</label>
                <textarea
                  required
                  minLength={10}
                  rows={4}
                  value={description}
                  onChange={(e) => setDescription(e.target.value)}
                  placeholder="Describe the error, steps taken, and urgency..."
                  className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg"
                />
              </div>
              <div className="flex items-center justify-between gap-3">
                <select
                  value={department}
                  onChange={(e) => setDepartment(e.target.value)}
                  className="px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white"
                >
                  <option>Engineering</option>
                  <option>Product</option>
                  <option>Finance</option>
                  <option>HR</option>
                  <option>Sales</option>
                  <option>IT</option>
                </select>
                <button
                  type="button"
                  onClick={handlePreviewAi}
                  className="inline-flex items-center gap-1.5 px-3 py-2 rounded-lg bg-indigo-50 text-indigo-700 text-xs font-semibold hover:bg-indigo-100"
                >
                  <Sparkles className="w-3.5 h-3.5" />
                  Preview AI Triage
                </button>
              </div>

              {aiPreview && (
                <div className="p-3.5 rounded-xl bg-indigo-50 border border-indigo-200 text-xs space-y-1.5">
                  <div className="font-bold text-indigo-900">
                    AI Triage Prediction: {aiPreview.category} • {aiPreview.priority} Priority (Confidence {(aiPreview.confidence * 100).toFixed(0)}%)
                  </div>
                  <div className="text-slate-700">{aiPreview.recommendedSolution}</div>
                </div>
              )}

              <div className="flex justify-end gap-2 pt-2">
                <button
                  type="button"
                  onClick={() => setShowCreate(false)}
                  className="px-4 py-2 text-sm font-semibold text-slate-600 hover:bg-slate-100 rounded-lg"
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={submitting}
                  className="px-4 py-2 text-sm font-semibold bg-indigo-600 hover:bg-indigo-700 text-white rounded-lg"
                >
                  {submitting ? "Submitting..." : "Submit Ticket"}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Detail Slide-Over Drawer */}
      {selected && (
        <div className="fixed inset-0 bg-slate-900/40 z-50 flex justify-end">
          <div className="bg-white w-full max-w-xl h-full overflow-y-auto p-6 shadow-2xl space-y-5">
            <div className="flex items-start justify-between gap-3">
              <div>
                <div className="text-xs font-mono font-bold text-indigo-600">{selected.ticketCode}</div>
                <h2 className="text-lg font-bold text-slate-900 mt-0.5">{selected.title}</h2>
                <div className="text-xs text-slate-500 mt-1">
                  Requester: {selected.requesterName} ({selected.department})
                </div>
              </div>
              <button onClick={() => setSelected(null)} className="text-slate-400 hover:text-slate-700">
                <X className="w-5 h-5" />
              </button>
            </div>

            <div className="flex flex-wrap gap-2">
              <PriorityBadge priority={selected.priority} />
              <StatusBadge status={selected.status} />
              <span className="text-xs px-2.5 py-0.5 rounded-full bg-slate-100 text-slate-700 font-medium">
                {selected.category}
              </span>
            </div>

            <div className="p-3.5 rounded-xl bg-slate-50 border border-slate-200 text-sm text-slate-700">
              {selected.description}
            </div>

            {/* AI Intelligence Card */}
            <div className="p-4 rounded-xl bg-indigo-50/70 border border-indigo-200 space-y-2">
              <div className="flex items-center gap-1.5 text-xs font-bold text-indigo-900">
                <Sparkles className="w-4 h-4 text-indigo-600" />
                AI Summary &amp; Recommended Solution
              </div>
              <div className="text-xs text-slate-700">{selected.aiSummary}</div>
              <div className="text-xs font-medium text-indigo-950 bg-white p-2.5 rounded-lg border border-indigo-100">
                {selected.recommendedSolution}
              </div>
              {parseSimilar(selected.similarTicketsJson).length > 0 && (
                <div className="text-[11px] text-indigo-800 pt-1">
                  <span className="font-semibold">Similar Tickets:</span>{" "}
                  {parseSimilar(selected.similarTicketsJson)
                    .map((s) => `${s.ticketId} (${(s.score * 100).toFixed(0)}%)`)
                    .join(", ")}
                </div>
              )}
            </div>

            {/* Agent Controls */}
            {(user.role === "Admin" || user.role === "SupportAgent") && (
              <div className="flex flex-wrap items-center gap-2">
                <span className="text-xs font-semibold text-slate-600">Update Status:</span>
                {["Open", "InProgress", "Resolved", "Closed"].map((st) => (
                  <button
                    key={st}
                    onClick={() => handleStatusChange(selected.id, st)}
                    className={`px-2.5 py-1 rounded-lg text-xs font-semibold border ${
                      selected.status === st
                        ? "bg-indigo-600 text-white border-indigo-600"
                        : "bg-white text-slate-700 border-slate-300 hover:bg-slate-50"
                    }`}
                  >
                    {st}
                  </button>
                ))}
              </div>
            )}

            {/* Escalation Box */}
            {selected.status !== "Escalated" && selected.status !== "Resolved" && (
              <div className="p-3.5 rounded-xl bg-amber-50 border border-amber-200 space-y-2">
                <div className="flex items-center gap-1.5 text-xs font-bold text-amber-900">
                  <AlertOctagon className="w-4 h-4 text-amber-600" />
                  Escalate to Human Specialist
                </div>
                <div className="flex gap-2">
                  <input
                    value={escalateReason}
                    onChange={(e) => setEscalateReason(e.target.value)}
                    placeholder="Reason for escalation..."
                    className="flex-1 px-3 py-1.5 text-xs border border-amber-300 rounded-lg bg-white"
                  />
                  <button
                    onClick={handleEscalate}
                    className="px-3 py-1.5 rounded-lg bg-amber-600 hover:bg-amber-700 text-white text-xs font-semibold"
                  >
                    Escalate
                  </button>
                </div>
              </div>
            )}

            {/* Comments */}
            <div className="space-y-3 pt-2 border-t border-slate-200">
              <div className="flex items-center gap-1.5 text-xs font-bold text-slate-700 uppercase">
                <MessageSquare className="w-3.5 h-3.5" />
                Activity &amp; Comments ({selected.comments.length})
              </div>
              <div className="space-y-2">
                {selected.comments.map((c) => (
                  <div key={c.id} className="p-3 rounded-xl bg-slate-50 border border-slate-200 text-xs">
                    <div className="font-semibold text-slate-800">
                      {c.authorName} <span className="text-slate-400">({c.authorRole})</span>
                    </div>
                    <div className="text-slate-700 mt-1">{c.body}</div>
                  </div>
                ))}
              </div>
              <form onSubmit={handleAddComment} className="flex gap-2">
                <input
                  value={commentBody}
                  onChange={(e) => setCommentBody(e.target.value)}
                  placeholder="Write a comment..."
                  className="flex-1 px-3 py-2 text-xs border border-slate-300 rounded-lg"
                />
                <button
                  type="submit"
                  className="px-3 py-2 rounded-lg bg-slate-900 text-white text-xs font-semibold"
                >
                  Post
                </button>
              </form>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};

const PriorityBadge: React.FC<{ priority: string }> = ({ priority }) => {
  const styles: Record<string, string> = {
    Critical: "bg-rose-100 text-rose-800",
    High: "bg-amber-100 text-amber-800",
    Medium: "bg-sky-100 text-sky-800",
    Low: "bg-slate-100 text-slate-700",
  };
  return (
    <span className={`text-[11px] px-2 py-0.5 rounded-full font-semibold ${styles[priority] || styles.Low}`}>
      {priority}
    </span>
  );
};

const StatusBadge: React.FC<{ status: string }> = ({ status }) => {
  const styles: Record<string, string> = {
    Open: "bg-indigo-100 text-indigo-800",
    InProgress: "bg-sky-100 text-sky-800",
    Escalated: "bg-rose-100 text-rose-800",
    Resolved: "bg-emerald-100 text-emerald-800",
    Closed: "bg-slate-200 text-slate-700",
  };
  return (
    <span className={`text-[11px] px-2 py-0.5 rounded-full font-semibold ${styles[status] || styles.Open}`}>
      {status}
    </span>
  );
};
