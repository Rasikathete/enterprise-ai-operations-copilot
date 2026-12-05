import json
from openai import OpenAI
from app.config import Settings
from app.schemas import (
    SimilarTicketMatch,
    TicketAnalyzeRequest,
    TicketAnalyzeResponse,
    WeeklyMetricInput,
    WeeklySummaryResponse,
)
from app.services.embeddings import EmbeddingProvider
from app.services.vector_store import VectorStoreBase

_CATEGORY_KEYWORDS: dict[str, tuple[str, ...]] = {
    "IT & Network": ("vpn", "anyconnect", "wireguard", "wifi", "dns", "network", "internet", "mfa", "okta"),
    "Access & Software": ("access", "license", "permission", "figma", "jira", "github", "jetbrains", "aws", "software", "sso"),
    "Payroll & Finance": ("payroll", "salary", "payslip", "reimbursement", "expense", "tax", "bank", "bonus", "overtime"),
    "HR & Leave": ("leave", "casual", "sick", "pto", "vacation", "attendance", "hybrid", "parental", "hr"),
    "Hardware": ("laptop", "macbook", "monitor", "keyboard", "battery", "dock", "charger", "screen"),
    "Security": ("phishing", "breach", "ransomware", "malware", "lost device", "stolen", "compromised", "incident"),
}


class TicketIntelligenceService:
    """AI classification, priority prediction, summarization, historical matching, and weekly analytics."""

    def __init__(
        self,
        settings: Settings,
        embedder: EmbeddingProvider,
        vector_store: VectorStoreBase,
    ) -> None:
        self._settings = settings
        self._embedder = embedder
        self._store = vector_store
        self._client = OpenAI(api_key=settings.openai_api_key) if settings.openai_api_key else None

    def analyze_ticket(self, req: TicketAnalyzeRequest) -> TicketAnalyzeResponse:
        combined = f"{req.title}\n{req.description}"
        q_emb = self._embedder.embed_query(combined)
        matches = self._store.search_similar_tickets(q_emb, top_k=3)
        similar = [
            SimilarTicketMatch(
                ticket_id=m.ticket_id,
                title=m.title,
                category=m.category,
                resolution=m.resolution,
                score=m.score,
            )
            for m in matches
            if m.score >= 0.12
        ]

        if self._client is not None:
            return self._analyze_with_openai(req, similar)
        return self._analyze_locally(req, similar)

    def _analyze_with_openai(
        self, req: TicketAnalyzeRequest, similar: list[SimilarTicketMatch]
    ) -> TicketAnalyzeResponse:
        similar_ctx = "\n".join(
            f"- {s.ticket_id} ({s.category}): {s.title} -> {s.resolution}" for s in similar
        )
        prompt = (
            "Classify this enterprise support ticket and return strict JSON with keys: "
            "category (one of: IT & Network, Access & Software, Payroll & Finance, HR & Leave, Hardware, Security), "
            "priority (Low, Medium, High, Critical), summary (1-2 sentences), "
            "recommended_solution (actionable steps), confidence (float 0..1).\n\n"
            f"Department: {req.requester_department}\n"
            f"Title: {req.title}\n"
            f"Description: {req.description}\n"
            f"Similar Historical Tickets:\n{similar_ctx or 'None'}"
        )
        resp = self._client.chat.completions.create(
            model=self._settings.openai_chat_model,
            messages=[{"role": "user", "content": prompt}],
            response_format={"type": "json_object"},
            temperature=0.1,
        )
        data = json.loads(resp.choices[0].message.content or "{}")
        return TicketAnalyzeResponse(
            category=data.get("category", "IT & Network"),
            priority=data.get("priority", "Medium"),
            summary=data.get("summary", req.title),
            recommended_solution=data.get("recommended_solution", "Assign to support triage queue."),
            similar_tickets=similar,
            confidence=float(data.get("confidence", 0.85)),
            model_mode="openai",
        )

    def _analyze_locally(
        self, req: TicketAnalyzeRequest, similar: list[SimilarTicketMatch]
    ) -> TicketAnalyzeResponse:
        text = f"{req.title} {req.description}".lower()
        scores = {
            cat: sum(1 for kw in kws if kw in text)
            for cat, kws in _CATEGORY_KEYWORDS.items()
        }
        best_cat = max(scores, key=lambda k: scores[k])
        if scores[best_cat] == 0:
            best_cat = similar[0].category if similar else "IT & Network"

        if any(k in text for k in ("ransomware", "breach", "production down", "outage", "compromised", "urgent")):
            priority = "Critical"
        elif any(k in text for k in ("payroll", "salary", "cannot connect", "vpn", "blocked", "deadline", "failed")):
            priority = "High"
        elif any(k in text for k in ("question", "how many", "policy", "clarification")):
            priority = "Low"
        else:
            priority = "Medium"

        first_sentence = req.description.strip().split(".")[0][:180]
        summary = f"[{best_cat}] {req.title.strip()} — {first_sentence}."

        if similar:
            recommended = (
                f"Based on similar resolved ticket {similar[0].ticket_id} ({similar[0].title}): "
                f"{similar[0].resolution}"
            )
        else:
            recommended = f"Route to {best_cat} queue and verify requester identity and logs."

        confidence = min(0.95, 0.68 + 0.07 * scores.get(best_cat, 0))
        return TicketAnalyzeResponse(
            category=best_cat,
            priority=priority,  # type: ignore[arg-type]
            summary=summary,
            recommended_solution=recommended,
            similar_tickets=similar,
            confidence=round(confidence, 2),
            model_mode="local-classifier",
        )

    def generate_weekly_summary(self, metrics: WeeklyMetricInput) -> WeeklySummaryResponse:
        if self._client is not None:
            prompt = (
                "Generate an executive weekly IT & Business Operations summary in strict JSON with keys: "
                "summary (string), highlights (array of 3 strings), recommendations (array of 3 strings).\n"
                f"Metrics: {metrics.model_dump_json()}"
            )
            resp = self._client.chat.completions.create(
                model=self._settings.openai_chat_model,
                messages=[{"role": "user", "content": prompt}],
                response_format={"type": "json_object"},
                temperature=0.2,
            )
            data = json.loads(resp.choices[0].message.content or "{}")
            return WeeklySummaryResponse(
                summary=data.get("summary", ""),
                highlights=data.get("highlights", []),
                recommendations=data.get("recommendations", []),
                model_mode="openai",
            )

        res_rate = round((metrics.resolved_tickets / metrics.total_tickets) * 100, 1) if metrics.total_tickets else 0.0
        top_cat = max(metrics.by_category, key=lambda k: metrics.by_category[k]) if metrics.by_category else "N/A"
        top_dept = max(metrics.by_department, key=lambda k: metrics.by_department[k]) if metrics.by_department else "N/A"

        summary = (
            f"Operations processed {metrics.total_tickets} total tickets this cycle with a {res_rate}% resolution rate "
            f"and an average resolution time of {metrics.avg_resolution_hours:.1f} hours. "
            f"{top_cat} was the highest-volume category, led by requests from {top_dept}."
        )
        highlights = [
            f"Resolution rate stands at {res_rate}% ({metrics.resolved_tickets} resolved, {metrics.open_tickets} open).",
            f"Average time to resolution is {metrics.avg_resolution_hours:.1f}h with {metrics.escalated_tickets} active escalations.",
            f"Primary driver of ticket volume: {top_cat} ({metrics.by_category.get(top_cat, 0)} tickets).",
        ]
        recommendations = [
            f"Publish self-service runbooks for {top_cat} to deflect repetitive tier-1 requests via EnterpriseAI Assistant.",
            f"Review staffing and SLA routing for {top_dept} where ticket volume peaked.",
            "Audit escalated tickets weekly to feed resolved solutions back into the semantic ticket vector index.",
        ]
        return WeeklySummaryResponse(
            summary=summary,
            highlights=highlights,
            recommendations=recommendations,
            model_mode="local-analytics",
        )
