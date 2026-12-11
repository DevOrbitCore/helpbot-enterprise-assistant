"""Authentication, workspace isolation, and rate limiting for remote Streamable HTTP MCP."""

from __future__ import annotations

from collections import deque
import contextvars
from dataclasses import dataclass
import hmac
import json
import threading
import time
from typing import Any, Callable

from ai_analyzer import AICodeAnalyzer, ProviderCallFn
from config import AIConfig, DeveloperGrant, ServerConfig
from workspace_tools import WorkspaceTools


@dataclass
class DeveloperSession:
    """Isolated per-developer workspace tools, pending proposals, and AI cache."""

    developer_id: str
    workspace: WorkspaceTools
    analyzer: AICodeAnalyzer


active_session_var: contextvars.ContextVar[DeveloperSession | None] = (
    contextvars.ContextVar("personal_codebase_mcp_session", default=None)
)


class SessionRegistry:
    """Authenticates bearer tokens and isolates WorkspaceTools per developer."""

    def __init__(
        self,
        grants: tuple[DeveloperGrant, ...],
        ai_config: AIConfig,
        *,
        provider_call: ProviderCallFn | None = None,
    ) -> None:
        if not grants:
            raise ValueError(
                "Remote HTTP mode requires at least one auth token "
                "(set MCP_AUTH_TOKEN or MCP_AUTH_TOKENS_JSON)."
            )
        self._grants = grants
        self._ai_config = ai_config
        self._provider_call = provider_call
        self._sessions: dict[str, DeveloperSession] = {}
        self._lock = threading.Lock()

    def authenticate(self, candidate_token: str) -> DeveloperSession | None:
        """Validate bearer token in constant time and return the developer's isolated session."""
        if not candidate_token:
            return None
        matched_grant: DeveloperGrant | None = None
        for grant in self._grants:
            if hmac.compare_digest(candidate_token, grant.token):
                matched_grant = grant
        if matched_grant is None:
            return None

        with self._lock:
            session = self._sessions.get(matched_grant.developer_id)
            if session is None:
                ws = WorkspaceTools(matched_grant.workspace)
                analyzer = AICodeAnalyzer(
                    ws, self._ai_config, provider_call=self._provider_call
                )
                session = DeveloperSession(
                    developer_id=matched_grant.developer_id,
                    workspace=ws,
                    analyzer=analyzer,
                )
                self._sessions[matched_grant.developer_id] = session
            return session


class SlidingWindowRateLimiter:
    """Per-developer sliding 60-second request rate limiter."""

    def __init__(
        self,
        max_requests_per_minute: int,
        *,
        clock: Callable[[], float] | None = None,
    ) -> None:
        self._limit = max_requests_per_minute
        self._clock = clock or time.monotonic
        self._windows: dict[str, deque[float]] = {}
        self._lock = threading.Lock()

    def check(self, key: str) -> tuple[bool, int]:
        """Return (allowed, retry_after_seconds)."""
        now = self._clock()
        cutoff = now - 60.0
        with self._lock:
            bucket = self._windows.setdefault(key, deque())
            while bucket and bucket[0] <= cutoff:
                bucket.popleft()
            if len(bucket) >= self._limit:
                retry_after = max(1, int(60.0 - (now - bucket[0])) + 1)
                return False, retry_after
            bucket.append(now)
            return True, 0


async def _send_json_response(
    send: Any,
    status: int,
    payload: dict[str, Any],
    extra_headers: list[tuple[bytes, bytes]] | None = None,
) -> None:
    body = json.dumps(payload).encode("utf-8")
    headers: list[tuple[bytes, bytes]] = [
        (b"content-type", b"application/json"),
        (b"content-length", str(len(body)).encode("ascii")),
        (b"cache-control", b"no-store"),
        (b"x-content-type-options", b"nosniff"),
    ]
    if extra_headers:
        headers.extend(extra_headers)
    await send(
        {
            "type": "http.response.start",
            "status": status,
            "headers": headers,
        }
    )
    await send({"type": "http.response.body", "body": body})


class RemoteAuthAndRateLimitMiddleware:
    """Raw ASGI middleware enforcing bearer auth, rate limiting, and session isolation.

    Uses raw ASGI instead of Starlette BaseHTTPMiddleware so Streamable HTTP SSE
    streams are never buffered or broken.
    """

    def __init__(
        self,
        app: Any,
        *,
        registry: SessionRegistry,
        rate_limiter: SlidingWindowRateLimiter,
        mcp_endpoint: str = "/mcp",
    ) -> None:
        self._app = app
        self._registry = registry
        self._rate_limiter = rate_limiter
        self._mcp_endpoint = mcp_endpoint

    async def __call__(self, scope: dict[str, Any], receive: Any, send: Any) -> None:
        if scope.get("type") != "http":
            await self._app(scope, receive, send)
            return

        path = scope.get("path", "")

        if path == "/healthz":
            await _send_json_response(send, 200, {"status": "ok"})
            return

        # Reject secrets placed in query strings so reverse proxies do not log them.
        query_string = (scope.get("query_string") or b"").decode("latin-1").lower()
        if any(
            bad in query_string
            for bad in ("token=", "api_key=", "access_token=", "auth=")
        ):
            await _send_json_response(
                send,
                400,
                {
                    "error": "Do not pass authentication tokens in URL query parameters; use Authorization: Bearer header."
                },
            )
            return

        # Authenticate via Authorization: Bearer <token>.
        headers = {
            k.decode("latin-1").lower(): v.decode("latin-1")
            for k, v in scope.get("headers", ())
        }
        auth_header = headers.get("authorization", "")
        token = ""
        if auth_header.lower().startswith("bearer "):
            token = auth_header[7:].strip()

        session = self._registry.authenticate(token)
        if session is None:
            await _send_json_response(
                send,
                401,
                {"error": "Unauthorized. Provide a valid Authorization: Bearer token."},
                extra_headers=[(b"www-authenticate", b'Bearer realm="personal-codebase-mcp"')],
            )
            return

        allowed, retry_after = self._rate_limiter.check(session.developer_id)
        if not allowed:
            await _send_json_response(
                send,
                429,
                {"error": "Rate limit exceeded. Slow down and retry later."},
                extra_headers=[(b"retry-after", str(retry_after).encode("ascii"))],
            )
            return

        async def send_with_security_headers(message: dict[str, Any]) -> None:
            if message.get("type") == "http.response.start":
                raw_headers = list(message.get("headers", []))
                existing_names = {k.lower() for k, _ in raw_headers}
                if b"x-content-type-options" not in existing_names:
                    raw_headers.append((b"x-content-type-options", b"nosniff"))
                if b"cache-control" not in existing_names:
                    raw_headers.append((b"cache-control", b"no-store"))
                message = {**message, "headers": raw_headers}
            await send(message)

        ctx_token = active_session_var.set(session)
        try:
            await self._app(scope, receive, send_with_security_headers)
        finally:
            active_session_var.reset(ctx_token)


def build_remote_middleware(
    app: Any,
    config: ServerConfig,
    *,
    provider_call: ProviderCallFn | None = None,
    clock: Callable[[], float] | None = None,
) -> RemoteAuthAndRateLimitMiddleware:
    """Wrap a FastMCP Streamable HTTP ASGI app with auth, rate limit, and isolation."""
    registry = SessionRegistry(
        config.auth_grants, config.ai, provider_call=provider_call
    )
    limiter = SlidingWindowRateLimiter(config.rate_limit_per_minute, clock=clock)
    return RemoteAuthAndRateLimitMiddleware(
        app,
        registry=registry,
        rate_limiter=limiter,
        mcp_endpoint=config.endpoint,
    )
