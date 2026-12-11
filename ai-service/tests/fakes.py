from dataclasses import dataclass, field
from datetime import UTC, datetime
from types import SimpleNamespace
from uuid import uuid4

import numpy as np

from app.config import Settings
from app.rag.store import SearchHit, StoredDocument


def make_settings(**overrides) -> Settings:
    base = dict(
        llm_api_key="", ai_service_key="", rag_top_k=5, rag_min_score=0.35, chunk_max_chars=300, chunk_overlap_chars=60
    )
    base.update(overrides)
    return Settings(_env_file=None, **base)


class FakeEmbedder:
    dim = 3

    def embed(self, texts: list[str]) -> np.ndarray:
        return np.ones((len(texts), self.dim), dtype=np.float32)


@dataclass
class FakeStore:
    hits: list[SearchHit] = field(default_factory=list)
    docs: list[StoredDocument] = field(default_factory=list)
    shas: dict[str, StoredDocument] = field(default_factory=dict)
    added_chunks: list = field(default_factory=list)

    def find_by_sha(self, sha256):
        return self.shas.get(sha256)

    def add_document(self, filename, sha256, pages, chunks, vectors):
        doc = StoredDocument(uuid4(), filename, pages, len(chunks), datetime.now(UTC))
        self.shas[sha256] = doc
        self.docs.append(doc)
        self.added_chunks.extend(chunks)
        return doc

    def list_documents(self):
        return list(self.docs)

    def search(self, vector, k):
        return self.hits[:k]


class FakeLlm:
    """Returns a canned reply and records the prompt it was given."""

    model = "fake-model"
    configured = True

    def __init__(self, reply: str):
        self.reply = reply
        self.calls: list[list[dict]] = []

    def complete(self, messages, **kwargs):
        self.calls.append(messages)
        return SimpleNamespace(content=self.reply, tool_calls=None)


def hit(content: str, score: float = 0.8, page: int = 1, filename: str = "policy.pdf") -> SearchHit:
    return SearchHit(document_id=uuid4(), filename=filename, page_number=page, content=content, score=score)
