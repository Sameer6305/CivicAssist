from app.rag.service import NOT_FOUND_MESSAGE, RagService, finalize_answer
from tests.fakes import FakeEmbedder, FakeLlm, FakeStore, hit, make_settings

HITS = [
    hit("Streetlight outages are repaired within 72 hours of being reported.", page=2, filename="roads.pdf"),
    hit("Potholes deeper than 5 cm are classed as High priority.", page=4, filename="roads.pdf"),
]


def service(hits, llm=None, **settings):
    return RagService(make_settings(**settings), FakeStore(hits=hits), FakeEmbedder(), llm)


def test_no_relevant_passages_returns_not_found_without_calling_llm():
    llm = FakeLlm("should not be used [1]")
    result = service([hit("unrelated", score=0.1)], llm).ask("What is the parking fine?")
    assert result.found is False
    assert result.answer == NOT_FOUND_MESSAGE
    assert result.citations == []
    assert llm.calls == []


def test_generative_answer_keeps_only_used_citations():
    llm = FakeLlm("Streetlights are fixed within 72 hours [1].")
    result = service(HITS, llm).ask("How fast are streetlights fixed?")
    assert result.found and result.mode == "generative"
    assert [c.marker for c in result.citations] == [1]
    assert result.citations[0].page == 2
    assert result.citations[0].filename == "roads.pdf"


def test_prompt_contains_numbered_passages_with_sources():
    llm = FakeLlm("Answer [2].")
    service(HITS, llm).ask("pothole priority?")
    user_prompt = llm.calls[0][1]["content"]
    assert "[1] (source: roads.pdf, page 2)" in user_prompt
    assert "[2] (source: roads.pdf, page 4)" in user_prompt
    assert user_prompt.endswith("Question: pothole priority?")


def test_model_not_found_token_becomes_fallback():
    result = service(HITS, FakeLlm("NOT_FOUND")).ask("Who is the mayor?")
    assert result.found is False
    assert result.answer == NOT_FOUND_MESSAGE


def test_hallucinated_markers_are_removed():
    result = finalize_answer("Fixed in 72 hours [1][7].", HITS)
    assert result.answer == "Fixed in 72 hours [1]."
    assert [c.marker for c in result.citations] == [1]


def test_answer_without_any_valid_citation_is_rejected():
    result = finalize_answer("Streetlights are fixed quickly.", HITS)
    assert result.found is False


def test_extractive_mode_when_llm_not_configured():
    result = service(HITS, llm=None).ask("How fast are streetlights fixed?")
    assert result.found and result.mode == "extractive"
    assert [c.marker for c in result.citations] == [1, 2]
    assert "[1]" in result.answer


def test_ingest_is_idempotent_by_content_hash(sample_pdf_bytes):
    svc = service([])
    first = svc.ingest_pdf("guide.pdf", sample_pdf_bytes)
    second = svc.ingest_pdf("renamed.pdf", sample_pdf_bytes)
    assert first.duplicate is False and second.duplicate is True
    assert second.document.id == first.document.id
    assert first.document.chunks > 0
