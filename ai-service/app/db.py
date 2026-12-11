from pgvector.psycopg import register_vector
from psycopg import Connection
from psycopg_pool import ConnectionPool

from app.config import Settings


def _configure(conn: Connection) -> None:
    register_vector(conn)


def create_pool(settings: Settings) -> ConnectionPool:
    pool = ConnectionPool(settings.dsn, min_size=1, max_size=5, configure=_configure, open=False)
    pool.open(wait=True, timeout=30)
    return pool


def init_schema(pool: ConnectionPool, dim: int) -> None:
    """Idempotent schema setup (the 'vector' extension itself is created by db/pgvector/init.sql)."""
    with pool.connection() as conn:
        conn.execute("CREATE EXTENSION IF NOT EXISTS vector")
        conn.execute(
            """
            CREATE TABLE IF NOT EXISTS documents (
                id          uuid PRIMARY KEY DEFAULT gen_random_uuid(),
                filename    text NOT NULL,
                sha256      char(64) NOT NULL UNIQUE,
                pages       int NOT NULL,
                chunks      int NOT NULL,
                uploaded_at timestamptz NOT NULL DEFAULT now()
            )
            """
        )
        conn.execute(
            f"""
            CREATE TABLE IF NOT EXISTS chunks (
                id          bigserial PRIMARY KEY,
                document_id uuid NOT NULL REFERENCES documents(id) ON DELETE CASCADE,
                page_number int NOT NULL,
                chunk_index int NOT NULL,
                content     text NOT NULL,
                embedding   vector({dim}) NOT NULL
            )
            """
        )
        conn.execute("CREATE INDEX IF NOT EXISTS ix_chunks_document ON chunks (document_id)")
        conn.execute(
            "CREATE INDEX IF NOT EXISTS ix_chunks_embedding ON chunks USING hnsw (embedding vector_cosine_ops)"
        )
