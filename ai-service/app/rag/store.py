from dataclasses import dataclass
from datetime import datetime
from typing import Protocol
from uuid import UUID

import numpy as np
from psycopg.rows import dict_row
from psycopg_pool import ConnectionPool

from app.rag.chunking import Chunk


@dataclass(frozen=True)
class StoredDocument:
    id: UUID
    filename: str
    pages: int
    chunks: int
    uploaded_at: datetime


@dataclass(frozen=True)
class SearchHit:
    document_id: UUID
    filename: str
    page_number: int
    content: str
    score: float  # cosine similarity, 1.0 = identical


class VectorStore(Protocol):
    def find_by_sha(self, sha256: str) -> StoredDocument | None: ...
    def add_document(
        self, filename: str, sha256: str, pages: int, chunks: list[Chunk], vectors: np.ndarray
    ) -> StoredDocument: ...
    def list_documents(self) -> list[StoredDocument]: ...
    def search(self, vector: np.ndarray, k: int) -> list[SearchHit]: ...


class PgVectorStore:
    def __init__(self, pool: ConnectionPool):
        self._pool = pool

    def find_by_sha(self, sha256: str) -> StoredDocument | None:
        with self._pool.connection() as conn, conn.cursor(row_factory=dict_row) as cur:
            cur.execute("SELECT id, filename, pages, chunks, uploaded_at FROM documents WHERE sha256 = %s", (sha256,))
            row = cur.fetchone()
            return StoredDocument(**row) if row else None

    def add_document(
        self, filename: str, sha256: str, pages: int, chunks: list[Chunk], vectors: np.ndarray
    ) -> StoredDocument:
        # One transaction: either the document and all its chunks are stored, or nothing is.
        with self._pool.connection() as conn, conn.transaction(), conn.cursor(row_factory=dict_row) as cur:
            cur.execute(
                """
                INSERT INTO documents (filename, sha256, pages, chunks)
                VALUES (%s, %s, %s, %s)
                RETURNING id, filename, pages, chunks, uploaded_at
                """,
                (filename, sha256, pages, len(chunks)),
            )
            doc = StoredDocument(**cur.fetchone())
            cur.executemany(
                """
                INSERT INTO chunks (document_id, page_number, chunk_index, content, embedding)
                VALUES (%s, %s, %s, %s, %s)
                """,
                [(doc.id, c.page_number, c.chunk_index, c.text, v) for c, v in zip(chunks, vectors, strict=True)],
            )
            return doc

    def list_documents(self) -> list[StoredDocument]:
        with self._pool.connection() as conn, conn.cursor(row_factory=dict_row) as cur:
            cur.execute("SELECT id, filename, pages, chunks, uploaded_at FROM documents ORDER BY uploaded_at DESC")
            return [StoredDocument(**row) for row in cur.fetchall()]

    def search(self, vector: np.ndarray, k: int) -> list[SearchHit]:
        # <=> is pgvector's cosine distance; similarity = 1 - distance. Uses the HNSW index.
        with self._pool.connection() as conn, conn.cursor(row_factory=dict_row) as cur:
            cur.execute(
                """
                SELECT c.document_id, d.filename, c.page_number, c.content,
                       1 - (c.embedding <=> %(v)s) AS score
                FROM chunks c
                JOIN documents d ON d.id = c.document_id
                ORDER BY c.embedding <=> %(v)s
                LIMIT %(k)s
                """,
                {"v": vector, "k": k},
            )
            return [SearchHit(**row) for row in cur.fetchall()]
