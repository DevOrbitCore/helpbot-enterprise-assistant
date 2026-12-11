"""Lightweight built-in code parser fallback for standalone/remote MCP operation.

When the monorepo's shared `helpbot-service/backend/app/codebase_intelligence/code_parser.py`
is present, `workspace_tools.py` loads and reuses it. When running standalone (e.g., in a
remote container or isolated test environment), this module provides the same interface
with strict secret filtering and file exclusions.
"""

from __future__ import annotations

from dataclasses import dataclass
from pathlib import PurePosixPath
import re

SUPPORTED_EXTENSIONS: frozenset[str] = frozenset(
    {
        ".py",
        ".js",
        ".jsx",
        ".ts",
        ".tsx",
        ".mjs",
        ".cjs",
        ".html",
        ".htm",
        ".css",
        ".scss",
        ".less",
        ".json",
        ".yml",
        ".yaml",
        ".toml",
        ".ini",
        ".cfg",
        ".md",
        ".txt",
        ".sql",
        ".sh",
        ".bash",
        ".ps1",
        ".cs",
        ".java",
        ".kt",
        ".go",
        ".rs",
        ".rb",
        ".php",
        ".c",
        ".h",
        ".cpp",
        ".hpp",
        ".xml",
        ".vue",
        ".svelte",
        ".graphql",
        ".gql",
        ".dockerfile",
    }
)

EXCLUDED_PARTS: frozenset[str] = frozenset(
    {
        ".git",
        ".hg",
        ".svn",
        "node_modules",
        "__pycache__",
        ".venv",
        "venv",
        "env",
        "dist",
        "build",
        "out",
        "target",
        ".next",
        ".nuxt",
        "coverage",
        ".mypy_cache",
        ".ruff_cache",
        ".tox",
        ".eggs",
        "bin",
        "obj",
        "packages",
        "vendor",
    }
)

_EXCLUDED_EXACT_FILENAMES: frozenset[str] = frozenset(
    {
        ".env",
        "package-lock.json",
        "yarn.lock",
        "pnpm-lock.yaml",
        "poetry.lock",
        "pipfile.lock",
        "composer.lock",
        "cargo.lock",
        "id_rsa",
        "id_dsa",
        "id_ecdsa",
        "id_ed25519",
        "credentials.json",
        "secrets.json",
        "secrets.yaml",
        "secrets.yml",
        ".npmrc",
        ".pypirc",
        ".netrc",
    }
)

_EXCLUDED_SUFFIXES: tuple[str, ...] = (
    ".pem",
    ".key",
    ".p12",
    ".pfx",
    ".jks",
    ".crt",
    ".cer",
    ".der",
    ".sqlite",
    ".sqlite3",
    ".db",
    ".mdf",
    ".ldf",
    ".bak",
    ".log",
    ".min.js",
    ".min.css",
    ".map",
    ".pyc",
    ".pyo",
    ".so",
    ".dll",
    ".exe",
    ".bin",
    ".zip",
    ".tar",
    ".gz",
)

_STOP_WORDS: frozenset[str] = frozenset(
    {
        "the",
        "and",
        "for",
        "that",
        "this",
        "with",
        "from",
        "are",
        "was",
        "were",
        "have",
        "has",
        "had",
        "not",
        "but",
        "you",
        "your",
        "can",
        "all",
        "any",
        "its",
    }
)

_PLACEHOLDER_VALUES: frozenset[str] = frozenset(
    {
        "example",
        "placeholder",
        "changeme",
        "replace-me",
        "replace_me",
        "your-api-key",
        "your_api_key",
        "your-token-here",
        "your_token_here",
        "dummy",
        "sample",
        "none",
        "null",
        "true",
        "false",
    }
)

_PEM_BLOCK_RE = re.compile(
    r"-----BEGIN [A-Z0-9 ]*PRIVATE KEY-----.*?-----END [A-Z0-9 ]*PRIVATE KEY-----",
    re.DOTALL,
)

_KNOWN_SECRET_PATTERNS: tuple[re.Pattern[str], ...] = (
    re.compile(r"\bAKIA[0-9A-Z]{16}\b"),
    re.compile(r"\b(?:ghp|gho|ghu|ghs|ghr)_[A-Za-z0-9]{20,}\b"),
    re.compile(r"\bgithub_pat_[A-Za-z0-9_]{20,}\b"),
    re.compile(r"\bsk-(?:proj-|ant-)?[A-Za-z0-9_-]{16,}\b"),
    re.compile(r"\bAIza[0-9A-Za-z_-]{20,}\b"),
    re.compile(r"\beyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\b"),
    re.compile(r"(?i)\bBearer\s+[A-Za-z0-9._~+/=-]{16,}\b"),
    re.compile(r"(?i)(://[^/\s:@]+:)([^/\s@]{6,})(@)"),
)

_SECRET_ASSIGNMENT_RE = re.compile(
    r"""(?ix)
    (?P<prefix>
        ["']?
        [A-Za-z0-9_.-]*
        (?:api[_-]?key|secret|password|passwd|access[_-]?token|auth[_-]?token|private[_-]?key|client[_-]?secret|connection[_-]?string)
        [A-Za-z0-9_.-]*
        ["']?
        \s* (?:=|:) (?!\s*=) \s*
    )
    (?P<quote>["'])
    (?P<value>[^"'\r\n]{8,})
    (?P=quote)
    """
)

_DEF_OR_CLASS_RE = re.compile(
    r"^\s*(?:async\s+def|def|class|export\s+(?:default\s+)?(?:async\s+)?function|function)\s+([A-Za-z_][A-Za-z0-9_]*)"
)

MAX_CHUNK_LINES = 40


@dataclass(frozen=True)
class CodeChunk:
    start_line: int
    end_line: int
    text: str
    function_name: str | None = None
    class_name: str | None = None


def eligible_file(
    relative_path: str, size_bytes: int | None, max_bytes: int
) -> bool:
    """Return True if a workspace-relative path is safe and supported."""
    if size_bytes is not None and size_bytes > max_bytes:
        return False

    posix_path = PurePosixPath(relative_path.replace("\\", "/"))
    lower_parts = [part.lower() for part in posix_path.parts]
    if any(part in EXCLUDED_PARTS for part in lower_parts[:-1]):
        return False

    filename = posix_path.name.lower()
    if not filename:
        return False
    if filename in _EXCLUDED_EXACT_FILENAMES:
        return False
    if filename.startswith(".env.") or filename.endswith(".env"):
        return False
    if any(filename.endswith(suffix) for suffix in _EXCLUDED_SUFFIXES):
        return False
    if "secret" in filename and posix_path.suffix.lower() in {".json", ".yml", ".yaml", ".toml", ".ini", ".txt", ".cfg"}:
        return False

    if filename == "dockerfile":
        return True
    return posix_path.suffix.lower() in SUPPORTED_EXTENSIONS


def sanitize_source(text: str) -> str:
    """Redact credential-like patterns from source text."""
    if not text:
        return text

    redacted = _PEM_BLOCK_RE.sub("[REDACTED_PRIVATE_KEY]", text)

    for pattern in _KNOWN_SECRET_PATTERNS:
        if pattern.groups == 3:
            redacted = pattern.sub(r"\1[REDACTED]\3", redacted)
        else:
            redacted = pattern.sub("[REDACTED]", redacted)

    def _replace_assignment(match: re.Match[str]) -> str:
        val = match.group("value").strip()
        lowered = val.lower()
        if (
            lowered in _PLACEHOLDER_VALUES
            or lowered.startswith(("<", "${", "your-", "your_", "example"))
            or lowered.endswith(">")
        ):
            return match.group(0)
        return f"{match.group('prefix')}{match.group('quote')}[REDACTED]{match.group('quote')}"

    redacted = _SECRET_ASSIGNMENT_RE.sub(_replace_assignment, redacted)
    return redacted


def source_tokens(text: str) -> set[str]:
    """Extract normalized lowercase lexical search tokens."""
    tokens: set[str] = set()
    for raw in re.findall(r"[A-Za-z0-9_]+", text):
        lower = raw.lower()
        if len(lower) >= 2 and lower not in _STOP_WORDS:
            tokens.add(lower)
        # Split snake_case and camelCase sub-tokens for better code recall.
        for sub in re.split(r"_|(?<=[a-z0-9])(?=[A-Z])", raw):
            sub_lower = sub.lower()
            if len(sub_lower) >= 2 and sub_lower not in _STOP_WORDS:
                tokens.add(sub_lower)
    return tokens


def chunk_source(path: str, text: str) -> list[CodeChunk]:
    """Split a source file into bounded, line-numbered logical chunks."""
    del path  # Signature compatibility with monorepo code_parser.
    lines = text.splitlines()
    if not lines:
        return []

    chunks: list[CodeChunk] = []
    start_idx = 0
    current_func: str | None = None
    current_class: str | None = None

    def _flush(end_exclusive: int) -> None:
        if end_exclusive <= start_idx:
            return
        chunk_text = "\n".join(lines[start_idx:end_exclusive])
        if chunk_text.strip():
            chunks.append(
                CodeChunk(
                    start_line=start_idx + 1,
                    end_line=end_exclusive,
                    text=chunk_text,
                    function_name=current_func,
                    class_name=current_class,
                )
            )

    for idx, line in enumerate(lines):
        match = _DEF_OR_CLASS_RE.match(line)
        if match:
            if idx > start_idx:
                _flush(idx)
                start_idx = idx
            stripped = line.lstrip()
            symbol = match.group(1)
            if stripped.startswith("class "):
                current_class = symbol
                current_func = None
            else:
                current_func = symbol
        elif idx - start_idx >= MAX_CHUNK_LINES:
            _flush(idx)
            start_idx = idx

    _flush(len(lines))
    return chunks
