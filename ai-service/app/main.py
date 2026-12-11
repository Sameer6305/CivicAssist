import logging
from contextlib import asynccontextmanager
from typing import Annotated

from fastapi import Depends, FastAPI, File, HTTPException, Request, UploadFile, status
from fastapi.concurrency import run_in_threadpool

from app.config import Settings, get_settings
from app.db import create_pool, init_schema
from app.llm import OpenAICompatibleChat
from app.rag.embeddings import SentenceTransformerEmbedder
from app.rag.pdf import InvalidPdfError
from app.rag.service import RagService
from app.rag.store import PgVectorStore, StoredDocument
from app.schemas import AskRequest, AskResponse, DocumentInfo, HealthResponse, UploadResponse
from app.security import require_service_key

logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(name)s: %(message)s")
log = logging.getLogger("civicassist.ai")


@asynccontextmanager
async def lifespan(app: FastAPI):
    settings = get_settings()
    pool = create_pool(settings)
    init_schema(pool, settings.embedding_dim)
    log.info("Loading embedding model %s ...", settings.embedding_model)
    embedder = SentenceTransformerEmbedder(settings.embedding_model, settings.embedding_dim)
    llm = OpenAICompatibleChat(settings)
    log.info("LLM %s (%s)", settings.llm_model, "configured" if llm.configured else "NOT configured")

    app.state.pool = pool
    app.state.rag = RagService(settings, PgVectorStore(pool), embedder, llm)
    yield
    pool.close()


app = FastAPI(title="CivicAssist AI service", version="0.1.0", lifespan=lifespan)


def get_rag(request: Request) -> RagService:
    return request.app.state.rag


Rag = Annotated[RagService, Depends(get_rag)]
ServiceKey = Depends(require_service_key)


@app.get("/health", response_model=HealthResponse)
def health(request: Request, settings: Annotated[Settings, Depends(get_settings)]) -> HealthResponse:
    try:
        with request.app.state.pool.connection() as conn:
            conn.execute("SELECT 1")
        db_ok = True
    except Exception:  # noqa: BLE001 - health must never raise
        db_ok = False
    return HealthResponse(
        status="ok" if db_ok else "degraded",
        database=db_ok,
        llm_configured=settings.llm_configured,
        llm_model=settings.llm_model,
        embedding_model=settings.embedding_model,
    )


@app.post("/documents", response_model=UploadResponse, status_code=201, dependencies=[ServiceKey])
async def upload_document(
    rag: Rag,
    settings: Annotated[Settings, Depends(get_settings)],
    file: Annotated[UploadFile, File(description="A text-based PDF")],
) -> UploadResponse:
    data = await file.read(settings.max_upload_mb * 1024 * 1024 + 1)
    if len(data) > settings.max_upload_mb * 1024 * 1024:
        raise HTTPException(status.HTTP_413_CONTENT_TOO_LARGE, f"PDF is larger than {settings.max_upload_mb} MB.")
    filename = (file.filename or "document.pdf").rsplit("/", 1)[-1][:255]
    try:
        # Embedding is CPU-bound: run it off the event loop.
        result = await run_in_threadpool(rag.ingest_pdf, filename, data)
    except InvalidPdfError as exc:
        raise HTTPException(status.HTTP_422_UNPROCESSABLE_CONTENT, str(exc)) from exc
    return UploadResponse(**_doc(result.document).model_dump(), duplicate=result.duplicate)


@app.get("/documents", response_model=list[DocumentInfo], dependencies=[ServiceKey])
def list_documents(request: Request) -> list[DocumentInfo]:
    store = PgVectorStore(request.app.state.pool)
    return [_doc(d) for d in store.list_documents()]


@app.post("/ask", response_model=AskResponse, dependencies=[ServiceKey])
def ask(body: AskRequest, rag: Rag) -> AskResponse:
    try:
        return rag.ask(body.question)
    except Exception as exc:
        log.exception("ask failed")
        raise HTTPException(status.HTTP_502_BAD_GATEWAY, "The language model request failed.") from exc


def _doc(d: StoredDocument) -> DocumentInfo:
    return DocumentInfo(
        document_id=d.id, filename=d.filename, pages=d.pages, chunks=d.chunks, uploaded_at=d.uploaded_at
    )
