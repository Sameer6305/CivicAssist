from contextlib import asynccontextmanager

import pytest
from fastapi.testclient import TestClient

from app.config import get_settings
from app.main import app, get_rag
from app.rag.service import RagService
from tests.fakes import FakeEmbedder, FakeLlm, FakeStore, hit, make_settings

KEY = "test-service-key"


@pytest.fixture
def client():
    settings = make_settings(ai_service_key=KEY)
    rag = RagService(
        settings,
        FakeStore(hits=[hit("Bins are collected every Tuesday.", page=3)]),
        FakeEmbedder(),
        FakeLlm("Bins are collected on Tuesdays [1]."),
    )

    @asynccontextmanager
    async def no_startup(_app):  # skip DB + model loading
        yield

    original = app.router.lifespan_context
    app.router.lifespan_context = no_startup
    app.dependency_overrides[get_settings] = lambda: settings
    app.dependency_overrides[get_rag] = lambda: rag
    with TestClient(app) as c:
        yield c
    app.dependency_overrides.clear()
    app.router.lifespan_context = original


def test_ask_requires_service_key(client):
    assert client.post("/ask", json={"question": "When is garbage collected?"}).status_code == 401
    bad = client.post("/ask", json={"question": "When?"}, headers={"X-Service-Key": "wrong"})
    assert bad.status_code == 401


def test_ask_returns_camel_case_citations(client):
    res = client.post("/ask", json={"question": "When is garbage collected?"}, headers={"X-Service-Key": KEY})
    assert res.status_code == 200
    body = res.json()
    assert body["found"] is True
    assert body["mode"] == "generative"
    assert body["citations"][0]["page"] == 3
    assert "documentId" in body["citations"][0]


def test_ask_validates_question(client):
    res = client.post("/ask", json={"question": ""}, headers={"X-Service-Key": KEY})
    assert res.status_code == 422


def test_upload_rejects_non_pdf(client):
    res = client.post(
        "/documents", files={"file": ("notes.txt", b"hello", "text/plain")}, headers={"X-Service-Key": KEY}
    )
    assert res.status_code == 422
    assert "not a PDF" in res.json()["detail"]


def test_upload_pdf(client, sample_pdf_bytes):
    res = client.post(
        "/documents", files={"file": ("guide.pdf", sample_pdf_bytes, "application/pdf")}, headers={"X-Service-Key": KEY}
    )
    assert res.status_code == 201
    body = res.json()
    assert body["pages"] == 2 and body["chunks"] >= 2 and body["duplicate"] is False


def test_triage_returns_503_when_llm_not_configured(client):
    from app.main import get_agent

    app.dependency_overrides[get_agent] = lambda: None
    res = client.post(
        "/triage",
        json={"requestId": 1, "title": "Pothole", "description": "Big pothole", "location": "Main St"},
        headers={"X-Service-Key": KEY},
    )
    assert res.status_code == 503
    assert "LLM is not configured" in res.json()["detail"]
