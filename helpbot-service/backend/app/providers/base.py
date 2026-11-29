"""Abstract AIProvider interface for grounded, page-aware HelpBot answers."""

from __future__ import annotations

from abc import ABC, abstractmethod
from dataclasses import dataclass

from app.schemas.contracts import HostContext, RetrievedEvidence


@dataclass(frozen=True)
class ProviderStatus:
    provider: str
    model: str
    configured: bool
    ready: bool
    detail: str


class AIProvider(ABC):
    """Contract implemented by GeminiAIProvider and MockAIProvider."""

    @abstractmethod
    def get_status(self) -> ProviderStatus:
        """Return safe configuration/readiness metadata (never secret keys)."""

    @abstractmethod
    def generate_grounded_answer(
        self,
        question: str,
        evidence: list[RetrievedEvidence],
        context: HostContext,
        history: list[dict[str, str]] | None = None,
    ) -> str:
        """Generate a role-aware answer grounded in retrieved docs and live page snapshot."""
