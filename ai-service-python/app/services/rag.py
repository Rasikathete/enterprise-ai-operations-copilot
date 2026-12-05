import json
import re
from openai import OpenAI
from app.config import Settings
from app.schemas import (
    ChatRequest,
    ChatResponse,
    Citation,
    SimilarTicketMatch,
    SuggestedAction,
)
from app.services.embeddings import EmbeddingProvider
from app.services.security import detect_prompt_injection
from app.services.vector_store import StoredChunk, VectorStoreBase

_TOOLS = [
    {
        "type": "function",
        "function": {
            "name": "suggest_create_ticket",
            "description": "Suggest creating a support ticket when the user reports an unresolved operational, IT, access, or payroll issue.",
            "parameters": {
                "type": "object",
                "properties": {
                    "title": {"type": "string"},
                    "description": {"type": "string"},
                    "category": {
                        "type": "string",
                        "enum": ["IT & Network", "Access & Software", "Payroll & Finance", "HR & Leave", "Hardware", "Security"],
                    },
                    "priority": {"type": "string", "enum": ["Low", "Medium", "High", "Critical"]},
                    "reason": {"type": "string"},
                },
                "required": ["title", "description", "category", "priority", "reason"],
            },
        },
    }
]


class RagService:
    """Grounded Retrieval-Augmented Generation with RBAC, prompt-injection defense, and tool calling."""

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

    def answer_query(self, req: ChatRequest) -> ChatResponse:
        blocked, flags = detect_prompt_injection(req.query)
        if blocked:
            return ChatResponse(
                answer=(
                    "Your request was blocked by EnterpriseAI Security Guard because it matched "
                    f"a prompt-injection or access-control bypass pattern ({', '.join(flags)}). "
                    "Please rephrase your question around an operational, IT, HR, or policy topic."
                ),
                grounded=False,
                blocked_by_security=True,
                security_flags=flags,
                citations=[],
                similar_tickets=[],
                suggested_action=None,
                model_mode="security-guard",
            )

        # Combine recent user context for follow-up queries
        contextual_query = req.query
        if req.conversation_history:
            prev_user_turns = [t.content for t in req.conversation_history[-2:] if t.role == "user"]
            if prev_user_turns and len(req.query.split()) < 8:
                contextual_query = f"{' '.join(prev_user_turns)} {req.query}"

        q_emb = self._embedder.embed_query(contextual_query)
        chunks = self._store.search_chunks(
            query_embedding=q_emb,
            user_role=req.user_role,
            user_department=req.user_department,
            top_k=req.top_k,
        )
        similar_tickets_raw = self._store.search_similar_tickets(q_emb, top_k=2)
        similar_tickets = [
            SimilarTicketMatch(
                ticket_id=t.ticket_id,
                title=t.title,
                category=t.category,
                resolution=t.resolution,
                score=t.score,
            )
            for t in similar_tickets_raw
            if t.score >= self._settings.similarity_threshold
        ]

        relevant_chunks = [
            c for c in chunks
            if c.score >= self._settings.similarity_threshold
            and self._has_meaningful_overlap(req.query, c.content, c.score)
        ]
        citations = [
            Citation(
                document_id=c.document_id,
                document_name=c.document_name,
                section_title=c.section_title,
                department=c.department,
                access_level=c.access_level,
                score=c.score,
                excerpt=c.content[:280].strip() + ("..." if len(c.content) > 280 else ""),
            )
            for c in relevant_chunks
        ]

        if not relevant_chunks:
            action = self._infer_suggested_action(req.query, has_grounded_docs=False)
            return ChatResponse(
                answer=(
                    "I could not find verified information in the authorized EnterpriseAI knowledge base "
                    "to answer this question. Rather than guessing a policy or procedure, I recommend "
                    "raising a support ticket so the appropriate team can confirm."
                ),
                grounded=False,
                citations=[],
                similar_tickets=similar_tickets,
                suggested_action=action,
                model_mode="openai" if self._client else "local-grounded-rag",
            )

        if self._client is not None:
            return self._generate_openai_response(req, relevant_chunks, citations, similar_tickets)

        return self._generate_local_grounded_response(req, relevant_chunks, citations, similar_tickets)

    def _generate_openai_response(
        self,
        req: ChatRequest,
        chunks: list[StoredChunk],
        citations: list[Citation],
        similar_tickets: list[SimilarTicketMatch],
    ) -> ChatResponse:
        context_blocks = "\n\n".join(
            f"[Source {i+1}: {c.document_name} | Section: {c.section_title} | Dept: {c.department}]\n{c.content}"
            for i, c in enumerate(chunks)
        )
        ticket_blocks = "\n".join(
            f"- {t.ticket_id} ({t.category}): {t.title} -> Resolution: {t.resolution}"
            for t in similar_tickets
        )
        system_prompt = (
            "You are EnterpriseAI, an internal business operations copilot.\n"
            "Rules:\n"
            "1. Answer ONLY using the provided Sources. Cite document name and section title inline.\n"
            "2. If the Sources do not cover the question, explicitly state that the information is unavailable.\n"
            "3. Never fabricate policies, numbers, SLAs, or credentials.\n"
            "4. If the employee reports a broken tool, missing access, or payroll discrepancy, call `suggest_create_ticket`.\n"
        )
        messages: list[dict] = [{"role": "system", "content": system_prompt}]
        for turn in req.conversation_history[-4:]:
            messages.append({"role": turn.role, "content": turn.content})
        messages.append(
            {
                "role": "user",
                "content": (
                    f"Question: {req.query}\n\n"
                    f"Authorized Knowledge Sources:\n{context_blocks}\n\n"
                    f"Similar Historical Tickets:\n{ticket_blocks or 'None'}"
                ),
            }
        )

        resp = self._client.chat.completions.create(
            model=self._settings.openai_chat_model,
            messages=messages,
            tools=_TOOLS,
            temperature=0.1,
        )
        msg = resp.choices[0].message
        suggested_action: SuggestedAction | None = None
        if msg.tool_calls:
            tc = msg.tool_calls[0]
            if tc.function.name == "suggest_create_ticket":
                args = json.loads(tc.function.arguments)
                suggested_action = SuggestedAction(
                    action_type="create_ticket",
                    requires_approval=True,
                    title=args["title"],
                    description=args["description"],
                    category=args["category"],
                    priority=args["priority"],
                    reason=args["reason"],
                )
        else:
            suggested_action = self._infer_suggested_action(req.query, has_grounded_docs=True)

        answer = (msg.content or "").strip()
        if not answer and suggested_action is not None:
            answer = (
                f"Based on {citations[0].document_name} ({citations[0].section_title}), "
                f"I've prepared a {suggested_action.priority}-priority {suggested_action.category} "
                "ticket recommendation for your approval below."
            )

        return ChatResponse(
            answer=answer,
            grounded=True,
            citations=citations,
            similar_tickets=similar_tickets,
            suggested_action=suggested_action,
            model_mode="openai",
        )

    def _generate_local_grounded_response(
        self,
        req: ChatRequest,
        chunks: list[StoredChunk],
        citations: list[Citation],
        similar_tickets: list[SimilarTicketMatch],
    ) -> ChatResponse:
        """Deterministic extractive grounded answer builder when OpenAI API key is not configured."""
        top = chunks[0]
        query_terms = {w for w in re.findall(r"[a-z0-9]{3,}", req.query.lower())}
        scored_lines: list[tuple[int, str]] = []
        for c in chunks[:3]:
            for line in c.content.splitlines():
                clean = line.strip()
                if not clean or clean.startswith("#"):
                    continue
                line_terms = set(re.findall(r"[a-z0-9]{3,}", clean.lower()))
                overlap = len(query_terms & line_terms)
                scored_lines.append((overlap, clean))

        scored_lines.sort(key=lambda x: x[0], reverse=True)
        key_points = []
        seen: set[str] = set()
        for _, line in scored_lines:
            if line not in seen:
                seen.add(line)
                key_points.append(line)
            if len(key_points) >= 6:
                break

        bullet_body = "\n".join(f"- {pt}" for pt in key_points) if key_points else top.content[:400]
        answer = (
            f"According to **{top.document_name}** (*Section: {top.section_title}*):\n\n"
            f"{bullet_body}"
        )
        if similar_tickets:
            t0 = similar_tickets[0]
            answer += (
                f"\n\n**Related Resolved Ticket ({t0.ticket_id}):** {t0.title} — "
                f"Resolution: {t0.resolution}"
            )

        suggested_action = self._infer_suggested_action(req.query, has_grounded_docs=True)
        return ChatResponse(
            answer=answer,
            grounded=True,
            citations=citations,
            similar_tickets=similar_tickets,
            suggested_action=suggested_action,
            model_mode="local-grounded-rag",
        )

    @staticmethod
    def _has_meaningful_overlap(query: str, content: str, score: float) -> bool:
        """Prevent weak single-token matches from falsely grounding unrelated questions."""
        if score >= 0.42:
            return True
        stopwords = {
            "what", "when", "where", "which", "who", "how", "many", "much", "does",
            "are", "the", "for", "and", "with", "from", "this", "that", "can", "take",
            "corporate", "company", "policy", "steps", "should", "have", "about",
        }
        q_terms = {w for w in re.findall(r"[a-z0-9]{3,}", query.lower()) if w not in stopwords}
        if not q_terms:
            return True
        c_lower = content.lower()
        hits = sum(1 for t in q_terms if t in c_lower)
        # Require at least 2 distinct query terms (or >=40% of query terms) to be present
        return hits >= min(2, max(1, len(q_terms)))

    @staticmethod
    def _infer_suggested_action(query: str, has_grounded_docs: bool) -> SuggestedAction | None:
        q = query.lower()
        actionable_markers = (
            "not working", "isn't connecting", "cannot", "can't", "failed", "error",
            "incorrect", "wrong", "missing", "need access", "request access",
            "broken", "crash", "discrepancy", "blocked", "raise a ticket", "create ticket",
        )
        if not any(m in q for m in actionable_markers) and has_grounded_docs:
            return None

        if any(k in q for k in ("vpn", "network", "dns", "anyconnect", "wifi")):
            return SuggestedAction(
                action_type="create_ticket",
                requires_approval=True,
                title="VPN / Remote Access Connectivity Issue",
                description=f"Employee reported connectivity issue: {query}",
                category="IT & Network",
                priority="High",
                reason="Network/VPN failure may require NetOps diagnostics if self-service steps fail.",
            )
        if any(k in q for k in ("payroll", "salary", "payslip", "tax", "reimbursement")):
            return SuggestedAction(
                action_type="create_ticket",
                requires_approval=True,
                title="Payroll / Reimbursement Discrepancy Review",
                description=f"Employee reported payroll/finance issue: {query}",
                category="Payroll & Finance",
                priority="High",
                reason="Financial discrepancies require Finance verification within 1 business day.",
            )
        if any(k in q for k in ("access", "license", "figma", "jira", "github", "software", "aws")):
            return SuggestedAction(
                action_type="create_ticket",
                requires_approval=True,
                title="Software Access & License Provisioning Request",
                description=f"Employee requested application access: {query}",
                category="Access & Software",
                priority="Medium",
                reason="Paid or role-based software access requires IAM provisioning and approval.",
            )
        if not has_grounded_docs:
            return SuggestedAction(
                action_type="create_ticket",
                requires_approval=True,
                title="General Operational Inquiry",
                description=f"Unanswered query requiring support review: {query}",
                category="IT & Network",
                priority="Medium",
                reason="No matching policy or KB document was found in the authorized index.",
            )
        return None
