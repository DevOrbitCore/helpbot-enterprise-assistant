"""Adapt persistent code search results to HelpBot's stable evidence contract."""

from __future__ import annotations

from urllib.parse import quote

from app.codebase_intelligence.incremental_sync import CodebaseService
from app.schemas.contracts import RetrievedEvidence


class CodebaseRetriever:
    def __init__(self, service: CodebaseService) -> None:
        self._service = service

    @staticmethod
    def is_code_question(query: str) -> bool:
        return any(
            word in query.lower()
            for word in (
                "architecture",
                "project",
                "codebase",
                "code",
                "file",
                "function",
                "class",
                "module",
                "import",
                "dependency",
                "endpoint",
                "api",
                "route",
                "backend",
                "frontend",
                "database",
                "config",
                "configuration",
                "authentication",
                "auth",
                "security",
                "error",
                "exception",
                "debug",
                "bug",
                "pdf upload",
                "related",
                "modify",
                "change",
            )
        )

    def retrieve(self, query: str, *, top_k: int = 4) -> list[RetrievedEvidence]:
        if not self._service.enabled or not self._service.configured:
            return []
        repository = self._service.index.meta("repository")
        branch = self._service.index.meta("branch")
        evidence = []
        for result in self._service.search(query, limit=top_k):
            path = str(result["path"])
            start = result.get("start_line")
            end = result.get("end_line")
            function_name = result.get("function_name")
            class_name = result.get("class_name")
            title = (
                f"{class_name}.{function_name}"
                if class_name and function_name
                else str(function_name or class_name or path)
            )
            path_url = quote(path, safe="/")
            line_fragment = f"#L{start}" if start else ""
            evidence.append(
                RetrievedEvidence(
                    document_id=f"code:{path}:{start or 0}",
                    file_name=path,
                    title=title,
                    excerpt=str(result["text"]),
                    relevance_score=float(result["relevance_score"]),
                    application_id="codebase",
                    module_id=path.split("/", 1)[0] if "/" in path else "root",
                    screen_id="source-code",
                    source_uri=(
                        f"https://github.com/{repository}/blob/{quote(branch, safe='')}/"
                        f"{path_url}{line_fragment}"
                        if repository and branch and path != "[project architecture]"
                        else ""
                    ),
                    source_type="code",
                    file_path=path if path != "[project architecture]" else None,
                    function_name=function_name,
                    class_name=class_name,
                    start_line=start,
                    end_line=end,
                    commit_sha=self._service.index.meta("last_indexed_commit") or None,
                    file_sha=result.get("file_sha"),
                )
            )
        return evidence
