"""Developer-only MCP server supporting local stdio and authenticated remote Streamable HTTP."""

from __future__ import annotations

import argparse
import logging
from pathlib import Path
import signal
import sys
from typing import Any, Callable, Literal

from mcp.server.fastmcp import FastMCP
from mcp.server.transport_security import TransportSecuritySettings
import uvicorn

from ai_analyzer import AICodeAnalyzer, AnalysisTaskType, ProviderCallFn
from config import ServerConfig, configure_logging, load_config
from remote_security import (
    DeveloperSession,
    active_session_var,
    build_remote_middleware,
)
from workspace_tools import WorkspaceTools

logger = logging.getLogger("personal_codebase_mcp")


def _build_transport_security(config: ServerConfig) -> TransportSecuritySettings:
    """Configure DNS-rebinding protection while allowing local and configured reverse-proxy hosts."""
    allowed_hosts: list[str] = [
        "127.0.0.1:*",
        "localhost:*",
        "[::1]:*",
        f"{config.host}:*",
        config.host,
    ]
    for host in config.allowed_hosts:
        if host not in allowed_hosts:
            allowed_hosts.append(host)
        if ":" not in host and f"{host}:*" not in allowed_hosts:
            allowed_hosts.append(f"{host}:*")
    return TransportSecuritySettings(
        enable_dns_rebinding_protection=True,
        allowed_hosts=allowed_hosts,
    )


def create_mcp_server(
    config: ServerConfig,
    *,
    provider_call: ProviderCallFn | None = None,
) -> FastMCP:
    """Create the FastMCP instance with preserved local tools and optional AI analysis."""
    default_workspace = WorkspaceTools(config.workspace)
    default_analyzer = AICodeAnalyzer(
        default_workspace, config.ai, provider_call=provider_call
    )
    default_session = DeveloperSession(
        developer_id="local",
        workspace=default_workspace,
        analyzer=default_analyzer,
    )

    def _current_session() -> DeveloperSession:
        session = active_session_var.get()
        if session is not None:
            return session
        if config.transport == "streamable-http":
            raise RuntimeError("No authenticated developer session bound to request.")
        return default_session

    mcp = FastMCP(
        "personal-codebase",
        host=config.host,
        port=config.port,
        streamable_http_path=config.endpoint,
        transport_security=_build_transport_security(config),
    )

    @mcp.tool(annotations={"readOnlyHint": True, "openWorldHint": False})
    def search_code(query: str, limit: int = 5) -> str:
        """Search the workspace locally and return only a few relevant, line-numbered snippets."""
        return _current_session().workspace.search_code(query, limit)

    @mcp.tool(annotations={"readOnlyHint": True, "openWorldHint": False})
    def read_code(path: str, start_line: int = 1, end_line: int | None = None) -> str:
        """Read at most 100 lines from one supported source file in the workspace."""
        return _current_session().workspace.read_code(path, start_line, end_line)

    @mcp.tool(annotations={"readOnlyHint": True, "openWorldHint": False})
    def propose_file_change(
        path: str,
        action: Literal["create", "update", "delete"],
        new_text: str = "",
        old_text: str = "",
        expected_sha256: str = "",
    ) -> str:
        """Preview a create, exact-text update, or hash-checked delete. This never writes."""
        if action not in {"create", "update", "delete"}:
            raise ValueError("action must be create, update, or delete.")
        return _current_session().workspace.propose_file_change(
            path,
            action,
            new_text=new_text,
            old_text=old_text,
            expected_sha256=expected_sha256,
        )

    @mcp.tool(
        annotations={
            "readOnlyHint": False,
            "destructiveHint": True,
            "openWorldHint": False,
        }
    )
    def apply_file_change(proposal_id: str, approval: str) -> str:
        """Apply a proposal only with its exact `APPROVE <proposal_id>` confirmation phrase."""
        return _current_session().workspace.apply_file_change(proposal_id, approval)

    @mcp.tool(annotations={"readOnlyHint": True, "openWorldHint": True})
    def analyze_code(
        question: str,
        task_type: AnalysisTaskType = "general",
        paths: list[str] | None = None,
        max_snippets: int = 5,
    ) -> str:
        """Run optional, token-bounded AI analysis over locally retrieved snippets (never modifies files)."""
        return _current_session().analyzer.analyze_code(
            question,
            task_type=task_type,
            paths=paths,
            max_snippets=max_snippets,
        )

    return mcp


def build_remote_asgi_app(
    config: ServerConfig,
    *,
    provider_call: ProviderCallFn | None = None,
    clock: Callable[[], float] | None = None,
) -> Any:
    """Create the authenticated, rate-limited Streamable HTTP ASGI application."""
    if not config.auth_grants:
        raise ValueError(
            "Refusing to start remote Streamable HTTP server without authentication. "
            "Set MCP_AUTH_TOKEN or MCP_AUTH_TOKENS_JSON."
        )
    mcp = create_mcp_server(config, provider_call=provider_call)
    starlette_app = mcp.streamable_http_app()
    return build_remote_middleware(
        starlette_app,
        config,
        provider_call=provider_call,
        clock=clock,
    )


def run_remote_server(config: ServerConfig) -> None:
    """Run the authenticated Streamable HTTP server with graceful SIGINT/SIGTERM shutdown."""
    app = build_remote_asgi_app(config)
    uv_config = uvicorn.Config(
        app=app,
        host=config.host,
        port=config.port,
        log_level="info",
        access_log=True,
        timeout_graceful_shutdown=10,
    )
    server = uvicorn.Server(uv_config)

    def _request_shutdown(signum: int, _frame: Any) -> None:
        logger.info("Received signal %s; shutting down MCP HTTP server gracefully.", signum)
        server.should_exit = True

    for sig in (signal.SIGINT, signal.SIGTERM):
        try:
            signal.signal(sig, _request_shutdown)
        except (ValueError, OSError):
            pass

    logger.info(
        "Starting Personal Codebase MCP (streamable-http) on http://%s:%s%s (grants=%d, ai_ready=%s)",
        config.host,
        config.port,
        config.endpoint,
        len(config.auth_grants),
        config.ai.is_ready,
    )
    server.run()


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Developer-only Personal Codebase MCP Server (local stdio or remote Streamable HTTP)."
    )
    parser.add_argument("--workspace", type=Path, default=None)
    parser.add_argument(
        "--transport",
        choices=["stdio", "streamable-http"],
        default=None,
        help="Transport mode (defaults to MCP_TRANSPORT or 'stdio').",
    )
    parser.add_argument("--host", type=str, default=None)
    parser.add_argument("--port", type=int, default=None)
    parser.add_argument("--endpoint", type=str, default=None)
    return parser.parse_args(argv)


def main(argv: list[str] | None = None) -> None:
    args = parse_args(argv)
    config = load_config(
        workspace_override=args.workspace,
        transport_override=args.transport,
        host_override=args.host,
        port_override=args.port,
        endpoint_override=args.endpoint,
    )
    configure_logging(config)

    if config.transport == "streamable-http":
        run_remote_server(config)
        return

    mcp = create_mcp_server(config)
    logger.info(
        "Starting Personal Codebase MCP (stdio) for workspace=%s (ai_ready=%s)",
        config.workspace,
        config.ai.is_ready,
    )
    mcp.run(transport="stdio")


if __name__ == "__main__":
    try:
        main()
    except ValueError as exc:
        print(f"Configuration error: {exc}", file=sys.stderr)
        sys.exit(2)
