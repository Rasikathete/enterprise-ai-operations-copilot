from functools import lru_cache
from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    """Configuration for the EnterpriseAI Python AI & RAG microservice."""

    model_config = SettingsConfigDict(env_file=".env", env_file_encoding="utf-8", extra="ignore")

    app_name: str = "EnterpriseAI AI & RAG Service"
    environment: str = "development"
    openai_api_key: str | None = None
    openai_chat_model: str = "gpt-4o-mini"
    openai_embedding_model: str = "text-embedding-3-small"

    # "sqlite" for zero-config local execution; "pgvector" for PostgreSQL + pgvector in Docker/Prod
    vector_store: str = "sqlite"
    sqlite_vector_db_path: str = "./data/vectors.db"
    postgres_dsn: str = "postgresql://enterprise:enterprise_pass@postgres:5432/enterpriseai"

    # Embedding dimensions: 1536 for text-embedding-3-small, 384 for local deterministic embedder
    openai_embedding_dim: int = 1536
    local_embedding_dim: int = 384

    similarity_threshold: float = 0.24
    chunk_size: int = 650
    chunk_overlap: int = 100
    internal_api_key: str = "enterprise-ai-internal-key"


@lru_cache
def get_settings() -> Settings:
    return Settings()
