import pytest

from app.rag.chunking import chunk_pages, normalize, split_sentences


def sentences(n: int, words: int = 12) -> str:
    return " ".join(f"Sentence {i} " + "word " * words + "end." for i in range(n))


def test_normalize_joins_wrapped_lines_and_keeps_paragraphs():
    raw = "Street lights are re-\npaired within\nthree days.\n\nNew paragraph here."
    assert normalize(raw) == "Street lights are repaired within three days.\n\nNew paragraph here."


def test_chunks_respect_max_chars():
    chunks = chunk_pages([sentences(60)], max_chars=300, overlap=80)
    assert len(chunks) > 1
    assert all(len(c.text) <= 300 for c in chunks)


def test_chunks_never_cross_pages_and_carry_page_numbers():
    chunks = chunk_pages([sentences(5), "", sentences(5)], max_chars=300, overlap=50)
    assert {c.page_number for c in chunks} == {1, 3}  # empty page 2 produces nothing
    assert [c.chunk_index for c in chunks] == list(range(len(chunks)))
    page1_text = " ".join(c.text for c in chunks if c.page_number == 1)
    assert "Sentence 0" in page1_text
    assert all("Sentence" in c.text for c in chunks)


def test_consecutive_chunks_overlap():
    chunks = chunk_pages([sentences(30)], max_chars=300, overlap=120)
    for prev, nxt in zip(chunks, chunks[1:], strict=False):
        last_sentence = prev.text.rsplit("Sentence", 1)[1]
        assert last_sentence in nxt.text, "the last sentence of a chunk should start the next one"


def test_overlong_sentence_is_hard_split():
    long = "word " * 400
    parts = split_sentences(long, max_chars=200)
    assert len(parts) > 1
    assert all(len(p) <= 200 for p in parts)


def test_tiny_fragments_are_dropped():
    assert chunk_pages(["Page 3"], max_chars=300, overlap=50) == []


def test_overlap_must_be_smaller_than_max():
    with pytest.raises(ValueError):
        chunk_pages(["text"], max_chars=100, overlap=100)
