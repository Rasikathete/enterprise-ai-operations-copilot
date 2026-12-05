# EnterpriseAI – Intelligent Business Operations Copilot

An industry-grade, multi-service enterprise platform combining **React + TypeScript + Tailwind CSS**, **ASP.NET Core 8 Web API**, **Python FastAPI**, **OpenAI / RAG + pgvector**, and **JWT RBAC** to resolve employee IT, HR, Payroll, and Access issues with grounded citations and human-approved workflow automation.

## Architecture

```
React + TypeScript + Tailwind (Port 5173 / 3000)
          │  JWT Bearer Auth
          ▼
ASP.NET Core 8 Web API (Port 5050 / 8080)  ──►  PostgreSQL / SQLite (Users, Tickets, AuditLogs, PendingActions)
          │  Internal HTTP Orchestration
          ▼
Python FastAPI AI Service (Port 8001)       ──►  PostgreSQL + pgvector / SQLite Vector Store + OpenAI API
```

## Key Engineering Capabilities

1. **Grounded Enterprise RAG (`ai-service-python/app/services/rag.py`)**
   - Ingests `.pdf`, `.docx`, `.txt`, and `.md` documents with section-aware `RecursiveCharacterTextSplitter`.
   - Cites exact `document_name`, `section_title`, and cosine similarity score.
   - Refuses to hallucinate when similarity falls below threshold.
2. **Security, RBAC & Prompt-Injection Guard (`security.py`)**
   - Document chunks carry `access_level` (`AllEmployees`, `DepartmentOnly`, `AdminOnly`).
   - Vector search enforces user role/department filtering *before* context enters the prompt.
   - Regex/heuristic prompt-injection guard blocks instruction overrides and system-prompt extraction and logs attempts to `AuditLogs`.
3. **Human-in-the-Loop Action Approval (`AssistantController.cs`)**
   - Tool-calling suggests ticket creation for unresolved issues as a `PendingAction` record rather than mutating state autonomously.
   - Users explicitly click **Approve & Create Ticket** or **Dismiss**.
4. **AI Ticket Intelligence (`ticket_intelligence.py`)**
   - Auto-categorizes tickets, predicts priority, summarizes descriptions, and retrieves semantically similar historical resolved tickets.
5. **RAG Evaluation Suite (`ai-service-python/evaluation/run_eval.py`)**
   - Curated 8-case dataset measuring **Recall@4**, **MRR**, **Answer Keyword Faithfulness**, **Grounding Calibration**, and **RBAC + Prompt-Injection Defense Rate**.

## Running Locally (Zero External Services Required)

### 1. Python AI Service
```powershell
cd ai-service-python
.\.venv\Scripts\python.exe -m uvicorn app.main:app --port 8001
```

### 2. ASP.NET Core Web API
```powershell
cd backend-dotnet\EnterpriseAI.Api
dotnet run --urls http://localhost:5050
```
Swagger UI: `http://localhost:5050/swagger`

### 3. React Frontend
```powershell
cd frontend
npm run dev
```
Open `http://localhost:5173`.

### Demo Credentials (`Password123!`)
- **Admin**: `admin@enterprise.ai`
- **Support Agent**: `agent@enterprise.ai`
- **Employee**: `employee@enterprise.ai`

## Running with Docker Compose (PostgreSQL + pgvector)
```bash
cp .env.example .env
docker compose up --build
```
