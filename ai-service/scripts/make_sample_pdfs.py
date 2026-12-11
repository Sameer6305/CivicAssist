"""Generate sample policy PDFs for the fictional City of Riverton (demo data only).

Usage:  uv run python scripts/make_sample_pdfs.py  [output_dir]
"""

import sys
from pathlib import Path

from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import getSampleStyleSheet
from reportlab.platypus import PageBreak, Paragraph, SimpleDocTemplate, Spacer

DISCLAIMER = "SAMPLE DOCUMENT - City of Riverton is fictional. Created as demo data for CivicAssist."

DOCS: dict[str, list[tuple[str, list[str]]]] = {
    "riverton-street-and-road-service-standards.pdf": [
        (
            "1. Purpose and scope",
            [
                "This document sets the service standards of the City of Riverton Public Works and Transportation "
                "departments for streetlights, roads, footpaths and traffic signals. It tells residents what to "
                "expect after they report a problem and how requests are prioritised.",
                "Requests can be submitted through the CivicAssist portal, by calling the city helpline on "
                "1800-555-0199 (available 24 hours a day), or in person at any ward office between 9:00 and 17:00 "
                "on working days.",
            ],
        ),
        (
            "2. Priority levels",
            [
                "Critical: an immediate danger to life or property, for example exposed or sparking electrical wires, "
                "a collapsed road surface, or a traffic signal that is completely dark at a major junction. Crews are "
                "dispatched within 4 hours, 24 hours a day, 7 days a week.",
                "High: a hazard that is likely to cause injury or damage, for example a pothole deeper than 5 cm on a "
                "main road, or three or more consecutive streetlights out on the same street. Target response: within "
                "48 hours.",
                "Medium: a defect that affects comfort or convenience, for example a single streetlight out or a "
                "cracked footpath slab. Target response: within 5 working days.",
                "Low: cosmetic issues such as faded road markings or damaged signage that is still readable. Target "
                "response: within 20 working days.",
            ],
        ),
        ("", []),
        (
            "3. Streetlights",
            [
                "A single streetlight outage is repaired within 72 hours of being reported. Where the fault is in an "
                "underground cable, repair may take up to 10 working days; a temporary light is installed within 48 "
                "hours if the street has no other working light.",
                "Residents should note the pole number printed on a metal tag about two metres above the ground. "
                "Including the pole number in the request speeds up the repair.",
                "Streetlights that flicker or stay on during the day are treated as Medium priority.",
            ],
        ),
        (
            "4. Potholes and road damage",
            [
                "Potholes are measured by the inspecting engineer. Potholes deeper than 5 cm or wider than 30 cm on "
                "a main road are High priority. Potholes on residential lanes are Medium priority unless they are "
                "near a school, hospital or bus stop, in which case they are High priority.",
                "Road cave-ins and sinkholes are always Critical. The area is barricaded first and permanent repair "
                "is scheduled after a structural inspection.",
                "Residents may claim compensation for vehicle damage caused by a reported pothole that was not "
                "repaired within its target response time. Claims must be filed within 30 days with photographs and "
                "a repair invoice.",
            ],
        ),
        ("", []),
        (
            "5. Traffic signals and signage",
            [
                "A traffic signal that is completely dark is Critical. A signal with a single failed lamp is High "
                "priority. Missing stop or give-way signs are High priority; other missing signs are Medium.",
            ],
        ),
        (
            "6. Updates and complaints",
            [
                "Residents receive a status update when their request is assigned, when work starts and when it is "
                "resolved. If a request is not resolved within its target time, residents may escalate it to the "
                "Ward Officer, who must respond within 3 working days.",
            ],
        ),
    ],
    "riverton-waste-water-and-permits-guide.pdf": [
        (
            "1. Household waste collection",
            [
                "Household garbage is collected twice a week. Wet (organic) waste is collected on Monday and "
                "Thursday; dry recyclable waste is collected on Tuesday. Bins must be placed at the kerb by 7:00 on "
                "collection day.",
                "A missed collection should be reported within 48 hours. The Sanitation department will collect "
                "missed waste within one working day of the report. Missed collections affecting a whole street are "
                "treated as High priority.",
                "Bulky items such as furniture and appliances are collected free of charge once per quarter per "
                "household. Book a bulky pickup through the portal at least 3 days in advance.",
            ],
        ),
        (
            "2. Illegal dumping",
            [
                "Illegal dumping on public land can be reported anonymously. The fine for illegal dumping is 5,000 "
                "rupees for a first offence and 15,000 rupees for repeat offences.",
            ],
        ),
        ("", []),
        (
            "3. Water supply and sewers",
            [
                "A burst water main or a leak that floods a road is Critical and handled by Water & Utilities within "
                "4 hours. A leaking pipe on a footpath or a low-pressure complaint is High priority and handled "
                "within 24 hours.",
                "Sewer overflows and blocked drains that flood homes or shops are Critical. Blocked drains without "
                "flooding are Medium priority.",
                "Planned water supply interruptions are announced at least 48 hours in advance on the city website "
                "and by SMS to registered households.",
            ],
        ),
        ("", []),
        (
            "4. Shop and establishment licences",
            [
                "Every shop, office or commercial establishment needs a Shop and Establishment Licence. Licences are "
                "valid for 5 years.",
                "Renewal must be applied for at least 30 days before the licence expires. The renewal application "
                "requires: the existing licence certificate, proof of address of the premises, the owner's photo "
                "identity proof, and the latest property tax receipt.",
                "The renewal fee is 1,000 rupees for establishments with fewer than 10 employees and 2,500 rupees "
                "for larger establishments. A late renewal attracts a penalty of 100 rupees per month of delay.",
                "Applications are processed by the Licensing & Permits department within 15 working days.",
            ],
        ),
        (
            "5. Event and road-use permits",
            [
                "Events on public roads or in parks need a permit from Licensing & Permits, applied for at least 14 "
                "days in advance. Construction material may not be stored on a public road for more than 48 hours "
                "without a road-use permit.",
            ],
        ),
    ],
}


def build(output_dir: Path) -> list[Path]:
    output_dir.mkdir(parents=True, exist_ok=True)
    styles = getSampleStyleSheet()
    written = []
    for filename, sections in DOCS.items():
        path = output_dir / filename
        doc = SimpleDocTemplate(str(path), pagesize=A4, title=filename.removesuffix(".pdf").replace("-", " ").title())
        story = [
            Paragraph(doc.title, styles["Title"]),
            Paragraph(DISCLAIMER, styles["Italic"]),
            Spacer(1, 12),
        ]
        for heading, paragraphs in sections:
            if not heading:
                story.append(PageBreak())
                continue
            story.append(Paragraph(heading, styles["Heading2"]))
            story += [Paragraph(p, styles["BodyText"]) for p in paragraphs]
            story.append(Spacer(1, 8))
        doc.build(story)
        written.append(path)
    return written


if __name__ == "__main__":
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2] / "docs" / "sample-pdfs"
    for p in build(out):
        print(p)
