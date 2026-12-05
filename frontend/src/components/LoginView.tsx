import React, { useState } from "react";
import { ShieldCheck, Sparkles, Lock, Mail, User as UserIcon, Building2 } from "lucide-react";
import { api } from "../api/client";
import type { User } from "../types";

interface Props {
  onAuthenticated: (token: string, user: User) => void;
}

const DEMO_USERS = [
  { label: "Admin", email: "admin@enterprise.ai", role: "Full RBAC + Audit + SecOps Docs" },
  { label: "Support Agent", email: "agent@enterprise.ai", role: "Triage + KB Upload + Escalations" },
  { label: "Employee", email: "employee@enterprise.ai", role: "AI Assistant + Own Tickets" },
];

export const LoginView: React.FC<Props> = ({ onAuthenticated }) => {
  const [mode, setMode] = useState<"login" | "register">("login");
  const [fullName, setFullName] = useState("");
  const [email, setEmail] = useState("admin@enterprise.ai");
  const [password, setPassword] = useState("Password123!");
  const [department, setDepartment] = useState("Engineering");
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setLoading(true);
    try {
      const res =
        mode === "login"
          ? await api.login(email, password)
          : await api.register(fullName, email, password, department);
      onAuthenticated(res.token, res.user);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Authentication failed");
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="min-h-screen bg-slate-950 flex items-center justify-center p-4">
      <div className="max-w-5xl w-full grid md:grid-cols-2 bg-white rounded-2xl overflow-hidden shadow-2xl border border-slate-800">
        {/* Left Hero */}
        <div className="bg-gradient-to-br from-slate-900 via-indigo-950 to-slate-900 text-white p-8 md:p-10 flex flex-col justify-between">
          <div>
            <div className="inline-flex items-center gap-2 px-3 py-1 rounded-full bg-indigo-500/20 border border-indigo-400/30 text-indigo-200 text-xs font-medium mb-6">
              <Sparkles className="w-3.5 h-3.5" />
              EnterpriseAI Operations Copilot
            </div>
            <h1 className="text-3xl font-bold tracking-tight leading-tight">
              Intelligent Business Operations &amp; Support Platform
            </h1>
            <p className="mt-4 text-slate-300 text-sm leading-relaxed">
              Unifying ASP.NET Core enterprise orchestration, Python FastAPI RAG intelligence, and
              role-based knowledge retrieval for 2,000+ employee organizations.
            </p>
          </div>

          <div className="mt-8 space-y-3">
            <div className="text-xs uppercase tracking-wider text-slate-400 font-semibold">
              Quick-Fill Demo Personas (Password123!)
            </div>
            <div className="space-y-2">
              {DEMO_USERS.map((demo) => (
                <button
                  key={demo.email}
                  type="button"
                  onClick={() => {
                    setMode("login");
                    setEmail(demo.email);
                    setPassword("Password123!");
                  }}
                  className="w-full text-left p-3 rounded-xl bg-white/5 hover:bg-white/10 border border-white/10 transition flex items-center justify-between"
                >
                  <div>
                    <div className="text-sm font-semibold text-white">{demo.label}</div>
                    <div className="text-xs text-slate-300">{demo.email}</div>
                  </div>
                  <span className="text-[11px] px-2 py-0.5 rounded bg-indigo-500/30 text-indigo-200">
                    {demo.role}
                  </span>
                </button>
              ))}
            </div>
          </div>
        </div>

        {/* Right Form */}
        <div className="p-8 md:p-10 flex flex-col justify-center">
          <div className="flex items-center justify-between mb-6">
            <div>
              <h2 className="text-2xl font-bold text-slate-900">
                {mode === "login" ? "Sign in to Workspace" : "Create Employee Account"}
              </h2>
              <p className="text-sm text-slate-500 mt-1">
                JWT-authenticated, role-based access control
              </p>
            </div>
            <ShieldCheck className="w-8 h-8 text-indigo-600" />
          </div>

          {error && (
            <div className="mb-4 p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-700 text-sm">
              {error}
            </div>
          )}

          <form onSubmit={handleSubmit} className="space-y-4">
            {mode === "register" && (
              <>
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Full Name</label>
                  <div className="relative">
                    <UserIcon className="w-4 h-4 text-slate-400 absolute left-3 top-3" />
                    <input
                      type="text"
                      required
                      value={fullName}
                      onChange={(e) => setFullName(e.target.value)}
                      placeholder="Alex Rivera"
                      className="w-full pl-9 pr-3 py-2.5 text-sm border border-slate-300 rounded-lg focus:ring-2 focus:ring-indigo-500 focus:border-indigo-500 outline-none"
                    />
                  </div>
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Department</label>
                  <div className="relative">
                    <Building2 className="w-4 h-4 text-slate-400 absolute left-3 top-3" />
                    <select
                      value={department}
                      onChange={(e) => setDepartment(e.target.value)}
                      className="w-full pl-9 pr-3 py-2.5 text-sm border border-slate-300 rounded-lg focus:ring-2 focus:ring-indigo-500 outline-none bg-white"
                    >
                      <option>Engineering</option>
                      <option>Product</option>
                      <option>Finance</option>
                      <option>HR</option>
                      <option>Sales</option>
                      <option>IT</option>
                    </select>
                  </div>
                </div>
              </>
            )}

            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Work Email</label>
              <div className="relative">
                <Mail className="w-4 h-4 text-slate-400 absolute left-3 top-3" />
                <input
                  type="email"
                  required
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  className="w-full pl-9 pr-3 py-2.5 text-sm border border-slate-300 rounded-lg focus:ring-2 focus:ring-indigo-500 focus:border-indigo-500 outline-none"
                />
              </div>
            </div>

            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Password</label>
              <div className="relative">
                <Lock className="w-4 h-4 text-slate-400 absolute left-3 top-3" />
                <input
                  type="password"
                  required
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  className="w-full pl-9 pr-3 py-2.5 text-sm border border-slate-300 rounded-lg focus:ring-2 focus:ring-indigo-500 focus:border-indigo-500 outline-none"
                />
              </div>
            </div>

            <button
              type="submit"
              disabled={loading}
              className="w-full py-2.5 px-4 rounded-lg bg-indigo-600 hover:bg-indigo-700 text-white font-semibold text-sm transition disabled:opacity-60 shadow-sm"
            >
              {loading ? "Authenticating..." : mode === "login" ? "Sign In" : "Create Account"}
            </button>
          </form>

          <div className="mt-6 text-center text-sm text-slate-500">
            {mode === "login" ? (
              <>
                New employee?{" "}
                <button
                  type="button"
                  onClick={() => setMode("register")}
                  className="text-indigo-600 font-semibold hover:underline"
                >
                  Register here
                </button>
              </>
            ) : (
              <>
                Already registered?{" "}
                <button
                  type="button"
                  onClick={() => setMode("login")}
                  className="text-indigo-600 font-semibold hover:underline"
                >
                  Sign in
                </button>
              </>
            )}
          </div>
        </div>
      </div>
    </div>
  );
};
