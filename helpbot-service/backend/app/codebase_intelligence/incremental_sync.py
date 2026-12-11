"""Incremental GitHub synchronization and background job coordination."""

from __future__ import annotations

import json
import logging
import threading
from concurrent.futures import ThreadPoolExecutor
from pathlib import PurePosixPath
from typing import Any

from app.codebase_intelligence.code_embeddings import GeminiCodeEmbedder
from app.codebase_intelligence.code_indexer import CodebaseIndex
from app.codebase_intelligence.code_parser import (
    SUPPORTED_EXTENSIONS,
    CodeChunk,
    chunk_source,
    eligible_file,
    sanitize_source,
)
from app.codebase_intelligence.github_connector import GitHubClient, GitHubError
from app.codebase_intelligence.project_memory import build_project_memory
from app.core.config import Settings

logger = logging.getLogger("helpbot.codebase.sync")


class CodebaseService:
    def __init__(self, settings: Settings) -> None:
        self._settings = settings
        self._index = CodebaseIndex(settings.codebase_index_path / "codebase.sqlite3")
        self._lock = threading.Lock()
        self._job_active = False
        self._sync_requested = False
        self._executor = ThreadPoolExecutor(max_workers=1, thread_name_prefix="codebase-sync")
        self._last_result: dict[str, Any] | None = None
        self._embedder: GeminiCodeEmbedder | None = None

    @property
    def configured(self) -> bool:
        return bool(self._settings.github_owner and self._settings.github_repo)

    @property
    def enabled(self) -> bool:
        return self._settings.codebase_sync_enabled

    @property
    def index(self) -> CodebaseIndex:
        return self._index

    def start_if_enabled(self) -> None:
        if self.enabled and self.configured:
            self.submit_sync()

    def submit_sync(self) -> str:
        if not self.enabled:
            raise GitHubError("Codebase synchronization is disabled.")
        if not self.configured:
            raise GitHubError("Set GITHUB_OWNER and GITHUB_REPO before synchronizing.")
        with self._lock:
            if self._job_active:
                self._sync_requested = True
                return "queued"
            self._job_active = True
            self._executor.submit(self._sync_loop)
            return "started"

    def _sync_loop(self) -> None:
        while True:
            try:
                self._last_result = self.sync_once()
            except Exception as exc:
                message = (
                    str(exc)
                    if isinstance(exc, GitHubError)
                    else (f"Synchronization failed ({type(exc).__name__}).")
                )
                self._index.record_sync_error(message)
                logger.exception("Codebase synchronization failed.")
                self._last_result = {"status": "failed", "error": message}
            with self._lock:
                if self._sync_requested:
                    self._sync_requested = False
                    continue
                self._job_active = False
                return

    def sync_once(self) -> dict[str, Any]:
        if not self.enabled or not self.configured:
            raise GitHubError("Codebase synchronization is disabled or not configured.")
        client = GitHubClient(
            owner=self._settings.github_owner,
            repo=self._settings.github_repo,
            branch=self._settings.github_branch,
            token=self._settings.github_token,
        )
        commit_sha = client.latest_commit()
        previous_commit = self._index.meta("last_indexed_commit")
        if commit_sha == previous_commit:
            self._index.record_sync_success()
            return {"status": "unchanged", "commit_sha": commit_sha, "changed": 0, "deleted": 0}

        tree = client.repository_tree(commit_sha)
        current: dict[str, dict[str, Any]] = {}
        for item in tree:
            if item.get("type") != "blob":
                continue
            path = item.get("path")
            sha = item.get("sha")
            size = item.get("size")
            if not isinstance(path, str) or not isinstance(sha, str):
                continue
            if not eligible_file(path, size if isinstance(size, int) else None):
                continue
            current[path] = {
                "path": path,
                "file_sha": sha,
                "size_bytes": size if isinstance(size, int) else 0,
                "language": SUPPORTED_EXTENSIONS[PurePosixPath(path).suffix.lower()],
            }

        indexed = self._index.indexed_files()
        removed = sorted(set(indexed) - set(current))
        changed = [
            item
            for path, item in current.items()
            if path not in indexed or indexed[path]["file_sha"] != item["file_sha"]
        ]
        if len(current) > 20000:
            raise GitHubError(
                "Repository contains more than 20,000 eligible files; indexing was stopped."
            )

        removed_by_sha = {indexed[path]["file_sha"]: path for path in removed}
        renamed: dict[str, str] = {}
        prepared: list[dict[str, Any]] = []
        for item in changed:
            old_path = removed_by_sha.pop(item["file_sha"], None)
            if old_path:
                renamed[old_path] = item["path"]
                raw = str(indexed[old_path]["content"])
                chunks = self._index.file_chunks(old_path)
                item["chunks"] = [
                    CodeChunk(
                        text=chunk["text"],
                        function_name=chunk["function_name"],
                        class_name=chunk["class_name"],
                        start_line=chunk["start_line"],
                        end_line=chunk["end_line"],
                    )
                    for chunk in chunks
                ]
                item["embeddings"] = [
                    json.loads(chunk["embedding_json"]) if chunk["embedding_json"] else None
                    for chunk in chunks
                ]
            else:
                raw = client.read_file(item["path"], item["file_sha"])
                sanitized = sanitize_source(raw)
                item["chunks"] = chunk_source(item["path"], sanitized)
                if self._settings.codebase_embeddings_enabled:
                    if self._embedder is None:
                        self._embedder = GeminiCodeEmbedder(self._settings)
                    item["embeddings"] = self._embedder.embed_many(
                        [sanitize_source(chunk.text) for chunk in item["chunks"]]
                    )
            item["content"] = sanitize_source(raw)
            prepared.append(item)

        file_content = {
            path: {
                "path": path,
                "content": str(item["content"]),
            }
            for path, item in indexed.items()
            if path in current
            and path not in {changed_item["path"] for changed_item in prepared}
            and item["content"]
        }
        for item in prepared:
            if item["content"]:
                file_content[item["path"]] = {"path": item["path"], "content": item["content"]}

        repository = f"{self._settings.github_owner}/{self._settings.github_repo}"
        architecture = build_project_memory(
            repository,
            self._settings.github_branch,
            list(file_content.values()),
        )
        self._index.apply_sync(
            commit_sha=commit_sha,
            branch=self._settings.github_branch,
            repository=repository,
            changed_files=prepared,
            removed_paths=removed,
            architecture=architecture,
            renamed_paths=renamed,
        )
        return {
            "status": "indexed",
            "commit_sha": commit_sha,
            "changed": len(prepared),
            "deleted": len(removed) - len(renamed),
            "renamed": renamed,
        }

    def status(self) -> dict[str, Any]:
        result = self._index.status(
            enabled=self.enabled,
            configured=self.configured,
            owner=self._settings.github_owner,
            repo=self._settings.github_repo,
            branch=self._settings.github_branch,
        )
        with self._lock:
            result["syncing"] = self._job_active
        return result

    def search(self, query: str, *, limit: int = 8) -> list[dict[str, Any]]:
        if self._settings.codebase_embeddings_enabled:
            if self._embedder is None:
                self._embedder = GeminiCodeEmbedder(self._settings)
            from app.codebase_intelligence.code_parser import sanitize_source

            missing = self._index.chunks_without_embeddings()
            if missing:
                vectors = self._embedder.embed_many(
                    [sanitize_source(chunk["text"]) for chunk in missing]
                )
                self._index.update_embeddings(
                    [
                        (int(chunk["id"]), vector)
                        for chunk, vector in zip(missing, vectors, strict=True)
                    ]
                )
            results = self._index.semantic_search(
                self._embedder.embed_query(sanitize_source(query)),
                limit=limit,
            )
        else:
            results = self._index.search(query, limit=limit)
        architecture_query = any(
            term in query.lower()
            for term in ("architecture", "project structure", "codebase", "modules")
        )
        architecture = self._index.architecture()
        if architecture_query and architecture:
            results.insert(
                0,
                {
                    "path": "[project architecture]",
                    "file_sha": None,
                    "function_name": None,
                    "class_name": None,
                    "start_line": None,
                    "end_line": None,
                    "text": architecture,
                    "relevance_score": 1.0,
                    "commit_sha": self._index.meta("last_indexed_commit") or None,
                },
            )
        for result in results:
            result.setdefault("commit_sha", self._index.meta("last_indexed_commit") or None)
        return results[:limit]

    def close(self) -> None:
        self._executor.shutdown(wait=False, cancel_futures=True)
