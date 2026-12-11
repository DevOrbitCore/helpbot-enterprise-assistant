"""SQLite-backed, durable code chunks and FTS index isolated from document RAG."""

from __future__ import annotations

import json
import sqlite3
from datetime import UTC
from pathlib import Path
from typing import Any


class CodebaseIndex:
    def __init__(self, database_path: Path) -> None:
        database_path.parent.mkdir(parents=True, exist_ok=True)
        self._database_path = database_path
        with self._connect() as connection:
            connection.executescript(
                """
                CREATE TABLE IF NOT EXISTS code_files (
                    path TEXT PRIMARY KEY,
                    file_sha TEXT NOT NULL,
                    language TEXT NOT NULL,
                    size_bytes INTEGER NOT NULL,
                    content TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS code_chunks (
                    id INTEGER PRIMARY KEY,
                    path TEXT NOT NULL REFERENCES code_files(path) ON DELETE CASCADE,
                    chunk_index INTEGER NOT NULL,
                    function_name TEXT,
                    class_name TEXT,
                    start_line INTEGER NOT NULL,
                    end_line INTEGER NOT NULL,
                    text TEXT NOT NULL,
                    embedding_json TEXT NOT NULL DEFAULT '',
                    UNIQUE(path, chunk_index)
                );
                CREATE VIRTUAL TABLE IF NOT EXISTS code_chunks_fts USING fts5(
                    text, path, function_name, class_name, tokenize='unicode61'
                );
                CREATE TABLE IF NOT EXISTS codebase_meta (
                    key TEXT PRIMARY KEY,
                    value TEXT NOT NULL
                );
                """
            )
            columns = {
                row["name"]
                for row in connection.execute("PRAGMA table_info(code_chunks)").fetchall()
            }
            if "embedding_json" not in columns:
                connection.execute(
                    "ALTER TABLE code_chunks ADD COLUMN embedding_json TEXT NOT NULL DEFAULT ''"
                )

    def _connect(self) -> sqlite3.Connection:
        connection = sqlite3.connect(self._database_path, timeout=30)
        connection.row_factory = sqlite3.Row
        connection.execute("PRAGMA foreign_keys = ON")
        connection.execute("PRAGMA journal_mode = WAL")
        return connection

    def indexed_files(self) -> dict[str, dict[str, Any]]:
        with self._connect() as connection:
            rows = connection.execute(
                "SELECT path, file_sha, language, size_bytes, content FROM code_files"
            ).fetchall()
        return {row["path"]: dict(row) for row in rows}

    def file_chunks(self, path: str) -> list[dict[str, Any]]:
        with self._connect() as connection:
            rows = connection.execute(
                "SELECT function_name, class_name, start_line, end_line, text, embedding_json "
                "FROM code_chunks WHERE path = ? ORDER BY chunk_index",
                (path,),
            ).fetchall()
        return [dict(row) for row in rows]

    def update_embeddings(self, embeddings: list[tuple[int, list[float]]]) -> None:
        with self._connect() as connection:
            connection.executemany(
                "UPDATE code_chunks SET embedding_json = ? WHERE id = ?",
                [(json.dumps(vector), row_id) for row_id, vector in embeddings],
            )

    def chunks_without_embeddings(self) -> list[dict[str, Any]]:
        with self._connect() as connection:
            rows = connection.execute(
                "SELECT id, text FROM code_chunks WHERE embedding_json = '' ORDER BY id"
            ).fetchall()
        return [dict(row) for row in rows]

    def apply_sync(
        self,
        *,
        commit_sha: str,
        branch: str,
        repository: str,
        changed_files: list[dict[str, Any]],
        removed_paths: list[str],
        architecture: str,
        renamed_paths: dict[str, str],
    ) -> None:
        with self._connect() as connection:
            connection.execute("BEGIN IMMEDIATE")
            for path in removed_paths:
                connection.execute("DELETE FROM code_chunks_fts WHERE path = ?", (path,))
                connection.execute("DELETE FROM code_files WHERE path = ?", (path,))
            for item in changed_files:
                path = item["path"]
                connection.execute("DELETE FROM code_chunks_fts WHERE path = ?", (path,))
                connection.execute("DELETE FROM code_files WHERE path = ?", (path,))
                connection.execute(
                    "INSERT INTO code_files(path, file_sha, language, size_bytes, content) "
                    "VALUES (?, ?, ?, ?, ?)",
                    (
                        path,
                        item["file_sha"],
                        item["language"],
                        item["size_bytes"],
                        item["content"],
                    ),
                )
                for position, chunk in enumerate(item["chunks"]):
                    cursor = connection.execute(
                        "INSERT INTO code_chunks(path, chunk_index, function_name, class_name, "
                        "start_line, end_line, text, embedding_json) "
                        "VALUES (?, ?, ?, ?, ?, ?, ?, ?)",
                        (
                            path,
                            position,
                            chunk.function_name,
                            chunk.class_name,
                            chunk.start_line,
                            chunk.end_line,
                            chunk.text,
                            json.dumps(item["embeddings"][position])
                            if position < len(item.get("embeddings", []))
                            and item["embeddings"][position] is not None
                            else "",
                        ),
                    )
                    connection.execute(
                        "INSERT INTO code_chunks_fts(rowid, text, path, function_name, class_name) "
                        "VALUES (?, ?, ?, ?, ?)",
                        (
                            cursor.lastrowid,
                            chunk.text,
                            path,
                            chunk.function_name or "",
                            chunk.class_name or "",
                        ),
                    )
            for key, value in {
                "last_indexed_commit": commit_sha,
                "branch": branch,
                "repository": repository,
                "last_sync_at": _utc_timestamp(),
                "last_error": "",
                "architecture": architecture,
                "renamed_paths": json.dumps(renamed_paths),
            }.items():
                connection.execute(
                    "INSERT INTO codebase_meta(key, value) VALUES (?, ?) "
                    "ON CONFLICT(key) DO UPDATE SET value = excluded.value",
                    (key, value),
                )

    def record_sync_error(self, message: str) -> None:
        with self._connect() as connection:
            connection.execute(
                "INSERT INTO codebase_meta(key, value) VALUES ('last_error', ?) "
                "ON CONFLICT(key) DO UPDATE SET value = excluded.value",
                (message[:500],),
            )

    def record_sync_success(self) -> None:
        with self._connect() as connection:
            connection.executemany(
                "INSERT INTO codebase_meta(key, value) VALUES (?, ?) "
                "ON CONFLICT(key) DO UPDATE SET value = excluded.value",
                [("last_error", ""), ("last_sync_at", _utc_timestamp())],
            )

    def meta(self, key: str, default: str = "") -> str:
        with self._connect() as connection:
            row = connection.execute(
                "SELECT value FROM codebase_meta WHERE key = ?", (key,)
            ).fetchone()
        return str(row["value"]) if row else default

    def status(
        self, *, enabled: bool, configured: bool, owner: str, repo: str, branch: str
    ) -> dict[str, Any]:
        with self._connect() as connection:
            file_count = connection.execute(
                "SELECT COUNT(*) FROM code_files WHERE content != ''"
            ).fetchone()[0]
            chunk_count = connection.execute("SELECT COUNT(*) FROM code_chunks").fetchone()[0]
        return {
            "enabled": enabled,
            "configured": configured,
            "repository": f"{owner}/{repo}" if owner and repo else "",
            "branch": branch,
            "last_indexed_commit": self.meta("last_indexed_commit") or None,
            "last_sync_at": self.meta("last_sync_at") or None,
            "indexed_files": file_count,
            "indexed_chunks": chunk_count,
            "syncing": False,
            "last_error": self.meta("last_error") or None,
        }

    def list_files(self, *, limit: int = 200, offset: int = 0) -> list[dict[str, Any]]:
        with self._connect() as connection:
            rows = connection.execute(
                "SELECT f.path, f.file_sha, f.language, f.size_bytes, COUNT(c.id) AS chunks "
                "FROM code_files f LEFT JOIN code_chunks c ON c.path = f.path "
                "WHERE f.content != '' GROUP BY f.path ORDER BY f.path LIMIT ? OFFSET ?",
                (limit, offset),
            ).fetchall()
        return [dict(row) for row in rows]

    def structure(self) -> dict[str, Any]:
        files = self.list_files(limit=20000)
        directories: dict[str, list[str]] = {}
        for item in files:
            path = str(item["path"])
            directory = path.rpartition("/")[0] or "."
            directories.setdefault(directory, []).append(path.rpartition("/")[2])
        return {
            "repository": self.meta("repository"),
            "branch": self.meta("branch"),
            "last_indexed_commit": self.meta("last_indexed_commit") or None,
            "directories": [
                {"path": path, "files": sorted(names)}
                for path, names in sorted(directories.items())
            ],
        }

    def search(self, query: str, *, limit: int = 8) -> list[dict[str, Any]]:
        import re

        terms = list(dict.fromkeys(re.findall(r"[A-Za-z0-9_]{2,}", query.lower())))[:24]
        if not terms:
            return []
        match_query = " OR ".join(f'"{term.replace(chr(34), "")}"' for term in terms)
        with self._connect() as connection:
            rows = connection.execute(
                "SELECT c.path, f.file_sha, c.function_name, c.class_name, c.start_line, "
                "c.end_line, c.text, bm25(code_chunks_fts) AS rank "
                "FROM code_chunks_fts JOIN code_chunks c ON c.id = code_chunks_fts.rowid "
                "JOIN code_files f ON f.path = c.path "
                "WHERE code_chunks_fts MATCH ? ORDER BY rank LIMIT ?",
                (match_query, limit),
            ).fetchall()
        return [
            {
                "path": row["path"],
                "file_sha": row["file_sha"],
                "function_name": row["function_name"],
                "class_name": row["class_name"],
                "start_line": row["start_line"],
                "end_line": row["end_line"],
                "text": row["text"],
                "relevance_score": round(
                    max(0.0, -float(row["rank"])) / (1 + max(0.0, -float(row["rank"]))),
                    4,
                ),
            }
            for row in rows
        ]

    def semantic_search(self, vector: list[float], *, limit: int = 8) -> list[dict[str, Any]]:
        with self._connect() as connection:
            rows = connection.execute(
                "SELECT c.path, f.file_sha, c.function_name, c.class_name, c.start_line, "
                "c.end_line, c.text, c.embedding_json FROM code_chunks c "
                "JOIN code_files f ON f.path = c.path WHERE c.embedding_json != ''"
            ).fetchall()
        scored: list[dict[str, Any]] = []
        query_norm = sum(value * value for value in vector) ** 0.5
        if not query_norm:
            return []
        for row in rows:
            try:
                candidate = json.loads(row["embedding_json"])
            except json.JSONDecodeError:
                continue
            if len(candidate) != len(vector):
                continue
            candidate_norm = sum(float(value) ** 2 for value in candidate) ** 0.5
            if not candidate_norm:
                continue
            score = sum(float(a) * float(b) for a, b in zip(vector, candidate, strict=True)) / (
                query_norm * candidate_norm
            )
            if score <= 0:
                continue
            scored.append(
                {
                    "path": row["path"],
                    "file_sha": row["file_sha"],
                    "function_name": row["function_name"],
                    "class_name": row["class_name"],
                    "start_line": row["start_line"],
                    "end_line": row["end_line"],
                    "text": row["text"],
                    "relevance_score": round(max(0.0, score), 4),
                }
            )
        scored.sort(key=lambda result: result["relevance_score"], reverse=True)
        return scored[:limit]

    def architecture(self) -> str:
        return self.meta("architecture")


def _utc_timestamp() -> str:
    from datetime import datetime

    return datetime.now(UTC).isoformat()
