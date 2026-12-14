# CivicAssist

AI-powered service request and knowledge portal built with ASP.NET Core, Angular, SQL Server and a Python RAG service.

![Status](https://img.shields.io/badge/status-🚧%20In%20active%20development-orange)

## Overview

CivicAssist is a portal where:

- **Citizens** submit service requests (potholes, permits, utilities and so on) and track their progress.
- **Staff** manage, assign and resolve requests from a dashboard.
- **An AI assistant** answers policy questions from uploaded PDF documents using retrieval-augmented generation (RAG), with citations back to the source pages.
- **An LLM agent** auto-triages each new request by category, priority and department.

## Tech stack

| Layer | Technology |
| --- | --- |
| Backend API | ASP.NET Core Web API (C#) |
| Frontend | Angular, Angular Material, Tailwind CSS |
| Database | SQL Server (T-SQL stored procedures) |
| API styles | REST + GraphQL (Hot Chocolate) |
| AI service | Python, FastAPI |
| Vector store | pgvector (PostgreSQL) |
| Containers | Docker, Docker Compose |
| CI/CD | GitHub Actions |

## Architecture

```
┌──────────────────┐      ┌──────────────────────┐      ┌──────────────────┐
│  Angular (web/)  │ ───▶ │  .NET API (api/)     │ ───▶ │  SQL Server      │
│  Material +      │ REST │  REST + GraphQL      │      │  (db/)           │
│  Tailwind        │  /GQL│  Hot Chocolate       │      │  stored procs    │
└──────────────────┘      └──────────┬───────────┘      └──────────────────┘
                                     │ HTTP
                                     ▼
                          ┌──────────────────────┐      ┌──────────────────┐
                          │  Python AI service   │ ───▶ │  pgvector        │
                          │  (ai-service/)       │      │  (embeddings)    │
                          │  FastAPI: RAG +      │      └──────────────────┘
                          │  triage agent        │      ┌──────────────────┐
                          │                      │ ───▶ │  LLM provider    │
                          └──────────────────────┘      └──────────────────┘
```

## Planned folder structure

```
CivicAssist/
├── api/                  # ASP.NET Core Web API (REST + GraphQL)
├── web/                  # Angular frontend
├── ai-service/           # Python FastAPI service (RAG + triage agent)
├── db/                   # SQL Server schema, stored procedures, seed data
├── docker-compose.yml    # Local stack: API, web, AI service, SQL Server, pgvector
└── .github/
    └── workflows/        # GitHub Actions CI/CD pipelines
```

## Roadmap

- [x] .NET API + SQL Server schema
- [x] Angular frontend
- [x] RAG service
- [x] GraphQL + error handling
- [ ] Agent triage
- [ ] Docker Compose
- [ ] GitHub Actions CI/CD

## License

This project is licensed under the [MIT License](LICENSE).
