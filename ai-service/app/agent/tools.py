"""Tools the triage agent can call. Lookups call back into the .NET API's internal endpoints;
policy search reuses the local RAG retriever. Every tool is read-only."""

import json
from typing import Any, Protocol

import httpx

from app.config import Settings
from app.rag.service import RagService

# OpenAI-style function schemas sent to the LLM.
TOOL_SCHEMAS: list[dict[str, Any]] = [
    {
        "type": "function",
        "function": {
            "name": "get_categories",
            "description": "List all valid service request categories with their ids and default department.",
            "parameters": {"type": "object", "properties": {}, "additionalProperties": False},
        },
    },
    {
        "type": "function",
        "function": {
            "name": "get_departments",
            "description": "List all city departments with their ids.",
            "parameters": {"type": "object", "properties": {}, "additionalProperties": False},
        },
    },
    {
        "type": "function",
        "function": {
            "name": "search_similar_requests",
            "description": "Find past, already-classified requests similar to the text, to see how they were triaged.",
            "parameters": {
                "type": "object",
                "properties": {"text": {"type": "string", "description": "Keywords describing the problem"}},
                "required": ["text"],
                "additionalProperties": False,
            },
        },
    },
    {
        "type": "function",
        "function": {
            "name": "search_policy",
            "description": "Search the city's service-standard documents, e.g. for priority rules or response times.",
            "parameters": {
                "type": "object",
                "properties": {"query": {"type": "string"}},
                "required": ["query"],
                "additionalProperties": False,
            },
        },
    },
    {
        "type": "function",
        "function": {
            "name": "submit_triage",
            "description": "Submit the final triage decision. Call this exactly once, at the end.",
            "parameters": {
                "type": "object",
                "properties": {
                    "category_id": {"type": "integer"},
                    "priority": {"type": "string", "enum": ["Low", "Medium", "High", "Critical"]},
                    "department_id": {"type": "integer"},
                    "reasoning": {
                        "type": "string",
                        "description": "2-4 sentences explaining the choice, citing policy or similar requests if used",
                    },
                    "confidence": {"type": "number", "minimum": 0, "maximum": 1},
                },
                "required": ["category_id", "priority", "department_id", "reasoning", "confidence"],
                "additionalProperties": False,
            },
        },
    },
]

SUBMIT_TOOL = "submit_triage"


class ToolError(Exception):
    """A tool failed; the message is shown to the model so it can recover."""


class TriageTools(Protocol):
    def call(self, name: str, arguments: dict[str, Any]) -> Any: ...


class CivicApiTools:
    def __init__(self, settings: Settings, rag: RagService, http: httpx.Client | None = None):
        self._rag = rag
        self._http = http or httpx.Client(
            base_url=settings.api_base_url,
            headers={"X-Service-Key": settings.ai_service_key},
            timeout=10.0,
        )

    def call(self, name: str, arguments: dict[str, Any]) -> Any:
        match name:
            case "get_categories":
                return self._get("/api/internal/categories")
            case "get_departments":
                return self._get("/api/internal/departments")
            case "search_similar_requests":
                return self._get(
                    "/api/internal/requests/similar", params={"text": str(arguments.get("text", ""))[:500]}
                )
            case "search_policy":
                hits = self._rag.retrieve(str(arguments.get("query", ""))[:500])
                return [
                    {"source": f"{h.filename} p.{h.page_number}", "text": h.content, "score": round(h.score, 2)}
                    for h in hits[:3]
                ] or "No relevant policy text found."
            case _:
                raise ToolError(f"Unknown tool '{name}'.")

    def _get(self, path: str, params: dict | None = None) -> Any:
        try:
            response = self._http.get(path, params=params)
            response.raise_for_status()
            return response.json()
        except httpx.HTTPError as exc:
            raise ToolError(f"Lookup failed: {exc}") from exc


def summarize(result: Any, limit: int = 300) -> str:
    text = result if isinstance(result, str) else json.dumps(result, ensure_ascii=False)
    return text if len(text) <= limit else text[:limit] + "…"
