from io import BytesIO

import pytest
from reportlab.lib.pagesizes import A4
from reportlab.pdfgen import canvas


@pytest.fixture
def sample_pdf_bytes() -> bytes:
    """A small two-page text PDF built in memory."""
    buffer = BytesIO()
    pdf = canvas.Canvas(buffer, pagesize=A4)
    for page_text in (
        ["Streetlight Policy.", "Outages are repaired within 72 hours.", "Report them online or by phone."],
        ["Pothole Policy.", "Potholes deeper than 5 cm are High priority.", "Crews respond within 48 hours."],
    ):
        y = 800
        for line in page_text:
            pdf.drawString(72, y, line)
            y -= 18
        pdf.showPage()
    pdf.save()
    return buffer.getvalue()
