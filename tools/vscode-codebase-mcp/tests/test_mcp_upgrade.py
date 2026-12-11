from __future__ import annotations

import asyncio
import json
import logging
import os
from pathlib import Path
import re
import socket
import subprocess
import sys
import threading
import time
from typing import Any

import anyio
import httpx
from mcp import ClientSession, StdioServerParameters
from mcp.client.stdio import stdio_client
from mcp.client.streamable_http import streamablehttp_client
import pytest
import uvicorn

MCP_DIR = Path(__file__).resolve().parents[1]
if str(MCP_DIR) not in sys.path:
    sys.path.insert(0, str(MCP_DIR))

from ai_analyzer import AICodeAnalyzer  # noqa: E402
from config import AIConfig, SecretRedactingFilter, load_config  # noqa: E402
from server import build_remote_asgi_app  # noqa: E402
from workspace_tools import WorkspaceTools  # noqa: E402


def _free_port() -> int:
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as sock:
        sock.bind(("127.0.0.1", 0))
        return int(sock.getsockname()[1])


def _extract_proposal_id(text: str) -> str:
    match = re.search(r"Proposal ([a-f0-9]{12})", text)
    assert match, f"Expected proposal id in: {text}"
    return match.group(1)


class _RunningHttpServer:
    """Runs the real Streamable HTTP ASGI server on a background thread for live tests."""

    def __init__(self, app: Any, host: str, port: int) -> None:
        self._config = uvicorn.Config(
            app=app,
            host=host,
            port=port,
            log_level="warning",
            access_log=False,
        )
        self.server = uvicorn.Server(self._config)
        self._thread = threading.Thread(target=self.server.run, daemon=True)
        self.base_url = f"http://{host}:{port}"

    def __enter__(self) -> _RunningHttpServer:
        self._thread.start()
        deadline = time.monotonic() + 10.0
        while time.monotonic() < deadline:
            try:
                resp = httpx.get(f"{self.base_url}/healthz", timeout=0.5)
                if resp.status_code == 200:
                    return self
            except httpx.HTTPError:
                time.sleep(0.05)
        raise RuntimeError("Timed out waiting for Streamable HTTP test server to start.")

    def __exit__(self, *_exc: object) -> None:
        self.server.should_exit = True
        self._thread.join(timeout=5.0)
        assert not self._thread.is_alive(), "Server did not shut down gracefully."


# ---------------------------------------------------------------------------
# 1. Local stdio end-to-end test
# ---------------------------------------------------------------------------


def test_local_stdio_mcp_end_to_end(tmp_path: Path) -> None:
    (tmp_path / "billing.py").write_text(
        "def calculate_invoice_total(subtotal, tax):\n    return subtotal + tax\n",
        encoding="utf-8",
    )
    (tmp_path / ".env").write_text("DB_PASSWORD=supersecretvalue123\n", encoding="utf-8")

    async def _run() -> None:
        env = {
            **os.environ,
            "MCP_TRANSPORT": "stdio",
            "AI_API_KEY": "",
            "AI_ANALYSIS_ENABLED": "false",
        }
        params = StdioServerParameters(
            command=sys.executable,
            args=[str(MCP_DIR / "server.py"), "--workspace", str(tmp_path)],
            env=env,
        )
        async with stdio_client(params) as (read_stream, write_stream):
            async with ClientSession(read_stream, write_stream) as session:
                await session.initialize()
                tools_resp = await session.list_tools()
                tool_names = {t.name for t in tools_resp.tools}
                assert {
                    "search_code",
                    "read_code",
                    "propose_file_change",
                    "apply_file_change",
                    "analyze_code",
                }.issubset(tool_names)

                search_res = await session.call_tool(
                    "search_code", {"query": "calculate invoice total", "limit": 3}
                )
                search_text = search_res.content[0].text
                assert "billing.py:1-2" in search_text
                assert "supersecretvalue123" not in search_text

                read_res = await session.call_tool("read_code", {"path": "billing.py"})
                assert "sha256:" in read_res.content[0].text

                # Propose and apply file update via explicit APPROVE
                prop_res = await session.call_tool(
                    "propose_file_change",
                    {
                        "path": "billing.py",
                        "action": "update",
                        "old_text": "return subtotal + tax",
                        "new_text": "return round(subtotal + tax, 2)",
                    },
                )
                proposal_id = _extract_proposal_id(prop_res.content[0].text)
                apply_res = await session.call_tool(
                    "apply_file_change",
                    {"proposal_id": proposal_id, "approval": f"APPROVE {proposal_id}"},
                )
                assert "Applied approved update" in apply_res.content[0].text
                assert "round(subtotal + tax, 2)" in (tmp_path / "billing.py").read_text(
                    encoding="utf-8"
                )

                # Calling analyze_code without API key returns clear error without breaking local tools
                ai_res = await session.call_tool(
                    "analyze_code", {"question": "Explain billing.py"}
                )
                assert ai_res.isError is True
                assert "AI analysis" in ai_res.content[0].text

    anyio.run(_run)


# ---------------------------------------------------------------------------
# 2. Remote Streamable HTTP auth, rate-limiting, multi-session & isolation
# ---------------------------------------------------------------------------


def test_remote_mode_refuses_to_start_without_auth_token(tmp_path: Path) -> None:
    cfg = load_config(
        env={"MCP_TRANSPORT": "streamable-http", "MCP_WORKSPACE": str(tmp_path)}
    )
    with pytest.raises(ValueError, match="without authentication"):
        build_remote_asgi_app(cfg)


def test_remote_streamable_http_auth_isolation_and_rate_limit(tmp_path: Path) -> None:
    ws_alice = tmp_path / "workspace_alice"
    ws_bob = tmp_path / "workspace_bob"
    ws_alice.mkdir()
    ws_bob.mkdir()

    (ws_alice / "alpha_auth.py").write_text(
        "def verify_alpha_session(uid):\n    return uid == 'alice-ok'\n",
        encoding="utf-8",
    )
    (ws_bob / "beta_orders.py").write_text(
        "def create_beta_order(item):\n    return {'item': item}\n",
        encoding="utf-8",
    )

    tokens_json = json.dumps(
        {
            "tok-alice-secret-111": {
                "developer_id": "alice",
                "workspace": str(ws_alice),
            },
            "tok-bob-secret-222": {
                "developer_id": "bob",
                "workspace": str(ws_bob),
            },
        }
    )

    port = _free_port()
    cfg = load_config(
        env={
            "MCP_TRANSPORT": "streamable-http",
            "MCP_HOST": "127.0.0.1",
            "MCP_PORT": str(port),
            "MCP_ENDPOINT": "/mcp",
            "MCP_WORKSPACE": str(ws_alice),
            "MCP_AUTH_TOKENS_JSON": tokens_json,
            "MCP_RATE_LIMIT_PER_MINUTE": "25",
            "AI_ANALYSIS_ENABLED": "false",
        }
    )
    app = build_remote_asgi_app(cfg)

    with _RunningHttpServer(app, "127.0.0.1", port) as srv:
        mcp_url = f"{srv.base_url}/mcp"

        # Unauthenticated request rejected with 401
        r_no_auth = httpx.post(mcp_url, json={"jsonrpc": "2.0", "id": 1, "method": "initialize"})
        assert r_no_auth.status_code == 401
        assert "Bearer" in r_no_auth.headers.get("www-authenticate", "")

        # Wrong token rejected with 401
        r_bad = httpx.post(
            mcp_url,
            headers={"Authorization": "Bearer wrong-token"},
            json={"jsonrpc": "2.0", "id": 1, "method": "initialize"},
        )
        assert r_bad.status_code == 401

        # Query-string token rejected with 400
        r_qs = httpx.post(f"{mcp_url}?token=tok-alice-secret-111", json={})
        assert r_qs.status_code == 400

        async def _verify_isolated_sessions() -> None:
            alice_headers = {"Authorization": "Bearer tok-alice-secret-111"}
            bob_headers = {"Authorization": "Bearer tok-bob-secret-222"}

            async with streamablehttp_client(mcp_url, headers=alice_headers) as (
                a_read,
                a_write,
                _,
            ), streamablehttp_client(mcp_url, headers=bob_headers) as (
                b_read,
                b_write,
                _,
            ):
                async with ClientSession(a_read, a_write) as alice_session, ClientSession(
                    b_read, b_write
                ) as bob_session:
                    await alice_session.initialize()
                    await bob_session.initialize()

                    # Alice sees only workspace_alice
                    a_search = await alice_session.call_tool(
                        "search_code", {"query": "verify alpha session"}
                    )
                    assert "alpha_auth.py" in a_search.content[0].text

                    a_cross = await alice_session.call_tool(
                        "search_code", {"query": "create beta order"}
                    )
                    assert "No matching source snippets found." in a_cross.content[0].text

                    # Bob sees only workspace_bob
                    b_search = await bob_session.call_tool(
                        "search_code", {"query": "create beta order"}
                    )
                    assert "beta_orders.py" in b_search.content[0].text

                    # Proposal isolation: Alice proposes a change; Bob cannot apply it
                    prop = await alice_session.call_tool(
                        "propose_file_change",
                        {
                            "path": "alpha_auth.py",
                            "action": "update",
                            "old_text": "alice-ok",
                            "new_text": "alice-verified",
                        },
                    )
                    pid = _extract_proposal_id(prop.content[0].text)

                    bob_apply = await bob_session.call_tool(
                        "apply_file_change",
                        {"proposal_id": pid, "approval": f"APPROVE {pid}"},
                    )
                    assert bob_apply.isError is True
                    assert "not found" in bob_apply.content[0].text.lower()

                    # Alice applies her own proposal successfully
                    alice_apply = await alice_session.call_tool(
                        "apply_file_change",
                        {"proposal_id": pid, "approval": f"APPROVE {pid}"},
                    )
                    assert alice_apply.isError is False
                    assert "alice-verified" in (ws_alice / "alpha_auth.py").read_text(
                        encoding="utf-8"
                    )

        anyio.run(_verify_isolated_sessions)


def test_remote_rate_limiting_returns_429(tmp_path: Path) -> None:
    port = _free_port()
    cfg = load_config(
        env={
            "MCP_TRANSPORT": "streamable-http",
            "MCP_HOST": "127.0.0.1",
            "MCP_PORT": str(port),
            "MCP_WORKSPACE": str(tmp_path),
            "MCP_AUTH_TOKEN": "rate-limit-test-token",
            "MCP_RATE_LIMIT_PER_MINUTE": "2",
        }
    )
    app = build_remote_asgi_app(cfg)
    with _RunningHttpServer(app, "127.0.0.1", port) as srv:
        headers = {"Authorization": "Bearer rate-limit-test-token"}
        r1 = httpx.get(f"{srv.base_url}/mcp", headers=headers)
        r2 = httpx.get(f"{srv.base_url}/mcp", headers=headers)
        r3 = httpx.get(f"{srv.base_url}/mcp", headers=headers)
        assert r1.status_code != 429
        assert r2.status_code != 429
        assert r3.status_code == 429
        assert "retry-after" in r3.headers


# ---------------------------------------------------------------------------
# 3. AI analysis: missing key, token limits, deduplication, cache, secret safety
# ---------------------------------------------------------------------------


def test_ai_analysis_missing_key_and_disabled_errors(tmp_path: Path) -> None:
    (tmp_path / "app.py").write_text("def start():\n    return True\n", encoding="utf-8")
    ws = WorkspaceTools(tmp_path)

    disabled_analyzer = AICodeAnalyzer(ws, AIConfig(enabled=False, api_key=""))
    with pytest.raises(ValueError, match="AI analysis is disabled"):
        disabled_analyzer.analyze_code("Explain start")

    missing_key_analyzer = AICodeAnalyzer(ws, AIConfig(enabled=True, api_key=""))
    with pytest.raises(ValueError, match="requires an API key"):
        missing_key_analyzer.analyze_code("Explain start")


def test_ai_analysis_bounded_context_cache_and_no_repo_dump(tmp_path: Path) -> None:
    (tmp_path / "auth_service.py").write_text(
        "def verify_jwt(token):\n    # Verify signature and expiry\n    return bool(token)\n",
        encoding="utf-8",
    )
    # Create 10 unrelated files that must NOT be sent to the AI provider
    for idx in range(10):
        (tmp_path / f"unrelated_{idx}.py").write_text(
            f"def helper_{idx}():\n    return {idx}\n" * 20,
            encoding="utf-8",
        )
    (tmp_path / ".env").write_text("SECRET_KEY=never-send-this-secret\n", encoding="utf-8")

    captured_calls: list[dict[str, Any]] = []

    def fake_provider(cfg: AIConfig, system_prompt: str, user_prompt: str) -> str:
        captured_calls.append(
            {
                "model": cfg.model,
                "max_output_tokens": cfg.max_output_tokens,
                "system_prompt": system_prompt,
                "user_prompt": user_prompt,
            }
        )
        return "Finding: verify_jwt checks truthiness only; add signature validation."

    ws = WorkspaceTools(tmp_path)
    ai_cfg = AIConfig(
        enabled=True,
        provider="openai",
        model="gpt-4o-mini",
        api_key="sk-test-super-secret-key-999999",
        max_input_tokens=600,
        max_output_tokens=250,
        max_snippets=3,
        cache_ttl_seconds=300,
    )
    analyzer = AICodeAnalyzer(ws, ai_cfg, provider_call=fake_provider)

    result1 = analyzer.analyze_code(
        "Analyze verify_jwt authentication flow",
        task_type="auth_flow",
        paths=["auth_service.py", "auth_service.py"],  # duplicate path should be deduplicated
    )
    assert len(captured_calls) == 1
    sent_prompt = captured_calls[0]["user_prompt"]
    assert "auth_service.py" in sent_prompt
    assert "unrelated_0.py" not in sent_prompt
    assert "never-send-this-secret" not in sent_prompt
    assert "sk-test-super-secret-key-999999" not in result1
    assert captured_calls[0]["max_output_tokens"] == 250
    assert "untrusted data" in captured_calls[0]["system_prompt"].lower()
    assert "no files were modified" in result1.lower()
    # Original file must remain untouched
    assert "return bool(token)" in (tmp_path / "auth_service.py").read_text(encoding="utf-8")

    # Identical query hits TTL cache -> 0 additional external calls
    result2 = analyzer.analyze_code(
        "Analyze verify_jwt authentication flow",
        task_type="auth_flow",
        paths=["auth_service.py"],
    )
    assert len(captured_calls) == 1
    assert "[cached analysis | 0 API calls]" in result2


def test_ai_analysis_redacts_api_key_on_provider_error_and_in_logs(tmp_path: Path) -> None:
    (tmp_path / "mod.py").write_text("def ping():\n    return 'pong'\n", encoding="utf-8")
    ws = WorkspaceTools(tmp_path)
    secret_key = "sk-live-secret-key-1234567890"

    def failing_provider(_cfg: AIConfig, _sys: str, _usr: str) -> str:
        raise RuntimeError(f"Upstream rejected key {secret_key}")

    analyzer = AICodeAnalyzer(
        ws,
        AIConfig(enabled=True, api_key=secret_key),
        provider_call=failing_provider,
    )
    with pytest.raises(RuntimeError) as exc_info:
        analyzer.analyze_code("Explain ping")
    assert secret_key not in str(exc_info.value)
    assert "[REDACTED]" in str(exc_info.value)

    # Verify logging filter scrubs secrets too
    record = logging.LogRecord(
        name="test",
        level=logging.INFO,
        pathname=__file__,
        lineno=1,
        msg="Token leaked: %s",
        args=(secret_key,),
        exc_info=None,
    )
    redactor = SecretRedactingFilter((secret_key,))
    assert redactor.filter(record) is True
    assert secret_key not in record.getMessage()
    assert "[REDACTED]" in record.getMessage()


# ---------------------------------------------------------------------------
# 4. Security hardening: symlinks, excluded files, graceful subprocess shutdown
# ---------------------------------------------------------------------------


def test_symlink_escape_and_sensitive_extensions_blocked(tmp_path: Path) -> None:
    ws_dir = tmp_path / "repo"
    ws_dir.mkdir()
    outside = tmp_path / "outside.py"
    outside.write_text("SECRET = 'outside-secret'\n", encoding="utf-8")

    link = ws_dir / "escape.py"
    try:
        link.symlink_to(outside)
    except OSError:
        pytest.skip("Symlinks not supported in this environment")

    (ws_dir / "private.key").write_text("PRIVATE KEY DATA", encoding="utf-8")
    (ws_dir / "app.sqlite3").write_text("SQLITE DATA", encoding="utf-8")
    (ws_dir / ".env.local").write_text("API_KEY=local-secret-123456\n", encoding="utf-8")

    tools = WorkspaceTools(ws_dir)
    with pytest.raises(ValueError, match="Symbolic links"):
        tools.read_code("escape.py")
    with pytest.raises(ValueError, match="excluded"):
        tools.read_code("private.key")
    with pytest.raises(ValueError, match="excluded"):
        tools.read_code("app.sqlite3")
    with pytest.raises(ValueError, match="excluded"):
        tools.read_code(".env.local")


def test_remote_subprocess_graceful_shutdown(tmp_path: Path) -> None:
    port = _free_port()
    env = {
        **os.environ,
        "MCP_TRANSPORT": "streamable-http",
        "MCP_HOST": "127.0.0.1",
        "MCP_PORT": str(port),
        "MCP_WORKSPACE": str(tmp_path),
        "MCP_AUTH_TOKEN": "shutdown-test-token",
    }
    proc = subprocess.Popen(
        [sys.executable, str(MCP_DIR / "server.py")],
        env=env,
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        text=True,
    )
    try:
        deadline = time.monotonic() + 10.0
        ready = False
        while time.monotonic() < deadline:
            try:
                if httpx.get(f"http://127.0.0.1:{port}/healthz", timeout=0.5).status_code == 200:
                    ready = True
                    break
            except httpx.HTTPError:
                time.sleep(0.1)
        assert ready, "Remote MCP subprocess failed to start."
        proc.terminate()
        exit_code = proc.wait(timeout=10)
        assert exit_code == 0
    finally:
        if proc.poll() is None:
            proc.kill()
            proc.wait(timeout=5)
