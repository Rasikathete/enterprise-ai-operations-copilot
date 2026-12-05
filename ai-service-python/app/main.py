import logging
from contextlib import asynccontextmanager
from pathlib import Path
from fastapi import FastAPI, File, Form, HTTPException, UploadFile
from app.config import get_settings
from app.schemas import (
    ChatRequest,
    ChatResponse,
    HealthResponse,
    IngestResponse,
    IngestTextRequest,
    TicketAnalyzeRequest,
    TicketAnalyzeResponse,
    TicketIndexRequest,
    WeeklyMetricInput,
    WeeklySummaryResponse,
)
from app.services.document_processor import chunk_document, extract_text_from_bytes
from app.services.embeddings import EmbeddingProvider
from app.services.rag import RagService
from app.services.ticket_intelligence import TicketIntelligenceService
from app.services.vector_store import create_vector_store

logging.basicConfig(level=logging.INFO, format="%(asctime)s [%(levelname)s] %(name)s: %(message)s")
logger = logging.getLogger("enterprise_ai.service")

settings = get_settings()
embedder = EmbeddingProvider(settings)
vector_store = create_vector_store(settings, embedder.dimension)
rag_service = RagService(settings, embedder, vector_store)
ticket_service = TicketIntelligenceService(settings, embedder, vector_store)


def _seed_initial_data() -> None:
    """Seed sample enterprise documents and historical tickets if the vector store is empty."""
    chunk_count, ticket_count = vector_store.counts()
    if chunk_count == 0:
        sample_dir = Path(__file__).resolve().parents[2] / "sample-docs"
        doc_meta = {
            "HR_Leave_and_Attendance_Policy.txt": ("doc-hr-leave", "HR", "AllEmployees"),
            "IT_VPN_and_Remote_Access_Guide.txt": ("doc-it-vpn", "IT", "AllEmployees"),
            "Software_Access_and_Licensing_SOP.txt": ("doc-it-software", "IT", "AllEmployees"),
            "Payroll_and_Expense_Reimbursement_Policy.txt": ("doc-fin-payroll", "Finance", "AllEmployees"),
            "Security_Incident_and_Escalation_Matrix.txt": ("doc-sec-ops", "Security", "AdminOnly"),
        }
        if sample_dir.exists():
            for file_path in sorted(sample_dir.glob("*.txt")):
                doc_id, dept, level = doc_meta.get(file_path.name, (file_path.stem, "General", "AllEmployees"))
                text = file_path.read_text(encoding="utf-8")
                chunks = chunk_document(text, settings.chunk_size, settings.chunk_overlap)
                embeddings = embedder.embed_texts([c.content for c in chunks])
                vector_store.upsert_document_chunks(
                    document_id=doc_id,
                    document_name=file_path.name,
                    department=dept,
                    access_level=level,
                    chunks=[(c.chunk_index, c.section_title, c.content, emb) for c, emb in zip(chunks, embeddings)],
                )
            logger.info("Seeded sample knowledge documents into vector store.")

    if ticket_count == 0:
        historical = [
            (
                "TKT-1001",
                "Cisco AnyConnect VPN authentication timeout on macOS",
                "IT & Network",
                "Synced Okta Verify mobile device clock to Automatic, restarted Cisco Secure Client agent, and switched gateway to vpn-us.enterprisecorp.internal.",
            ),
            (
                "TKT-1002",
                "Connected to VPN but Jira and internal apps fail to load",
                "IT & Network",
                "Disabled conflicting Cloudflare WARP personal VPN extension and ran ipconfig /flushdns to restore split-tunnel 10.x routing.",
            ),
            (
                "TKT-1003",
                "Need Figma Organization Editor license for Q3 product sprint",
                "Access & Software",
                "Obtained manager approval in ticket comments and provisioned Figma Editor seat via Okta IAM group within 4 hours.",
            ),
            (
                "TKT-1004",
                "Overtime hours missing from monthly payslip deposit",
                "Payroll & Finance",
                "Verified approved Workday overtime reference OT-8841 and scheduled an off-cycle Friday payroll adjustment run.",
            ),
            (
                "TKT-1005",
                "Clarification on casual leave carry-forward and consecutive day limit",
                "HR & Leave",
                "Confirmed per HR-POL-2026-01 that employees receive 12 Casual Leave days/year (max 3 consecutive without director approval, no carry-forward).",
            ),
        ]
        embs = embedder.embed_texts([f"{title} {cat} {res}" for _, title, cat, res in historical])
        vector_store.upsert_tickets(
            [(tid, title, cat, res, emb) for (tid, title, cat, res), emb in zip(historical, embs)]
        )
        logger.info("Seeded historical ticket vectors.")


@asynccontextmanager
async def lifespan(_: FastAPI):
    _seed_initial_data()
    yield


app = FastAPI(
    title=settings.app_name,
    version="1.0.0",
    description="Python FastAPI microservice for RAG, document embeddings, ticket intelligence, and LLM evaluation.",
    lifespan=lifespan,
)


@app.get("/health", response_model=HealthResponse)
async def health() -> HealthResponse:
    chunks, tickets = vector_store.counts()
    return HealthResponse(
        status="healthy",
        vector_store=settings.vector_store,
        llm_mode="openai" if embedder.is_openai_enabled else "local-fallback",
        indexed_chunks=chunks,
        indexed_tickets=tickets,
    )


@app.post("/ai/chat", response_model=ChatResponse)
async def chat(request: ChatRequest) -> ChatResponse:
    return rag_service.answer_query(request)


@app.post("/ai/documents/ingest-text", response_model=IngestResponse)
async def ingest_text(request: IngestTextRequest) -> IngestResponse:
    chunks = chunk_document(request.content, settings.chunk_size, settings.chunk_overlap)
    if not chunks:
        raise HTTPException(status_code=400, detail="Document produced no indexable text chunks.")
    embeddings = embedder.embed_texts([c.content for c in chunks])
    count = vector_store.upsert_document_chunks(
        document_id=request.document_id,
        document_name=request.document_name,
        department=request.department,
        access_level=request.access_level,
        chunks=[(c.chunk_index, c.section_title, c.content, emb) for c, emb in zip(chunks, embeddings)],
    )
    return IngestResponse(
        document_id=request.document_id,
        document_name=request.document_name,
        chunks_indexed=count,
        department=request.department,
        access_level=request.access_level,
    )


@app.post("/ai/documents/ingest-file", response_model=IngestResponse)
async def ingest_file(
    document_id: str = Form(...),
    department: str = Form("General"),
    access_level: str = Form("AllEmployees"),
    file: UploadFile = File(...),
) -> IngestResponse:
    raw = await file.read()
    try:
        text = extract_text_from_bytes(file.filename or "upload.txt", raw)
    except ValueError as exc:
        raise HTTPException(status_code=400, detail=str(exc)) from exc

    chunks = chunk_document(text, settings.chunk_size, settings.chunk_overlap)
    if not chunks:
        raise HTTPException(status_code=400, detail="Uploaded file contained no extractable text.")

    embeddings = embedder.embed_texts([c.content for c in chunks])
    count = vector_store.upsert_document_chunks(
        document_id=document_id,
        document_name=file.filename or "upload.txt",
        department=department,
        access_level=access_level,
        chunks=[(c.chunk_index, c.section_title, c.content, emb) for c, emb in zip(chunks, embeddings)],
    )
    return IngestResponse(
        document_id=document_id,
        document_name=file.filename or "upload.txt",
        chunks_indexed=count,
        department=department,
        access_level=access_level,
    )


@app.delete("/ai/documents/{document_id}")
async def delete_document(document_id: str) -> dict[str, str]:
    vector_store.delete_document(document_id)
    return {"status": "deleted", "document_id": document_id}


@app.post("/ai/tickets/index")
async def index_tickets(request: TicketIndexRequest) -> dict[str, int]:
    if not request.tickets:
        return {"indexed": 0}
    texts = [f"{t.title} {t.description} {t.category} {t.resolution}" for t in request.tickets]
    embeddings = embedder.embed_texts(texts)
    count = vector_store.upsert_tickets(
        [(t.id, t.title, t.category, t.resolution, emb) for t, emb in zip(request.tickets, embeddings)]
    )
    return {"indexed": count}


@app.post("/ai/tickets/analyze", response_model=TicketAnalyzeResponse)
async def analyze_ticket(request: TicketAnalyzeRequest) -> TicketAnalyzeResponse:
    return ticket_service.analyze_ticket(request)


@app.post("/ai/analytics/weekly-summary", response_model=WeeklySummaryResponse)
async def weekly_summary(metrics: WeeklyMetricInput) -> WeeklySummaryResponse:
    return ticket_service.generate_weekly_summary(metrics)
