from io import BytesIO

from pypdf import PdfReader
from pypdf.errors import PdfReadError


class InvalidPdfError(ValueError):
    pass


def extract_pages(data: bytes) -> list[str]:
    """Return the text of each page (index 0 = page 1)."""
    if not data.startswith(b"%PDF"):
        raise InvalidPdfError("File is not a PDF.")
    try:
        reader = PdfReader(BytesIO(data))
        if reader.is_encrypted:
            raise InvalidPdfError("Encrypted PDFs are not supported.")
        pages = [page.extract_text() or "" for page in reader.pages]
    except PdfReadError as exc:
        raise InvalidPdfError(f"Could not read PDF: {exc}") from exc

    if not any(p.strip() for p in pages):
        raise InvalidPdfError("PDF has no extractable text (scanned images are not supported).")
    return pages
