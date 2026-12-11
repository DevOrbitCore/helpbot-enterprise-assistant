"""Optional Gemini vector embeddings for code, enabled only by explicit configuration."""

from __future__ import annotations

from app.core.config import Settings
from app.core.exceptions import ProviderUnavailableError


class GeminiCodeEmbedder:
    def __init__(self, settings: Settings) -> None:
        if not settings.has_valid_gemini_key_format:
            raise ProviderUnavailableError(
                "Set HELPBOT_GEMINI_API_KEY before enabling CODEBASE_EMBEDDINGS_ENABLED."
            )
        try:
            from google import genai

            self._client = genai.Client(api_key=settings.gemini_api_key)
        except ImportError as exc:
            raise ProviderUnavailableError(
                "The google-genai package is required for codebase embeddings."
            ) from exc
        self._model = settings.codebase_embedding_model

    def embed_many(self, texts: list[str]) -> list[list[float]]:
        if not texts:
            return []
        from google.genai import types

        vectors: list[list[float]] = []
        for offset in range(0, len(texts), 64):
            try:
                response = self._client.models.embed_content(
                    model=self._model,
                    contents=[text[:8000] for text in texts[offset : offset + 64]],
                    config=types.EmbedContentConfig(task_type="RETRIEVAL_DOCUMENT"),
                )
            except Exception as exc:
                raise ProviderUnavailableError(
                    "Gemini could not generate codebase embeddings. "
                    "Check model, key, and connectivity."
                ) from exc
            embeddings = getattr(response, "embeddings", None) or []
            vectors.extend(list(map(float, item.values)) for item in embeddings)
        if len(vectors) != len(texts):
            raise ProviderUnavailableError(
                "The configured embedding provider returned an incomplete vector response."
            )
        return vectors

    def embed_query(self, query: str) -> list[float]:
        from google.genai import types

        try:
            response = self._client.models.embed_content(
                model=self._model,
                contents=query[:8000],
                config=types.EmbedContentConfig(task_type="RETRIEVAL_QUERY"),
            )
        except Exception as exc:
            raise ProviderUnavailableError(
                "Gemini could not embed the code search query. Check model, key, and connectivity."
            ) from exc
        embeddings = getattr(response, "embeddings", None) or []
        if not embeddings:
            raise ProviderUnavailableError(
                "The configured embedding provider returned no query vector."
            )
        return list(map(float, embeddings[0].values))
