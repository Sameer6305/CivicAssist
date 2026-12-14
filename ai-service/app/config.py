from functools import lru_cache
from pathlib import Path

from pydantic_settings import BaseSettings, SettingsConfigDict

_REPO_ENV = Path(__file__).resolve().parents[2] / ".env"


class Settings(BaseSettings):
    """All settings come from environment variables (or the repo's .env file in local dev)."""

    model_config = SettingsConfigDict(env_file=(_REPO_ENV, ".env"), extra="ignore")

    # pgvector
    database_url: str | None = None
    pg_host: str = "localhost"
    pg_port: int = 5433
    pg_user: str = "civic"
    pg_password: str = ""
    pg_db: str = "civicassist"

    # Shared secret the .NET API sends in X-Service-Key
    ai_service_key: str = ""

    # LLM (any OpenAI-compatible endpoint: Groq, Ollama, OpenAI, ...)
    llm_base_url: str = "https://api.groq.com/openai/v1"
    llm_api_key: str = ""
    llm_model: str = "llama-3.3-70b-versatile"
    llm_timeout_seconds: float = 30.0

    # Embeddings + retrieval
    embedding_model: str = "sentence-transformers/all-MiniLM-L6-v2"
    embedding_dim: int = 384
    chunk_max_chars: int = 800
    chunk_overlap_chars: int = 150
    rag_top_k: int = 5
    rag_min_score: float = 0.35
    max_upload_mb: int = 20

    # Triage agent: tools call back into the .NET API's internal endpoints
    api_base_url: str = "http://localhost:5080"
    triage_max_iterations: int = 6
    triage_timeout_seconds: float = 45.0

    @property
    def dsn(self) -> str:
        if self.database_url:
            return self.database_url
        return (
            f"host={self.pg_host} port={self.pg_port} dbname={self.pg_db} "
            f"user={self.pg_user} password={self.pg_password}"
        )

    @property
    def llm_configured(self) -> bool:
        return bool(self.llm_api_key and self.llm_base_url and self.llm_model)


@lru_cache
def get_settings() -> Settings:
    return Settings()
