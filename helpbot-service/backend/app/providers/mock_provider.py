"""Deterministic offline AIProvider with dynamic page-snapshot and role awareness."""

from __future__ import annotations

from app.providers.base import AIProvider, ProviderStatus
from app.schemas.contracts import HostContext, RetrievedEvidence

_ROLE_RESTRICTED_KEYWORDS: dict[str, set[str]] = {
    "student": {
        "delete user",
        "create user",
        "approve profile",
        "reject profile",
        "assign fee",
        "create exam",
        "upload pdf",
        "upload book",
        "create course",
    },
    "professor": {
        "delete user",
        "create user",
        "approve profile",
        "reject profile",
        "reopen profile",
    },
}


class MockAIProvider(AIProvider):
    """Produces deterministic role-aware answers grounded in retrieved docs and live page snapshots."""

    def __init__(self, model: str = "mock-deterministic-v1") -> None:
        self._model = model

    def get_status(self) -> ProviderStatus:
        return ProviderStatus(
            provider="mock",
            model=self._model,
            configured=True,
            ready=True,
            detail="Deterministic mock AI provider active (offline mode).",
        )

    def generate_grounded_answer(
        self,
        question: str,
        evidence: list[RetrievedEvidence],
        context: HostContext,
        history: list[dict[str, str]] | None = None,
    ) -> str:
        q_lower = question.lower()
        role = (context.role or "student").lower()

        # Role permission guardrail check
        for restricted in _ROLE_RESTRICTED_KEYWORDS.get(role, set()):
            if restricted in q_lower:
                return (
                    f"Your current role ({role.upper()}) does not have permission to perform '{restricted}'. "
                    "Only authorized roles can execute that operation in CampusDesk."
                )

        parts: list[str] = []
        if evidence:
            top = evidence[0]
            if top.source_type == "code":
                location = f"{top.file_path or top.file_name}:{top.start_line or '?'}"
                if top.end_line and top.end_line != top.start_line:
                    location += f"-{top.end_line}"
                symbol = top.function_name or top.class_name
                label = f" ({symbol})" if symbol else ""
                parts.append(f"Based on source `{location}`{label}:\n{top.excerpt}")
            else:
                location = top.page_or_section or top.timestamp_range or "document"
                parts.append(f"Based on '{top.title}' ({top.file_name}, {location}): {top.excerpt}")

        snap = context.page_snapshot
        if snap is not None:
            page_name = context.page_title or context.screen_id or "current page"
            summary_bits = [f"You are on '{page_name}' (route: {context.route}) as role '{role}'."]
            if snap.workflow_state:
                summary_bits.append(f"Current status: {snap.workflow_state}.")
            if snap.fields:
                labels = ", ".join(f"{f.label}{'*' if f.required else ''}" for f in snap.fields[:8])
                summary_bits.append(f"Visible form fields: {labels}.")
            if snap.actions:
                summary_bits.append("Available actions here: " + ", ".join(snap.actions[:8]) + ".")
            if snap.tables:
                summary_bits.append("Table columns shown: " + ", ".join(snap.tables[0][:8]) + ".")
            parts.append(" ".join(summary_bits))

        if not parts:
            return "I could not find this in the available HelpBot documents."
        return "\n\n".join(parts)
