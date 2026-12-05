import React, { useEffect, useState } from "react";
import {
  BookOpen,
  Bot,
  LayoutDashboard,
  LogOut,
  Shield,
  Sparkles,
  Ticket as TicketIcon,
} from "lucide-react";
import { api } from "./api/client";
import { AssistantView } from "./components/AssistantView";
import { DashboardView } from "./components/DashboardView";
import { KnowledgeView } from "./components/KnowledgeView";
import { LoginView } from "./components/LoginView";
import { SecurityAuditView } from "./components/SecurityAuditView";
import { TicketsView } from "./components/TicketsView";
import type { User } from "./types";

type Tab = "dashboard" | "assistant" | "tickets" | "knowledge" | "audit";

export function App() {
  const [user, setUser] = useState<User | null>(null);
  const [checkingAuth, setCheckingAuth] = useState(true);
  const [tab, setTab] = useState<Tab>("assistant");

  useEffect(() => {
    const token = localStorage.getItem("enterpriseai_token");
    if (!token) {
      setCheckingAuth(false);
      return;
    }
    api
      .me()
      .then((u) => {
        setUser(u);
        if (u.role === "Admin") setTab("dashboard");
      })
      .catch(() => localStorage.removeItem("enterpriseai_token"))
      .finally(() => setCheckingAuth(false));
  }, []);

  const handleAuthenticated = (token: string, u: User) => {
    localStorage.setItem("enterpriseai_token", token);
    setUser(u);
    setTab(u.role === "Admin" ? "dashboard" : "assistant");
  };

  const handleLogout = () => {
    localStorage.removeItem("enterpriseai_token");
    setUser(null);
  };

  if (checkingAuth) {
    return (
      <div className="min-h-screen flex items-center justify-center text-sm text-slate-500">
        Initializing EnterpriseAI workspace...
      </div>
    );
  }

  if (!user) {
    return <LoginView onAuthenticated={handleAuthenticated} />;
  }

  const navItems: { id: Tab; label: string; icon: React.ReactNode; adminOnly?: boolean }[] = [
    { id: "dashboard", label: "Analytics Dashboard", icon: <LayoutDashboard className="w-4 h-4" /> },
    { id: "assistant", label: "AI Assistant", icon: <Bot className="w-4 h-4" /> },
    { id: "tickets", label: "Ticket Management", icon: <TicketIcon className="w-4 h-4" /> },
    { id: "knowledge", label: "Knowledge Base", icon: <BookOpen className="w-4 h-4" /> },
    { id: "audit", label: "Security & Audit", icon: <Shield className="w-4 h-4" />, adminOnly: true },
  ];

  return (
    <div className="min-h-screen flex bg-slate-50">
      {/* Sidebar */}
      <aside className="w-64 bg-slate-950 text-slate-200 flex flex-col justify-between shrink-0">
        <div>
          <div className="px-5 py-5 border-b border-slate-800 flex items-center gap-2.5">
            <div className="p-2 rounded-xl bg-indigo-600 text-white">
              <Sparkles className="w-5 h-5" />
            </div>
            <div>
              <div className="font-bold text-white text-sm tracking-tight">EnterpriseAI</div>
              <div className="text-[11px] text-slate-400">Operations Copilot</div>
            </div>
          </div>

          <nav className="p-3 space-y-1">
            {navItems
              .filter((item) => !item.adminOnly || user.role === "Admin")
              .map((item) => (
                <button
                  key={item.id}
                  onClick={() => setTab(item.id)}
                  className={`w-full flex items-center gap-3 px-3.5 py-2.5 rounded-xl text-sm font-medium transition ${
                    tab === item.id
                      ? "bg-indigo-600 text-white shadow-sm"
                      : "text-slate-300 hover:bg-slate-900 hover:text-white"
                  }`}
                >
                  {item.icon}
                  {item.label}
                </button>
              ))}
          </nav>
        </div>

        <div className="p-4 border-t border-slate-800 space-y-3">
          <div className="p-3 rounded-xl bg-slate-900 border border-slate-800">
            <div className="text-xs font-bold text-white truncate">{user.fullName}</div>
            <div className="text-[11px] text-slate-400 truncate">{user.email}</div>
            <div className="mt-1.5 inline-block text-[10px] px-2 py-0.5 rounded bg-indigo-500/20 text-indigo-300 font-semibold">
              {user.role} • {user.department}
            </div>
          </div>
          <button
            onClick={handleLogout}
            className="w-full flex items-center justify-center gap-2 px-3 py-2 rounded-xl text-xs font-semibold text-slate-300 hover:bg-slate-900 hover:text-white transition"
          >
            <LogOut className="w-4 h-4" />
            Sign Out
          </button>
        </div>
      </aside>

      {/* Main Content */}
      <main className="flex-1 p-6 md:p-8 overflow-y-auto">
        {tab === "dashboard" && <DashboardView user={user} />}
        {tab === "assistant" && <AssistantView user={user} />}
        {tab === "tickets" && <TicketsView user={user} />}
        {tab === "knowledge" && <KnowledgeView user={user} />}
        {tab === "audit" && user.role === "Admin" && <SecurityAuditView />}
      </main>
    </div>
  );
}

export default App;
