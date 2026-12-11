"""Page-aware chunking.

Rules:
* A chunk never crosses a page boundary, so every chunk has exactly one page number to cite.
* Chunks are built from whole sentences up to `max_chars` (~200 tokens, under MiniLM's 256-token limit).
* Consecutive chunks on a page share up to `overlap` characters of trailing sentences, so a fact split
  across a boundary still appears whole in one chunk.
"""

import re
from dataclasses import dataclass

_SENTENCE_END = re.compile(r"(?<=[.!?;:])\s+(?=[A-Z0-9(\"'•\-])")
_HYPHEN_BREAK = re.compile(r"(\w)-\n(\w)")
_MIN_CHUNK_CHARS = 20


@dataclass(frozen=True)
class Chunk:
    page_number: int  # 1-based
    chunk_index: int  # position within the whole document
    text: str


def normalize(text: str) -> str:
    """Join PDF line wraps into paragraphs; keep blank lines as paragraph breaks."""
    text = _HYPHEN_BREAK.sub(r"\1\2", text.replace("\r", ""))
    paragraphs = re.split(r"\n\s*\n", text)
    cleaned = [re.sub(r"\s+", " ", p).strip() for p in paragraphs]
    return "\n\n".join(p for p in cleaned if p)


def split_sentences(text: str, max_chars: int) -> list[str]:
    sentences: list[str] = []
    for paragraph in text.split("\n\n"):
        for sentence in _SENTENCE_END.split(paragraph):
            sentence = sentence.strip()
            if not sentence:
                continue
            if len(sentence) <= max_chars:
                sentences.append(sentence)
            else:
                sentences.extend(_hard_split(sentence, max_chars))
    return sentences


def _hard_split(sentence: str, max_chars: int) -> list[str]:
    """Split an over-long 'sentence' (e.g. a table row dump) on word boundaries."""
    parts, current = [], ""
    for word in sentence.split(" "):
        candidate = f"{current} {word}".strip()
        if len(candidate) > max_chars and current:
            parts.append(current)
            current = word
        else:
            current = candidate
    if current:
        parts.append(current)
    return parts


def chunk_page(text: str, max_chars: int, overlap: int) -> list[str]:
    sentences = split_sentences(normalize(text), max_chars)
    chunks: list[str] = []
    current: list[str] = []
    length = 0

    for sentence in sentences:
        added = len(sentence) + (1 if current else 0)
        if current and length + added > max_chars:
            chunks.append(" ".join(current))
            # carry trailing sentences (up to `overlap` chars) into the next chunk
            carry: list[str] = []
            carry_len = 0
            for prev in reversed(current):
                if carry_len + len(prev) + 1 > overlap:
                    break
                carry.insert(0, prev)
                carry_len += len(prev) + 1
            if carry_len + len(sentence) + 1 > max_chars:
                carry, carry_len = [], 0
            current, length = carry, max(carry_len - 1, 0)
            added = len(sentence) + (1 if current else 0)
        current.append(sentence)
        length += added

    if current:
        chunks.append(" ".join(current))
    return [c for c in chunks if len(c) >= _MIN_CHUNK_CHARS]


def chunk_pages(pages: list[str], max_chars: int = 800, overlap: int = 150) -> list[Chunk]:
    if overlap >= max_chars:
        raise ValueError("overlap must be smaller than max_chars")
    result: list[Chunk] = []
    for page_number, text in enumerate(pages, start=1):
        for piece in chunk_page(text, max_chars, overlap):
            result.append(Chunk(page_number=page_number, chunk_index=len(result), text=piece))
    return result
