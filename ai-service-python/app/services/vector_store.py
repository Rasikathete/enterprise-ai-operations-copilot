import json
import sqlite3
from abc import ABC, abstractmethod
from dataclasses import dataclass
from pathlib import Path
import numpy as np
from app.config import Settings
from app.services.security import is_access_allowed


@dataclass
class StoredChunk:
    document_id: str
    document_name: str
    chunk_index: int
    section_title: str
    content: str
    department: str
    access_level: str
    score: float


@dataclass
class StoredTicketMatch:
    ticket_id: str
    title: str
    category: str
    resolution: str
    score: float


class VectorStoreBase(ABC):
    @abstractmethod
    def upsert_document_chunks(
        self,
        document_id: str,
        document_name: str,
        department: str,
        access_level: str,
        chunks: list[tuple[int, str, str, list[float]]],
    ) -> int:
        ...

    @abstractmethod
    def delete_document(self, document_id: str) -> None:
        ...

    @abstractmethod
    def search_chunks(
        self,
        query_embedding: list[float],
        user_role: str,
        user_department: str,
        top_k: int = 4,
    ) -> list[StoredChunk]:
        ...

    @abstractmethod
    def upsert_tickets(
        self,
        tickets: list[tuple[str, str, str, str, list[float]]],
    ) -> int:
        ...

    @abstractmethod
    def search_similar_tickets(
        self,
        query_embedding: list[float],
        top_k: int = 3,
    ) -> list[StoredTicketMatch]:
        ...

    @abstractmethod
    def counts(self) -> tuple[int, int]:
        ...


class SqliteVectorStore(VectorStoreBase):
    """Embedded SQLite + NumPy cosine-similarity vector store for local dev and testing."""

    def __init__(self, db_path: str) -> None:
        Path(db_path).parent.mkdir(parents=True, exist_ok=True)
        self._db_path = db_path
        self._init_schema()

    def _connect(self) -> sqlite3.Connection:
        return sqlite3.connect(self._db_path)

    def _init_schema(self) -> None:
        with self._connect() as conn:
            conn.execute(
                """
                CREATE TABLE IF NOT EXISTS knowledge_chunks (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    document_id TEXT NOT NULL,
                    document_name TEXT NOT NULL,
                    chunk_index INTEGER NOT NULL,
                    section_title TEXT NOT NULL,
                    content TEXT NOT NULL,
                    department TEXT NOT NULL,
                    access_level TEXT NOT NULL,
                    embedding TEXT NOT NULL
                )
                """
            )
            conn.execute(
                """
                CREATE TABLE IF NOT EXISTS ticket_vectors (
                    ticket_id TEXT PRIMARY KEY,
                    title TEXT NOT NULL,
                    category TEXT NOT NULL,
                    resolution TEXT NOT NULL,
                    embedding TEXT NOT NULL
                )
                """
            )
            conn.commit()

    def upsert_document_chunks(
        self,
        document_id: str,
        document_name: str,
        department: str,
        access_level: str,
        chunks: list[tuple[int, str, str, list[float]]],
    ) -> int:
        with self._connect() as conn:
            conn.execute("DELETE FROM knowledge_chunks WHERE document_id = ?", (document_id,))
            conn.executemany(
                """
                INSERT INTO knowledge_chunks
                    (document_id, document_name, chunk_index, section_title, content, department, access_level, embedding)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?)
                """,
                [
                    (document_id, document_name, idx, sec, content, department, access_level, json.dumps(emb))
                    for idx, sec, content, emb in chunks
                ],
            )
            conn.commit()
        return len(chunks)

    def delete_document(self, document_id: str) -> None:
        with self._connect() as conn:
            conn.execute("DELETE FROM knowledge_chunks WHERE document_id = ?", (document_id,))
            conn.commit()

    def search_chunks(
        self,
        query_embedding: list[float],
        user_role: str,
        user_department: str,
        top_k: int = 4,
    ) -> list[StoredChunk]:
        q = np.array(query_embedding, dtype=np.float32)
        q_norm = float(np.linalg.norm(q))
        if q_norm == 0:
            return []
        q /= q_norm

        with self._connect() as conn:
            rows = conn.execute(
                """
                SELECT document_id, document_name, chunk_index, section_title, content, department, access_level, embedding
                FROM knowledge_chunks
                """
            ).fetchall()

        scored: list[StoredChunk] = []
        for doc_id, doc_name, idx, sec, content, dept, level, emb_json in rows:
            if not is_access_allowed(level, dept, user_role, user_department):
                continue
            vec = np.array(json.loads(emb_json), dtype=np.float32)
            if vec.shape != q.shape:
                continue
            v_norm = float(np.linalg.norm(vec))
            score = float(np.dot(q, vec) / v_norm) if v_norm > 0 else 0.0
            scored.append(
                StoredChunk(
                    document_id=doc_id,
                    document_name=doc_name,
                    chunk_index=idx,
                    section_title=sec,
                    content=content,
                    department=dept,
                    access_level=level,
                    score=round(score, 4),
                )
            )

        scored.sort(key=lambda c: c.score, reverse=True)
        return scored[:top_k]

    def upsert_tickets(self, tickets: list[tuple[str, str, str, str, list[float]]]) -> int:
        with self._connect() as conn:
            conn.executemany(
                """
                INSERT INTO ticket_vectors (ticket_id, title, category, resolution, embedding)
                VALUES (?, ?, ?, ?, ?)
                ON CONFLICT(ticket_id) DO UPDATE SET
                    title = excluded.title,
                    category = excluded.category,
                    resolution = excluded.resolution,
                    embedding = excluded.embedding
                """,
                [(tid, title, cat, res, json.dumps(emb)) for tid, title, cat, res, emb in tickets],
            )
            conn.commit()
        return len(tickets)

    def search_similar_tickets(self, query_embedding: list[float], top_k: int = 3) -> list[StoredTicketMatch]:
        q = np.array(query_embedding, dtype=np.float32)
        q_norm = float(np.linalg.norm(q))
        if q_norm == 0:
            return []
        q /= q_norm

        with self._connect() as conn:
            rows = conn.execute("SELECT ticket_id, title, category, resolution, embedding FROM ticket_vectors").fetchall()

        matches: list[StoredTicketMatch] = []
        for tid, title, cat, res, emb_json in rows:
            vec = np.array(json.loads(emb_json), dtype=np.float32)
            if vec.shape != q.shape:
                continue
            v_norm = float(np.linalg.norm(vec))
            score = float(np.dot(q, vec) / v_norm) if v_norm > 0 else 0.0
            matches.append(
                StoredTicketMatch(
                    ticket_id=tid,
                    title=title,
                    category=cat,
                    resolution=res,
                    score=round(score, 4),
                )
            )
        matches.sort(key=lambda t: t.score, reverse=True)
        return matches[:top_k]

    def counts(self) -> tuple[int, int]:
        with self._connect() as conn:
            c_count = conn.execute("SELECT COUNT(*) FROM knowledge_chunks").fetchone()[0]
            t_count = conn.execute("SELECT COUNT(*) FROM ticket_vectors").fetchone()[0]
        return int(c_count), int(t_count)


class PgVectorStore(VectorStoreBase):
    """PostgreSQL + pgvector production vector store."""

    def __init__(self, dsn: str, dimension: int) -> None:
        import psycopg
        from pgvector.psycopg import register_vector

        self._psycopg = psycopg
        self._register_vector = register_vector
        self._dsn = dsn
        self._dimension = dimension
        self._init_schema()

    def _connect(self):
        conn = self._psycopg.connect(self._dsn)
        self._register_vector(conn)
        return conn

    def _init_schema(self) -> None:
        with self._psycopg.connect(self._dsn, autocommit=True) as conn:
            conn.execute("CREATE EXTENSION IF NOT EXISTS vector")
            conn.execute(
                f"""
                CREATE TABLE IF NOT EXISTS knowledge_chunks (
                    id BIGSERIAL PRIMARY KEY,
                    document_id TEXT NOT NULL,
                    document_name TEXT NOT NULL,
                    chunk_index INTEGER NOT NULL,
                    section_title TEXT NOT NULL,
                    content TEXT NOT NULL,
                    department TEXT NOT NULL,
                    access_level TEXT NOT NULL,
                    embedding VECTOR({self._dimension}) NOT NULL
                )
                """
            )
            conn.execute(
                f"""
                CREATE TABLE IF NOT EXISTS ticket_vectors (
                    ticket_id TEXT PRIMARY KEY,
                    title TEXT NOT NULL,
                    category TEXT NOT NULL,
                    resolution TEXT NOT NULL,
                    embedding VECTOR({self._dimension}) NOT NULL
                )
                """
            )

    def upsert_document_chunks(
        self,
        document_id: str,
        document_name: str,
        department: str,
        access_level: str,
        chunks: list[tuple[int, str, str, list[float]]],
    ) -> int:
        with self._connect() as conn:
            conn.execute("DELETE FROM knowledge_chunks WHERE document_id = %s", (document_id,))
            with conn.cursor() as cur:
                cur.executemany(
                    """
                    INSERT INTO knowledge_chunks
                        (document_id, document_name, chunk_index, section_title, content, department, access_level, embedding)
                    VALUES (%s, %s, %s, %s, %s, %s, %s, %s)
                    """,
                    [
                        (document_id, document_name, idx, sec, content, department, access_level, np.array(emb, dtype=np.float32))
                        for idx, sec, content, emb in chunks
                    ],
                )
            conn.commit()
        return len(chunks)

    def delete_document(self, document_id: str) -> None:
        with self._connect() as conn:
            conn.execute("DELETE FROM knowledge_chunks WHERE document_id = %s", (document_id,))
            conn.commit()

    def search_chunks(
        self,
        query_embedding: list[float],
        user_role: str,
        user_department: str,
        top_k: int = 4,
    ) -> list[StoredChunk]:
        q_vec = np.array(query_embedding, dtype=np.float32)
        with self._connect() as conn:
            rows = conn.execute(
                """
                SELECT document_id, document_name, chunk_index, section_title, content, department, access_level,
                       1 - (embedding <=> %s) AS similarity
                FROM knowledge_chunks
                ORDER BY embedding <=> %s
                LIMIT %s
                """,
                (q_vec, q_vec, top_k * 4),
            ).fetchall()

        results: list[StoredChunk] = []
        for doc_id, doc_name, idx, sec, content, dept, level, score in rows:
            if is_access_allowed(level, dept, user_role, user_department):
                results.append(
                    StoredChunk(
                        document_id=doc_id,
                        document_name=doc_name,
                        chunk_index=idx,
                        section_title=sec,
                        content=content,
                        department=dept,
                        access_level=level,
                        score=round(float(score), 4),
                    )
                )
                if len(results) >= top_k:
                    break
        return results

    def upsert_tickets(self, tickets: list[tuple[str, str, str, str, list[float]]]) -> int:
        with self._connect() as conn:
            with conn.cursor() as cur:
                cur.executemany(
                    """
                    INSERT INTO ticket_vectors (ticket_id, title, category, resolution, embedding)
                    VALUES (%s, %s, %s, %s, %s)
                    ON CONFLICT (ticket_id) DO UPDATE SET
                        title = EXCLUDED.title,
                        category = EXCLUDED.category,
                        resolution = EXCLUDED.resolution,
                        embedding = EXCLUDED.embedding
                    """,
                    [(tid, title, cat, res, np.array(emb, dtype=np.float32)) for tid, title, cat, res, emb in tickets],
                )
            conn.commit()
        return len(tickets)

    def search_similar_tickets(self, query_embedding: list[float], top_k: int = 3) -> list[StoredTicketMatch]:
        q_vec = np.array(query_embedding, dtype=np.float32)
        with self._connect() as conn:
            rows = conn.execute(
                """
                SELECT ticket_id, title, category, resolution, 1 - (embedding <=> %s) AS similarity
                FROM ticket_vectors
                ORDER BY embedding <=> %s
                LIMIT %s
                """,
                (q_vec, q_vec, top_k),
            ).fetchall()
        return [
            StoredTicketMatch(
                ticket_id=tid,
                title=title,
                category=cat,
                resolution=res,
                score=round(float(score), 4),
            )
            for tid, title, cat, res, score in rows
        ]

    def counts(self) -> tuple[int, int]:
        with self._connect() as conn:
            c_count = conn.execute("SELECT COUNT(*) FROM knowledge_chunks").fetchone()[0]
            t_count = conn.execute("SELECT COUNT(*) FROM ticket_vectors").fetchone()[0]
        return int(c_count), int(t_count)


def create_vector_store(settings: Settings, dimension: int) -> VectorStoreBase:
    if settings.vector_store.lower() == "pgvector":
        return PgVectorStore(settings.postgres_dsn, dimension)
    return SqliteVectorStore(settings.sqlite_vector_db_path)
