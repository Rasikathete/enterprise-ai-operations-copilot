import io
import re
from dataclasses import dataclass
from pathlib import Path
from docx import Document as DocxDocument
from langchain_text_splitters import RecursiveCharacterTextSplitter
from pypdf import PdfReader


@dataclass
class DocumentChunk:
    chunk_index: int
    section_title: str
    content: str


_HEADING_RE = re.compile(r"^(#{1,4}\s+.+|\d+\.\s+[A-Z][^\n]{2,80})$")


def extract_text_from_bytes(filename: str, raw_bytes: bytes) -> str:
    """Extract plain text from PDF, DOCX, TXT, or MD files."""
    ext = Path(filename).suffix.lower()
    if ext == ".pdf":
        reader = PdfReader(io.BytesIO(raw_bytes))
        pages = [page.extract_text() or "" for page in reader.pages]
        return "\n\n".join(p.strip() for p in pages if p.strip())

    if ext == ".docx":
        doc = DocxDocument(io.BytesIO(raw_bytes))
        paragraphs = [p.text.strip() for p in doc.paragraphs if p.text.strip()]
        return "\n\n".join(paragraphs)

    if ext in {".txt", ".md", ".csv"}:
        try:
            return raw_bytes.decode("utf-8")
        except UnicodeDecodeError:
            return raw_bytes.decode("latin-1", errors="replace")

    raise ValueError(f"Unsupported document format: '{ext}'. Allowed formats: .pdf, .docx, .txt, .md")


def _split_into_sections(text: str) -> list[tuple[str, str]]:
    """Split text into (section_title, section_body) tuples to preserve citation sections."""
    lines = text.splitlines()
    sections: list[tuple[str, list[str]]] = []
    current_title = "Overview"
    current_lines: list[str] = []

    for line in lines:
        stripped = line.strip()
        if _HEADING_RE.match(stripped):
            if current_lines and "\n".join(current_lines).strip():
                sections.append((current_title, current_lines))
            current_title = stripped.lstrip("#").strip()
            current_lines = [stripped]
        else:
            current_lines.append(line)

    if current_lines and "\n".join(current_lines).strip():
        sections.append((current_title, current_lines))

    return [(title, "\n".join(body).strip()) for title, body in sections if "\n".join(body).strip()]


def chunk_document(text: str, chunk_size: int = 650, chunk_overlap: int = 100) -> list[DocumentChunk]:
    """Split a document into section-aware overlapping chunks using LangChain's splitter."""
    splitter = RecursiveCharacterTextSplitter(
        chunk_size=chunk_size,
        chunk_overlap=chunk_overlap,
        separators=["\n\n", "\n", ". ", " ", ""],
    )
    sections = _split_into_sections(text)
    chunks: list[DocumentChunk] = []
    idx = 0
    for section_title, section_body in sections:
        parts = splitter.split_text(section_body)
        for part in parts:
            cleaned = part.strip()
            if cleaned:
                chunks.append(DocumentChunk(chunk_index=idx, section_title=section_title, content=cleaned))
                idx += 1
    return chunks
