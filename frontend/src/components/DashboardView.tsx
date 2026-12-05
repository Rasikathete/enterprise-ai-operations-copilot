import React, { useEffect, useState } from "react";
import {
  Activity,
  AlertTriangle,
  CheckCircle2,
  Clock,
  Sparkles,
  Ticket as TicketIcon,
} from "lucide-react";
import { api } from "../api/client";
import type { AnalyticsOverview, User, WeeklySummary } from "../types";

interface Props {
  user: User;
}

export const DashboardView: React.FC<Props> = ({ user }) => {
  const [overview, setOverview] = useState<AnalyticsOverview | null>(null);
  const [weekly, setWeekly] = useState<WeeklySummary | null>(null);
  const [loadingSummary, setLoadingSummary] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    api
      .getAnalyticsOverview()
      .then(setOverview)
      .catch((e) => setError(e.message));
  }, []);

  const handleGenerateSummary = async () => {
    setLoadingSummary(true);
    try {
      const res = await api.generateWeeklySummary();
      setWeekly(res);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to generate weekly summary");
    } finally {
      setLoadingSummary(false);
    }
  };

  if (error) {
    return (
      <div className="p-4 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm">
        {error}
      </div>
    );
  }

  if (!overview) {
    return <div className="text-sm text-slate-500 p-6">Loading operational metrics...</div>;
  }

  const maxCat = Math.max(1, ...Object.values(overview.byCategory));
  const maxDept = Math.max(1, ...Object.values(overview.byDepartment));

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Business Operations Dashboard</h1>
          <p className="text-sm text-slate-500">
            Real-time service desk telemetry, SLA performance, and AI operational insights
          </p>
        </div>
        {(user.role === "Admin" || user.role === "SupportAgent") && (
          <button
            onClick={handleGenerateSummary}
            disabled={loadingSummary}
            className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl bg-indigo-600 hover:bg-indigo-700 text-white text-sm font-semibold shadow-sm transition disabled:opacity-60"
          >
            <Sparkles className="w-4 h-4" />
            {loadingSummary ? "Synthesizing..." : "Generate AI Weekly Summary"}
          </button>
        )}
      </div>

      {/* KPI Cards */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        <KpiCard
          title="Total Tickets"
          value={overview.totalTickets.toString()}
          sub={`${overview.openTickets} active open`}
          icon={<TicketIcon className="w-5 h-5 text-indigo-600" />}
          accent="bg-indigo-50"
        />
        <KpiCard
          title="Resolution Rate"
          value={`${overview.resolutionRatePercent}%`}
          sub={`${overview.resolvedTickets} resolved tickets`}
          icon={<CheckCircle2 className="w-5 h-5 text-emerald-600" />}
          accent="bg-emerald-50"
        />
        <KpiCard
          title="Avg Resolution Time"
          value={`${overview.avgResolutionHours}h`}
          sub="Across resolved incidents"
          icon={<Clock className="w-5 h-5 text-sky-600" />}
          accent="bg-sky-50"
        />
        <KpiCard
          title="Active Escalations"
          value={overview.escalatedTickets.toString()}
          sub="Human agent intervention"
          icon={<AlertTriangle className="w-5 h-5 text-amber-600" />}
          accent="bg-amber-50"
        />
      </div>

      {/* AI Weekly Summary Banner */}
      {weekly && (
        <div className="bg-gradient-to-r from-indigo-950 to-slate-900 text-white rounded-2xl p-6 shadow-md border border-indigo-800/40">
          <div className="flex items-center justify-between mb-3">
            <div className="flex items-center gap-2 text-indigo-300 text-xs font-semibold uppercase tracking-wider">
              <Sparkles className="w-4 h-4" />
              AI Weekly Operational Summary ({weekly.modelMode})
            </div>
          </div>
          <p className="text-sm text-slate-100 leading-relaxed mb-4">{weekly.summary}</p>
          <div className="grid md:grid-cols-2 gap-4">
            <div className="bg-white/5 rounded-xl p-4 border border-white/10">
              <h3 className="text-xs font-semibold uppercase tracking-wider text-emerald-300 mb-2">
                Key Highlights
              </h3>
              <ul className="space-y-1.5 text-xs text-slate-200">
                {weekly.highlights.map((h, i) => (
                  <li key={i}>• {h}</li>
                ))}
              </ul>
            </div>
            <div className="bg-white/5 rounded-xl p-4 border border-white/10">
              <h3 className="text-xs font-semibold uppercase tracking-wider text-amber-300 mb-2">
                Recommended Actions
              </h3>
              <ul className="space-y-1.5 text-xs text-slate-200">
                {weekly.recommendations.map((r, i) => (
                  <li key={i}>• {r}</li>
                ))}
              </ul>
            </div>
          </div>
        </div>
      )}

      {/* Charts */}
      <div className="grid lg:grid-cols-2 gap-6">
        <div className="bg-white rounded-2xl border border-slate-200 p-6 shadow-sm">
          <div className="flex items-center justify-between mb-4">
            <h2 className="text-base font-bold text-slate-900">Tickets by AI Category</h2>
            <Activity className="w-4 h-4 text-slate-400" />
          </div>
          <div className="space-y-3">
            {Object.entries(overview.byCategory).map(([cat, count]) => (
              <div key={cat}>
                <div className="flex justify-between text-xs font-medium text-slate-700 mb-1">
                  <span>{cat}</span>
                  <span>{count}</span>
                </div>
                <div className="h-2.5 bg-slate-100 rounded-full overflow-hidden">
                  <div
                    className="h-full bg-indigo-600 rounded-full transition-all"
                    style={{ width: `${(count / maxCat) * 100}%` }}
                  />
                </div>
              </div>
            ))}
          </div>
        </div>

        <div className="bg-white rounded-2xl border border-slate-200 p-6 shadow-sm">
          <div className="flex items-center justify-between mb-4">
            <h2 className="text-base font-bold text-slate-900">Department Distribution</h2>
            <span className="text-xs text-slate-500">2,000-employee org view</span>
          </div>
          <div className="space-y-3">
            {Object.entries(overview.byDepartment).map(([dept, count]) => (
              <div key={dept}>
                <div className="flex justify-between text-xs font-medium text-slate-700 mb-1">
                  <span>{dept}</span>
                  <span>{count}</span>
                </div>
                <div className="h-2.5 bg-slate-100 rounded-full overflow-hidden">
                  <div
                    className="h-full bg-emerald-500 rounded-full transition-all"
                    style={{ width: `${(count / maxDept) * 100}%` }}
                  />
                </div>
              </div>
            ))}
          </div>
        </div>
      </div>

      {/* Recent Issues */}
      <div className="bg-white rounded-2xl border border-slate-200 p-6 shadow-sm">
        <h2 className="text-base font-bold text-slate-900 mb-3">Latest Operational Requests</h2>
        <div className="divide-y divide-slate-100">
          {overview.topIssues.map((issue, idx) => (
            <div key={idx} className="py-2.5 text-sm text-slate-700 flex items-center gap-2">
              <span className="w-2 h-2 rounded-full bg-indigo-500" />
              {issue}
            </div>
          ))}
        </div>
      </div>
    </div>
  );
};

const KpiCard: React.FC<{
  title: string;
  value: string;
  sub: string;
  icon: React.ReactNode;
  accent: string;
}> = ({ title, value, sub, icon, accent }) => (
  <div className="bg-white rounded-2xl border border-slate-200 p-5 shadow-sm flex items-start justify-between">
    <div>
      <div className="text-xs font-semibold text-slate-500 uppercase tracking-wider">{title}</div>
      <div className="text-2xl font-bold text-slate-900 mt-1">{value}</div>
      <div className="text-xs text-slate-500 mt-1">{sub}</div>
    </div>
    <div className={`p-2.5 rounded-xl ${accent}`}>{icon}</div>
  </div>
);
