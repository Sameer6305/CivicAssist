from datetime import datetime
from typing import Literal
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field
from pydantic.alias_generators import to_camel


class ApiModel(BaseModel):
    """JSON uses camelCase (matches the .NET API); Python code uses snake_case."""

    model_config = ConfigDict(alias_generator=to_camel, populate_by_name=True)


class AskRequest(ApiModel):
    question: str = Field(min_length=3, max_length=1000)


class Citation(ApiModel):
    marker: int
    document_id: UUID
    filename: str
    page: int
    snippet: str
    score: float


class AskResponse(ApiModel):
    found: bool
    answer: str
    # generative = LLM wrote the answer; extractive = no LLM configured, best passages returned
    mode: Literal["generative", "extractive", "none"]
    citations: list[Citation] = []


class DocumentInfo(ApiModel):
    document_id: UUID
    filename: str
    pages: int
    chunks: int
    uploaded_at: datetime


class UploadResponse(DocumentInfo):
    duplicate: bool = False


class HealthResponse(ApiModel):
    status: str
    database: bool
    llm_configured: bool
    llm_model: str
    embedding_model: str
