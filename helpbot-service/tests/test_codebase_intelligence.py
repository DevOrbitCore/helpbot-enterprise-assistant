"""Tests for local code indexing, incremental sync, retrieval, and webhooks."""

from __future__ import annotations

import hashlib
import hmac
import json
from email.message import Message
from pathlib import Path
from urllib.error import HTTPError, URLError

import pytest
from app.codebase_intelligence.code_indexer import CodebaseIndex
from app.codebase_intelligence.code_parser import (
    CodeChunk,
    chunk_source,
    eligible_file,
    sanitize_source,
)
from app.codebase_intelligence.github_connector import GitHubClient, GitHubError
from app.core.config import Settings
from app.main import create_app
from app.providers.mock_provider import MockAIProvider
from fastapi.testclient import TestClient


class FakeGitHub:
    commit = "commit-1"
    tree: list[dict[str, object]] = []
    contents: dict[str, str] = {}
    reads: list[str] = []

    def __init__(self, **_kwargs: object) -> None:
        pass

    def latest_commit(self) -> str:
        return self.commit

    def repository_tree(self, _commit: str) -> list[dict[str, object]]:
        return self.tree

    def read_file(self, path: str, _file_sha: str) -> str:
        self.reads.append(path)
        return self.contents[path]


def _blob(path: str, sha: str, content: str) -> dict[str, object]:
    return {
        "type": "blob",
        "path": path,
        "sha": sha,
        "size": len(content.encode()),
    }


def _settings(tmp_path: Path, **overrides: object) -> Settings:
    values: dict[str, object] = {
        "env": "test",
        "data_dir": tmp_path / "data",
        "database_url": f"sqlite:///{(tmp_path / 'helpbot.db').as_posix()}",
        "github_owner": "example",
        "github_repo": "project",
        "github_branch": "release-candidate",
        "codebase_sync_enabled": True,
        "codebase_index_path": tmp_path / "code-index",
        **overrides,
    }
    return Settings(**values)


def test_source_filtering_secret_redaction_and_python_chunks() -> None:
    assert not eligible_file(".env", 20)
    assert not eligible_file("src/node_modules/pkg/index.js", 20)
    assert eligible_file("src/auth.py", 20)

    cleaned = sanitize_source('api_key = "ghp_example-secret-value"\n')
    assert "example-secret-value" not in cleaned
    assert "[REDACTED]" in cleaned
    assert sanitize_source("-----BEGIN RSA PRIVATE KEY-----\nsecret\n") == ""
    assert not eligible_file("config/secrets.json", 20)
    assert sanitize_source("binary\x00content") == ""

    chunks = chunk_source(
        "auth.py",
        "import os\n\n\ndef authenticate_user(name):\n    return name\n",
    )
    function = next(chunk for chunk in chunks if chunk.function_name == "authenticate_user")
    assert isinstance(function, CodeChunk)
    assert function.start_line == 4
    assert function.end_line == 5

    methods = chunk_source(
        "models.py",
        "class Account:\n    def authenticate(self):\n        return True\n",
    )
    method = next(chunk for chunk in methods if chunk.function_name == "authenticate")
    assert method.class_name == "Account"


def test_github_authentication_failure_rate_limit_retry_and_network_error(monkeypatch) -> None:
    client = GitHubClient("owner", "repo", "release-candidate", token="private-token")

    def unauthorized(_request, **_kwargs):
        raise HTTPError("https://api.github.com", 401, "unauthorized", Message(), None)

    monkeypatch.setattr("app.codebase_intelligence.github_connector.urlopen", unauthorized)
    with pytest.raises(GitHubError, match="authentication"):
        client.latest_commit()

    captured = []

    def limited_then_ok(request, **_kwargs):
        captured.append(request)
        if len(captured) == 1:
            headers = Message()
            headers["Retry-After"] = "0"
            raise HTTPError("https://api.github.com", 429, "rate limited", headers, None)

        class Response:
            def __enter__(self):
                return self

            def __exit__(self, *_args):
                return None

            def read(self):
                return b'{"sha": "commit-sha"}'

        return Response()

    monkeypatch.setattr("app.codebase_intelligence.github_connector.urlopen", limited_then_ok)
    monkeypatch.setattr("app.codebase_intelligence.github_connector.time.sleep", lambda _s: None)
    assert client.latest_commit() == "commit-sha"
    assert captured[0].get_header("Authorization") == "Bearer private-token"

    def offline(_request, **_kwargs):
        raise URLError("offline")

    monkeypatch.setattr("app.codebase_intelligence.github_connector.urlopen", offline)
    with pytest.raises(GitHubError, match="network"):
        client.latest_commit()


def test_index_persists_searchable_chunks_and_removes_deleted_files(tmp_path: Path) -> None:
    database = tmp_path / "index" / "codebase.sqlite3"
    index = CodebaseIndex(database)
    chunk = CodeChunk("def login_user():\n    return True", "login_user", None, 1, 2)
    index.apply_sync(
        commit_sha="one",
        branch="main",
        repository="example/project",
        changed_files=[
            {
                "path": "auth.py",
                "file_sha": "sha-one",
                "language": "python",
                "size_bytes": 40,
                "content": chunk.text,
                "chunks": [chunk],
            }
        ],
        removed_paths=[],
        architecture="Project structure: auth.py",
        renamed_paths={},
    )

    restarted = CodebaseIndex(database)
    assert restarted.meta("last_indexed_commit") == "one"
    assert restarted.search("login_user")[0]["path"] == "auth.py"
    restarted.apply_sync(
        commit_sha="two",
        branch="main",
        repository="example/project",
        changed_files=[],
        removed_paths=["auth.py"],
        architecture="No files",
        renamed_paths={},
    )
    assert restarted.search("login_user") == []
    assert restarted.list_files() == []


def test_optional_semantic_search_backfills_and_persists_vectors(tmp_path: Path) -> None:
    from app.codebase_intelligence.incremental_sync import CodebaseService

    class FakeEmbedder:
        def embed_many(self, texts: list[str]) -> list[list[float]]:
            return [[1.0, 0.0] for _ in texts]

        def embed_query(self, _query: str) -> list[float]:
            return [0.9, 0.1]

    settings = _settings(tmp_path, codebase_embeddings_enabled=True)
    service = CodebaseService(settings)
    service._embedder = FakeEmbedder()
    service.index.apply_sync(
        commit_sha="one",
        branch="main",
        repository="example/project",
        changed_files=[
            {
                "path": "auth.py",
                "file_sha": "sha-one",
                "language": "python",
                "size_bytes": 40,
                "content": "def login_user(): return True",
                "chunks": [CodeChunk("def login_user(): return True", "login_user", None, 1, 1)],
            }
        ],
        removed_paths=[],
        architecture="Project structure: auth.py",
        renamed_paths={},
    )
    results = service.search("which function authenticates a user?")
    assert results[0]["path"] == "auth.py"
    assert service.index.chunks_without_embeddings() == []
    service.close()


def test_incremental_sync_fetches_only_changes_and_handles_delete_and_rename(
    tmp_path: Path, monkeypatch
) -> None:
    FakeGitHub.commit = "commit-1"
    FakeGitHub.reads = []
    FakeGitHub.contents = {
        "src/auth.py": "def login_user():\n    return True\n",
        "docs.md": "# Docs\n",
        "src/new.py": "def new_feature():\n    return 1\n",
        "src/renamed.py": "def login_user():\n    return True\n",
    }
    FakeGitHub.tree = [
        _blob("src/auth.py", "sha-auth", FakeGitHub.contents["src/auth.py"]),
        _blob("docs.md", "sha-doc", FakeGitHub.contents["docs.md"]),
    ]
    monkeypatch.setattr("app.codebase_intelligence.incremental_sync.GitHubClient", FakeGitHub)
    from app.codebase_intelligence.incremental_sync import CodebaseService

    service = CodebaseService(_settings(tmp_path))
    first = service.sync_once()
    assert first["changed"] == 2
    assert len(FakeGitHub.reads) == 2

    FakeGitHub.commit = "commit-2"
    FakeGitHub.tree = [
        _blob("src/renamed.py", "sha-auth", FakeGitHub.contents["src/auth.py"]),
        _blob("src/new.py", "sha-new", FakeGitHub.contents["src/new.py"]),
    ]
    second = service.sync_once()
    assert second["deleted"] == 1
    assert second["renamed"] == {"src/auth.py": "src/renamed.py"}
    assert FakeGitHub.reads[-1] == "src/new.py"
    assert service.index.meta("last_indexed_commit") == "commit-2"
    assert {file["path"] for file in service.index.list_files()} == {
        "src/renamed.py",
        "src/new.py",
    }
    assert all(result["path"] != "docs.md" for result in service.index.search("Docs"))
    service.close()


def test_chat_uses_indexed_code_and_includes_source_lines(tmp_path: Path, monkeypatch) -> None:
    FakeGitHub.commit = "commit-chat"
    FakeGitHub.reads = []
    content = "def login_user(username):\n    return username\n"
    FakeGitHub.contents = {"backend/auth.py": content}
    FakeGitHub.tree = [_blob("backend/auth.py", "sha-chat", content)]
    monkeypatch.setattr("app.codebase_intelligence.incremental_sync.GitHubClient", FakeGitHub)
    settings = _settings(tmp_path)
    settings.codebase_sync_enabled = False
    app = create_app(settings=settings, ai_provider=MockAIProvider())
    app.state.codebase_service._settings.codebase_sync_enabled = True
    app.state.codebase_service.sync_once()
    headers = {
        "X-HelpBot-Tenant-Id": "campusdesk-dev",
        "X-HelpBot-User-Id": "student-1",
        "X-HelpBot-User-Role": "student",
    }
    with TestClient(app) as client:
        response = client.post(
            "/api/chat",
            headers=headers,
            json={"message": "Which file contains the login function?"},
        )
    assert response.status_code == 200
    payload = response.json()
    code_source = next(source for source in payload["sources"] if source["source_type"] == "code")
    assert code_source["file_path"] == "backend/auth.py"
    assert code_source["function_name"] == "login_user"
    assert code_source["start_line"] == 1
    assert "backend/auth.py:1-2" in payload["assistant_message"]["content"]


def test_webhook_signature_is_verified_and_invalid_signature_rejected(tmp_path: Path) -> None:
    settings = _settings(tmp_path, codebase_webhook_secret="webhook-secret")
    settings.codebase_sync_enabled = False
    app = create_app(settings=settings, ai_provider=MockAIProvider())
    app.state.codebase_service.submit_sync = lambda: "started"
    payload = json.dumps(
        {
            "ref": "refs/heads/release-candidate",
            "repository": {"full_name": "example/project"},
        }
    ).encode()
    signature = "sha256=" + hmac.new(b"webhook-secret", payload, hashlib.sha256).hexdigest()
    with TestClient(app) as client:
        invalid = client.post(
            "/api/codebase/webhook",
            content=payload,
            headers={"X-GitHub-Event": "push", "X-Hub-Signature-256": "sha256=invalid"},
        )
        valid = client.post(
            "/api/codebase/webhook",
            content=payload,
            headers={"X-GitHub-Event": "push", "X-Hub-Signature-256": signature},
        )
    assert invalid.status_code == 401
    assert valid.status_code == 202
    assert valid.json() == {"accepted": True, "status": "started"}
