"""Safe source filtering and line-aware code chunking."""

from __future__ import annotations

import ast
import re
from dataclasses import dataclass
from pathlib import PurePosixPath

SUPPORTED_EXTENSIONS = {
    ".py": "python",
    ".js": "javascript",
    ".jsx": "javascript",
    ".ts": "typescript",
    ".tsx": "typescript",
    ".html": "html",
    ".htm": "html",
    ".css": "css",
    ".json": "json",
    ".yml": "yaml",
    ".yaml": "yaml",
    ".toml": "toml",
    ".sql": "sql",
    ".md": "markdown",
    ".txt": "text",
}
EXCLUDED_PARTS = {
    ".git",
    ".venv",
    "venv",
    "logs",
    "tmp",
    "temp",
    ".cache",
    "node_modules",
    "__pycache__",
    "dist",
    "build",
    "coverage",
    ".next",
    ".nuxt",
    "vendor",
}
SECRET_PATTERNS = (
    re.compile(r"-----BEGIN [A-Z ]*PRIVATE KEY-----"),
    re.compile(r"\bgh[pousr]_[A-Za-z0-9_]{20,}\b", re.IGNORECASE),
    re.compile(r"\bgithub_pat_[A-Za-z0-9_]{20,}\b", re.IGNORECASE),
    re.compile(r"\bAKIA[0-9A-Z]{16}\b"),
    re.compile(r"\bAIza[0-9A-Za-z_-]{30,}\b"),
    re.compile(r"\beyJ[A-Za-z0-9_-]{20,}\.[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\b"),
    re.compile(r"(?i)\bBearer\s+[A-Za-z0-9._~+/-]{12,}"),
    re.compile(r"\bsk-[A-Za-z0-9_-]{20,}\b"),
    re.compile(r"(?i)\b[a-z0-9._%+-]+:[^/\s@]{8,}@"),
    re.compile(
        r"(?i)\b(api[_-]?key|client[_-]?secret|password|passwd|token|secret|access[_-]?token|"
        r"secret[_-]?key|private[_-]?key|credential|database[_-]?url|connection[_-]?string)"
        r"\b(\s*[:=]\s*)(['\"]?)[A-Za-z0-9._/+=:-]{4,}"
    ),
)
TOKEN_RE = re.compile(r"[A-Za-z_][A-Za-z0-9_]{1,}")


@dataclass(frozen=True)
class CodeChunk:
    text: str
    function_name: str | None
    class_name: str | None
    start_line: int
    end_line: int


def eligible_file(path: str, size: int | None, max_bytes: int = 1_000_000) -> bool:
    candidate = PurePosixPath(path)
    lowered_parts = {part.lower() for part in candidate.parts}
    name = candidate.name.lower()
    if lowered_parts & EXCLUDED_PARTS or candidate.suffix.lower() not in SUPPORTED_EXTENSIONS:
        return False
    if any("secret" in part or "credential" in part for part in lowered_parts):
        return False
    if name.startswith(".env") or name in {
        "credentials",
        "secrets",
        "id_rsa",
        "id_ed25519",
    }:
        return False
    if candidate.suffix.lower() in {".pem", ".key", ".p12", ".pfx", ".crt", ".log"}:
        return False
    if name.endswith((".min.js", ".min.css", ".map", ".lock")):
        return False
    return size is None or size <= max_bytes


def sanitize_source(text: str) -> str:
    """Redact common credential assignments and omit files containing private keys."""
    if "\x00" in text:
        return ""
    if any(
        pattern.search(text) and "PRIVATE KEY" in pattern.pattern for pattern in SECRET_PATTERNS
    ):
        return ""
    cleaned = text
    for pattern in SECRET_PATTERNS:
        if "PRIVATE KEY" not in pattern.pattern:
            cleaned = pattern.sub(
                lambda match: (
                    f"{match.group(1)}{match.group(2)}[REDACTED]"
                    if match.lastindex and match.lastindex >= 2
                    else "[REDACTED]"
                ),
                cleaned,
            )
    return cleaned


def chunk_source(path: str, source: str) -> list[CodeChunk]:
    lines = source.splitlines()
    if not lines:
        return []
    if path.lower().endswith(".py"):
        parsed = _python_chunks(source)
        if parsed:
            return parsed
    return _logical_chunks(lines)


def source_tokens(text: str) -> set[str]:
    return {token.lower() for token in TOKEN_RE.findall(text)}


def _python_chunks(source: str) -> list[CodeChunk]:
    try:
        tree = ast.parse(source)
    except SyntaxError:
        return []
    lines = source.splitlines()
    chunks: list[CodeChunk] = []
    occupied_until = 0
    for node in tree.body:
        if not isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef, ast.ClassDef)):
            continue
        start = min((decorator.lineno for decorator in node.decorator_list), default=node.lineno)
        end = getattr(node, "end_lineno", node.lineno)
        if start > occupied_until + 1:
            chunks.extend(_logical_chunks(lines[occupied_until : start - 1], offset=occupied_until))
        chunks.append(
            CodeChunk(
                text="\n".join(lines[start - 1 : end]),
                function_name=node.name
                if isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef))
                else None,
                class_name=node.name if isinstance(node, ast.ClassDef) else None,
                start_line=start,
                end_line=end,
            )
        )
        if isinstance(node, ast.ClassDef):
            for member in node.body:
                if isinstance(member, (ast.FunctionDef, ast.AsyncFunctionDef)):
                    method_start = min(
                        (decorator.lineno for decorator in member.decorator_list),
                        default=member.lineno,
                    )
                    method_end = getattr(member, "end_lineno", member.lineno)
                    chunks.append(
                        CodeChunk(
                            text="\n".join(lines[method_start - 1 : method_end]),
                            function_name=member.name,
                            class_name=node.name,
                            start_line=method_start,
                            end_line=method_end,
                        )
                    )
        occupied_until = end
    if occupied_until < len(lines):
        chunks.extend(_logical_chunks(lines[occupied_until:], offset=occupied_until))
    return [chunk for chunk in chunks if chunk.text.strip()]


def _logical_chunks(lines: list[str], offset: int = 0) -> list[CodeChunk]:
    chunks: list[CodeChunk] = []
    block: list[str] = []
    block_start = offset + 1
    for index, line in enumerate(lines, start=offset + 1):
        if not line.strip():
            if block:
                chunks.append(CodeChunk("\n".join(block), None, None, block_start, index - 1))
                block = []
            block_start = index + 1
            continue
        if not block:
            block_start = index
        block.append(line)
        if len(block) >= 80:
            chunks.append(CodeChunk("\n".join(block), None, None, block_start, index))
            block = []
            block_start = index + 1
    if block:
        chunks.append(CodeChunk("\n".join(block), None, None, block_start, offset + len(lines)))
    return chunks
