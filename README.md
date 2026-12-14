# CivicAssist

AI-powered service request and knowledge portal for a city government, built with ASP.NET Core, Angular, SQL Server and a Python RAG + agent service.

[![CI](https://github.com/Sameer6305/CivicAssist/actions/workflows/ci.yml/badge.svg)](https://github.com/Sameer6305/CivicAssist/actions/workflows/ci.yml)

## Overview

- **Citizens** submit service requests (streetlights, potholes, permits…) and track their progress.
- **Staff** filter, assign and resolve requests from a table and a dashboard.
- **A policy assistant** answers questions from uploaded PDFs using retrieval-augmented generation (RAG), citing the document and page.
- **An LLM agent** triages every new request (category, priority, department) by calling tools back into the API. The API validates its answer, overrides it when needed and stores the reasoning.

## Tech stack

| Layer | Technology |
| --- | --- |
| Backend API | ASP.NET Core 10 Web API (C#), EF Core 10 |
| Database | SQL Server 2022, T-SQL stored procedures |
| API styles | REST (CRUD) + GraphQL (Hot Chocolate 16, read-only dashboard queries) |
| Frontend | Angular 22, Angular Material, Tailwind CSS 4 |
| AI service | Python 3.12, FastAPI, sentence-transformers, OpenAI-compatible LLM client |
| Vector store | PostgreSQL 17 + pgvector |
| Tests | xUnit v3 (unit + integration), pytest, Vitest |
| DevOps | Docker, Docker Compose, GitHub Actions |

## Architecture

```
┌──────────────────┐  REST + GraphQL  ┌──────────────────────┐        ┌──────────────────┐
│  Angular (web/)  │ ───────────────▶ │  .NET API (api/)     │ ─────▶ │  SQL Server      │
│  served by nginx │   /api /graphql  │  JWT, EF Core,       │        │  tables + procs  │
└──────────────────┘                  │  triage worker       │        └──────────────────┘
                                      └───────┬──────▲───────┘
                       /ask /documents /triage│      │ /api/internal/* (agent tools,
                          (X-Service-Key)     ▼      │  X-Service-Key)
                                      ┌──────────────┴───────┐        ┌──────────────────┐
                                      │  Python AI service   │ ─────▶ │  pgvector        │
                                      │  RAG + triage agent  │        └──────────────────┘
                                      │                      │ ─────▶  LLM (Groq / Ollama /
                                      └──────────────────────┘         any OpenAI-compatible)
```

- The browser only talks to the .NET API. The Python service is internal and authenticated with a shared service key.
- Python never writes to SQL Server: the .NET API is the single owner of request data.

## Quick start (Docker, everything)

Prerequisites: Docker with Compose. On Apple Silicon, enable Rosetta for amd64 images (SQL Server has no ARM image).

```bash
cp .env.example .env          # then set real passwords/keys; LLM_API_KEY is optional
docker compose up -d --build
```

| URL | What |
| --- | --- |
| http://localhost:4200 | Web app |
| http://localhost:5080/graphql | GraphQL endpoint (staff token required) |
| http://localhost:8000/health | AI service health |

First start takes a few minutes (SQL Server initialisation, image builds). Then upload the sample PDFs from [`docs/sample-pdfs`](docs/sample-pdfs) on the **Documents** page (staff) to enable the assistant.

### Demo accounts (password `Passw0rd!`)

| Role | Email |
| --- | --- |
| Citizen | `asha@citizen.local`, `rahul@citizen.local` |
| Staff | `admin@city.local`, `works@city.local`, `roads@city.local`, `water@city.local` |

The login page has one-click buttons for these. They are created only when `Database__SeedDemoData=true`.

### LLM provider

Any OpenAI-compatible endpoint works, set via `.env`:

```bash
# Groq (free tier)
LLM_BASE_URL=https://api.groq.com/openai/v1
LLM_API_KEY=gsk_...
LLM_MODEL=llama-3.3-70b-versatile

# Ollama (fully local)
LLM_BASE_URL=http://host.docker.internal:11434/v1
LLM_API_KEY=ollama
LLM_MODEL=llama3.1
```

Without a key the app still works: the assistant returns the best matching passages (with citations) instead of a generated answer, and new requests wait for manual triage.

## Local development (services on the host)

Requires .NET 10 SDK, Node 24, Python 3.12 with [uv](https://docs.astral.sh/uv/).

```bash
docker compose up -d sqlserver pgvector                         # databases only
cd ai-service && uv run uvicorn app.main:app --port 8000 --reload  # AI service
cd api/src/CivicAssist.Api && dotnet run                        # API on :5080 (migrates + seeds in Development)
cd web && npm ci && npm start                                   # web on :4200 (proxies /api and /graphql)
```

Settings are read from the repo's `.env` in all three services. Swagger UI: http://localhost:5080/swagger (Development only).

## Features in more detail

### REST API (`/api`)
JWT bearer auth with `Citizen` and `Staff` roles. Request CRUD, status workflow (`Open → Assigned → InProgress → Resolved → Closed`), assignment, classification, lookups, dashboard stats, assistant and document upload. Every error is an RFC 7807 `ProblemDetails` response with a `traceId` (central `IExceptionHandler`); validation errors are `400` with per-field messages.

### SQL Server stored procedures (`db/procs`)
- `usp_AssignRequest`: assigns inside one transaction with a row lock and writes an audit row; raises `THROW 5000x` errors that the API maps to 404 / 409 / 422.
- `usp_GetDashboardStats`: four result sets (by status, department, priority, summary) read with ADO.NET.

Applied by an EF Core migration from embedded resources, so one command builds the whole database.

### GraphQL (`/graphql`, staff only)
`requests` with cursor paging (`first/after`, `last/before`, `totalCount`), projection, explicit filter and sort inputs, all translated by EF Core into a single SQL query. Also `requestById`, `departments`, `categories`, `dashboardStats`. Password hashes are not in the schema; page size and query depth are capped.

### RAG assistant
PDF → page-aware chunks (~800 chars, 150 overlap, never across pages) → local `all-MiniLM-L6-v2` embeddings → pgvector (HNSW, cosine). `/ask` retrieves the top 5 chunks above a similarity threshold; the LLM must cite `[n]` markers or reply `NOT_FOUND`. Invented markers are stripped, uncited answers are rejected, and nothing relevant means a "not found" answer without calling the LLM.

### Triage agent
1. Creating a request returns immediately and queues it (`Channel<int>`); a `BackgroundService` processes the queue.
2. The Python agent runs a tool-calling loop: `get_categories`, `get_departments`, `search_similar_requests`, `search_policy`, then `submit_triage`. Limits: 6 steps, 45 s. Invalid tool arguments are sent back to the model to correct.
3. The API validates the result: unknown ids fall back ('Other' category / the category's default department), invalid priority becomes Medium, and life-safety keywords (gas leak, live wire, cave-in…) force **Critical**. Every correction is recorded.
4. Suggestion, applied values, reasoning, confidence and the full tool trace are stored in `TriageResults` and shown to staff. If the agent fails, nothing is guessed: the request waits for manual classification and can be re-run.

Citizen text is treated as untrusted data (prompt-injection framing, read-only tools, server-side validation).

## Tests

```bash
cd api && dotnet test            # 74 tests: unit + integration (needs SQL Server running; set REQUIRE_SQL=true to fail instead of skip)
cd web && npx ng test --watch=false
cd ai-service && uv run pytest
```

Integration tests boot the real API with `WebApplicationFactory` against a throwaway `CivicAssist_Tests` database, including the stored procedures and the background triage worker.

## CI

[`.github/workflows/ci.yml`](.github/workflows/ci.yml) runs on every push and pull request:
1. **.NET**: build with warnings as errors, unit + integration tests against a SQL Server service container.
2. **Angular**: production build + unit tests.
3. **Python**: ruff lint/format check + pytest.
4. **Docker**: builds all three images (with layer caching) once the test jobs pass.

## Project structure

```
CivicAssist/
├── api/
│   ├── src/CivicAssist.Api/   Controllers, GraphQL, Services (incl. Triage), Data (DbContext, migrations), Auth, Errors
│   ├── tests/                 xUnit v3 unit + integration tests
│   └── Dockerfile
├── web/                       Angular app (core/, features/, shared/), nginx.conf, Dockerfile
├── ai-service/                FastAPI app (rag/, agent/), tests/, scripts/, Dockerfile
├── db/                        T-SQL procedures, pgvector init
├── docs/sample-pdfs/          Sample policy documents (fictional city)
├── docker-compose.yml
└── .github/workflows/ci.yml
```

## Roadmap

- [x] .NET API + SQL Server schema
- [x] Angular frontend
- [x] RAG service
- [x] GraphQL + error handling
- [x] Agent triage
- [x] Docker Compose
- [x] GitHub Actions CI

## License

This project is licensed under the [MIT License](LICENSE).
