import React, { useEffect, useState } from "react";
import { Database, FileText, Lock, Trash2, UploadCloud } from "lucide-react";
import { api } from "../api/client";
import type { KnowledgeDoc, User } from "../types";

export const KnowledgeView: React.FC<{ user: User }> = ({ user }) => {
  const [docs, setDocs] = useState<KnowledgeDoc[]>([]);
  const [file, setFile] = useState<File | null>(null);
  const [department, setDepartment] = useState("IT");
  const [accessLevel, setAccessLevel] = useState("AllEmployees");
  const [uploading, setUploading] = useState(false);
  const [message, setMessage] = useState<string | null>(null);

  const load = () => api.listKnowledge().then(setDocs);

  useEffect(() => {
    load();
  }, []);

  const canManage = user.role === "Admin" || user.role === "SupportAgent";

  const handleUpload = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!file) return;
    setUploading(true);
    setMessage(null);
    try {
      const created = await api.uploadKnowledge(file, department, accessLevel);
      setMessage(`Indexed "${created.fileName}" into ${created.chunksCount} vector chunks.`);
      setFile(null);
      await load();
    } catch (err) {
      setMessage(err instanceof Error ? err.message : "Upload failed");
    } finally {
      setUploading(false);
    }
  };

  const handleDelete = async (id: string) => {
    await api.deleteKnowledge(id);
    await load();
  };

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900">Knowledge Base Management (RAG)</h1>
        <p className="text-sm text-slate-500">
          Upload PDF, DOCX, TXT, or Markdown enterprise documents into the RBAC-protected vector database
        </p>
      </div>

      {canManage && (
        <form
          onSubmit={handleUpload}
          className="bg-white rounded-2xl border border-slate-200 p-6 shadow-sm space-y-4"
        >
          <div className="flex items-center gap-2 text-sm font-bold text-slate-900">
            <UploadCloud className="w-5 h-5 text-indigo-600" />
            Ingest New Enterprise Document
          </div>
          <div className="grid md:grid-cols-4 gap-3 items-end">
            <div className="md:col-span-2">
              <label className="block text-xs font-semibold text-slate-600 mb-1">
                Document (.pdf, .docx, .txt, .md)
              </label>
              <input
                type="file"
                accept=".pdf,.docx,.txt,.md"
                onChange={(e) => setFile(e.target.files?.[0] || null)}
                className="w-full text-xs border border-slate-300 rounded-lg p-2 bg-slate-50"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-600 mb-1">Department</label>
              <select
                value={department}
                onChange={(e) => setDepartment(e.target.value)}
                className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white"
              >
                <option>IT</option>
                <option>HR</option>
                <option>Finance</option>
                <option>Security</option>
                <option>General</option>
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-600 mb-1">Access Scope</label>
              <select
                value={accessLevel}
                onChange={(e) => setAccessLevel(e.target.value)}
                className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white"
              >
                <option value="AllEmployees">AllEmployees</option>
                <option value="DepartmentOnly">DepartmentOnly</option>
                {user.role === "Admin" && <option value="AdminOnly">AdminOnly</option>}
              </select>
            </div>
          </div>
          <div className="flex items-center justify-between">
            <span className="text-xs text-slate-500">
              {message || "Chunks are section-tagged and embedded for cited retrieval."}
            </span>
            <button
              type="submit"
              disabled={!file || uploading}
              className="px-4 py-2 rounded-xl bg-indigo-600 hover:bg-indigo-700 text-white text-sm font-semibold disabled:opacity-50"
            >
              {uploading ? "Chunking & Embedding..." : "Upload & Index"}
            </button>
          </div>
        </form>
      )}

      <div className="grid md:grid-cols-2 lg:grid-cols-3 gap-4">
        {docs.map((d) => (
          <div
            key={d.id}
            className="bg-white rounded-2xl border border-slate-200 p-5 shadow-sm flex flex-col justify-between gap-3"
          >
            <div>
              <div className="flex items-start justify-between gap-2">
                <div className="p-2 rounded-xl bg-indigo-50 text-indigo-600">
                  <FileText className="w-5 h-5" />
                </div>
                <span
                  className={`inline-flex items-center gap-1 text-[11px] px-2 py-0.5 rounded-full font-semibold ${
                    d.accessLevel === "AdminOnly"
                      ? "bg-rose-100 text-rose-800"
                      : "bg-emerald-100 text-emerald-800"
                  }`}
                >
                  {d.accessLevel === "AdminOnly" && <Lock className="w-3 h-3" />}
                  {d.accessLevel}
                </span>
              </div>
              <h3 className="font-bold text-slate-900 text-sm mt-3 break-all">{d.fileName}</h3>
              <div className="text-xs text-slate-500 mt-1">
                Dept: <span className="font-semibold text-slate-700">{d.department}</span> • By {d.uploadedByName}
              </div>
            </div>

            <div className="pt-3 border-t border-slate-100 flex items-center justify-between text-xs">
              <span className="inline-flex items-center gap-1 text-slate-600 font-medium">
                <Database className="w-3.5 h-3.5 text-indigo-500" />
                {d.chunksCount} vector chunks
              </span>
              {canManage && (d.accessLevel !== "AdminOnly" || user.role === "Admin") && (
                <button
                  onClick={() => handleDelete(d.id)}
                  className="text-rose-600 hover:text-rose-800 inline-flex items-center gap-1 font-semibold"
                >
                  <Trash2 className="w-3.5 h-3.5" />
                  Remove
                </button>
              )}
            </div>
          </div>
        ))}
      </div>
    </div>
  );
};
