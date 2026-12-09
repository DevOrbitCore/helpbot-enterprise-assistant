"""MCP stdio server exposing local, token-conscious code tools to VS Code."""

from __future__ import annotations

import argparse
import logging
from pathlib import Path
from typing import Literal

from mcp.server.fastmcp import FastMCP
from workspace_tools import WorkspaceTools

logging.basicConfig(level=logging.INFO)

parser = argparse.ArgumentParser()
parser.add_argument("--workspace", type=Path, default=Path.cwd())
args = parser.parse_args()

workspace = WorkspaceTools(args.workspace)
mcp = FastMCP("personal-codebase")


@mcp.tool(annotations={"readOnlyHint": True, "openWorldHint": False})
def search_code(query: str, limit: int = 5) -> str:
    """Search the local workspace and return only a few relevant, line-numbered snippets."""
    return workspace.search_code(query, limit)


@mcp.tool(annotations={"readOnlyHint": True, "openWorldHint": False})
def read_code(path: str, start_line: int = 1, end_line: int | None = None) -> str:
    """Read at most 100 lines from one supported source file in the local workspace."""
    return workspace.read_code(path, start_line, end_line)


@mcp.tool(annotations={"readOnlyHint": True, "openWorldHint": False})
def propose_file_change(
    path: str,
    action: Literal["create", "update", "delete"],
    new_text: str = "",
    old_text: str = "",
    expected_sha256: str = "",
) -> str:
    """Preview a local create, exact-text update, or hash-checked delete. This never writes."""
    if action not in {"create", "update", "delete"}:
        raise ValueError("action must be create, update, or delete.")
    return workspace.propose_file_change(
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
    return workspace.apply_file_change(proposal_id, approval)


if __name__ == "__main__":
    mcp.run(transport="stdio")
