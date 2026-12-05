import hashlib
import re
import numpy as np
from openai import OpenAI
from app.config import Settings

_TOKEN_RE = re.compile(r"[a-z0-9]{2,}")

# Domain synonym expansion helps local deterministic embeddings match enterprise terminology
_SYNONYMS: dict[str, tuple[str, ...]] = {
    "vpn": ("anyconnect", "wireguard", "tunnel", "remote", "gateway", "network"),
    "leave": ("casual", "sick", "earned", "pto", "vacation", "absence", "holiday"),
    "casual": ("leave", "pto", "personal"),
    "payroll": ("salary", "payslip", "paycheck", "wage", "compensation", "deposit", "tax"),
    "salary": ("payroll", "payslip", "deposit", "pay"),
    "software": ("license", "access", "okta", "sso", "application", "app", "seat"),
    "access": ("permission", "okta", "sso", "license", "login", "account"),
    "ticket": ("support", "incident", "request", "issue", "escalation"),
    "reimbursement": ("expense", "claim", "travel", "settlement"),
    "security": ("soc", "ciso", "breach", "ransomware", "phishing", "incident"),
}


class EmbeddingProvider:
    """Generates vector embeddings via OpenAI API with an offline deterministic fallback."""

    def __init__(self, settings: Settings) -> None:
        self._settings = settings
        self._client = OpenAI(api_key=settings.openai_api_key) if settings.openai_api_key else None

    @property
    def is_openai_enabled(self) -> bool:
        return self._client is not None

    @property
    def dimension(self) -> int:
        return self._settings.openai_embedding_dim if self._client else self._settings.local_embedding_dim

    def embed_texts(self, texts: list[str]) -> list[list[float]]:
        if not texts:
            return []
        if self._client is not None:
            resp = self._client.embeddings.create(
                model=self._settings.openai_embedding_model,
                input=texts,
            )
            return [item.embedding for item in resp.data]
        return [self._local_embed(text) for text in texts]

    def embed_query(self, query: str) -> list[float]:
        return self.embed_texts([query])[0]

    def _local_embed(self, text: str) -> list[float]:
        dim = self._settings.local_embedding_dim
        vec = np.zeros(dim, dtype=np.float32)
        tokens = _TOKEN_RE.findall(text.lower())

        for tok in tokens:
            self._add_feature(vec, f"w:{tok}", 1.0, dim)
            # Character 3-grams give resilience to plurals/stemming
            if len(tok) >= 4:
                for i in range(len(tok) - 2):
                    self._add_feature(vec, f"c:{tok[i:i+3]}", 0.35, dim)
            if tok in _SYNONYMS:
                for syn in _SYNONYMS[tok]:
                    self._add_feature(vec, f"w:{syn}", 0.45, dim)

        # Bigrams capture multi-word phrases like "casual leave" or "vpn failed"
        for i in range(len(tokens) - 1):
            self._add_feature(vec, f"b:{tokens[i]}_{tokens[i+1]}", 0.75, dim)

        norm = float(np.linalg.norm(vec))
        if norm > 0:
            vec /= norm
        return vec.tolist()

    @staticmethod
    def _add_feature(vec: np.ndarray, feature: str, weight: float, dim: int) -> None:
        digest = hashlib.blake2b(feature.encode("utf-8"), digest_size=8).digest()
        val = int.from_bytes(digest, "little")
        idx = val % dim
        sign = 1.0 if ((val >> 63) & 1) == 0 else -1.0
        vec[idx] += sign * weight
