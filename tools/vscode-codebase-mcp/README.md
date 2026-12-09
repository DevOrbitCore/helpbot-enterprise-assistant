# Personal Codebase MCP (Developer-Only Local & Remote Assistant)

Developer-only Model Context Protocol (MCP) server for exploring, analyzing, and proposing approval-gated edits to a codebase. It is strictly separate from the HelpBot / JOT ERP customer-facing application and never exposes developer tools or credentials to end users.

## Architecture & Modes

- **Local mode (`stdio`, default)**: Runs locally as a child process of VS Code / GitHub Copilot Agent mode. Requires no remote server, no open ports, and no internet access for `search_code`, `read_code`, `propose_file_change`, or `apply_file_change`.
- **Remote mode (`streamable-http`)**: Uses the official MCP Python SDK Streamable HTTP transport (`FastMCP.streamable_http_app()`), protected by mandatory Bearer token authentication, constant-time token comparison, per-developer workspace and proposal isolation, sliding-window rate limiting, DNS-rebinding protection, and graceful `SIGINT`/`SIGTERM` shutdown.
- **Optional AI analysis (`analyze_code`)**: Developer-initiated only. Runs local lexical search first, sends only bounded, sanitized snippets within configurable input/output token budgets, caches repeated unchanged queries, and never modifies files. If no API key is configured, all local tools continue working normally.

## 1. Local VS Code Setup

Install dependencies into the Python environment VS Code uses to launch MCP servers:

```bash
python -m pip install -r tools/vscode-codebase-mcp/requirements.txt
```

Open the repository root in VS Code. The existing `.vscode/mcp.json` runs the server in local `stdio` mode and automatically binds `--workspace ${workspaceFolder}`:

```json
{
  "servers": {
    "personal-codebase": {
      "type": "stdio",
      "command": "python",
      "args": [
        "${workspaceFolder}/tools/vscode-codebase-mcp/server.py",
        "--workspace",
        "${workspaceFolder}"
      ]
    }
  }
}
```

If your interpreter is not named `python` (for example `.venv/bin/python` or `python3`), update `"command"` in `.vscode/mcp.json` and restart the MCP server. Do not place secrets in `.vscode/mcp.json`.

## 2. GitHub Copilot Agent Mode in VS Code

1. Open Copilot Chat in VS Code and switch to **Agent** mode.
2. Enable the `personal-codebase` server from `.vscode/mcp.json` (or via **Chat: Open Customizations > MCP Servers**).
3. Ask Copilot to inspect or propose changes, for example:
   > "Find where the Add button on the registration page is rendered and show me the smallest way to hide it."
4. Copilot calls `search_code` and `read_code` locally without sending the full repository.
5. When asking for an edit, `propose_file_change` returns a unified diff and a `Proposal <id>` token without writing. Nothing is written until you explicitly approve `apply_file_change` with `APPROVE <proposal_id>`.

## 3. Remote MCP Deployment (Streamable HTTP over HTTPS)

Remote mode refuses to start unless `MCP_AUTH_TOKEN` or `MCP_AUTH_TOKENS_JSON` is configured. Always bind the Python server to `127.0.0.1` and terminate TLS at a reverse proxy (Nginx, Caddy, or Traefik) restricted to your developer VPN/network.

### Single-developer remote server

```bash
export MCP_TRANSPORT=streamable-http
export MCP_HOST=127.0.0.1
export MCP_PORT=8765
export MCP_ENDPOINT=/mcp
export MCP_WORKSPACE=/srv/repos/my-project
export MCP_AUTH_TOKEN="$(python -c 'import secrets; print(secrets.token_urlsafe(32))')"
export MCP_ALLOWED_HOSTS=mcp.internal.example.com

python tools/vscode-codebase-mcp/server.py
```

### Multi-developer isolated workspaces

Map distinct bearer tokens to isolated developer IDs and workspace paths via `MCP_AUTH_TOKENS_JSON`:

```bash
export MCP_AUTH_TOKENS_JSON='{"token-dev-a":{"developer_id":"alice","workspace":"/srv/repos/proj-a"},"token-dev-b":{"developer_id":"bob","workspace":"/srv/repos/proj-b"}}'
```

Each developer receives an isolated `WorkspaceTools` instance, isolated pending file-change proposals, isolated AI analysis cache, and an independent per-developer rate limit (`MCP_RATE_LIMIT_PER_MINUTE`, default `60`).

### HTTPS reverse proxy

See `tools/vscode-codebase-mcp/examples/nginx-reverse-proxy.conf` for a ready-to-adapt Nginx TLS configuration with `proxy_buffering off` (required for Streamable HTTP SSE streaming) and CIDR allowlisting. A minimal `/healthz` endpoint returns `{"status": "ok"}` without exposing secrets or workspace paths.

## 4. Compatible Remote MCP Client Configuration

Based on official GitHub Copilot documentation (`https://docs.github.com/en/copilot/concepts/customizations/mcp`), custom MCP server support varies by Copilot surface:

| GitHub Copilot Surface | Local `stdio` MCP | Custom Remote `http` (Streamable HTTP) MCP | Notes |
| :--- | :--- | :--- | :--- |
| **VS Code (Copilot Chat / Agent mode)** | Supported | Supported | Configured via `.vscode/mcp.json`, workspace `.mcp.json`, or user Copilot config. |
| **GitHub Copilot CLI** | Supported | Supported | Configured in `~/.copilot/mcp-config.json` or project `.mcp.json`. |
| **GitHub Copilot app** | Supported | Supported | Uses repository or local Copilot MCP configuration. |
| **Other IDEs (Visual Studio, JetBrains, Xcode, Eclipse)** | Supported | IDE-dependent | Connection and auth options vary by IDE extension. |
| **Copilot cloud agent & Copilot code review (GitHub.com)** | Not applicable (cloud) | Supported (key-based headers) | Configured in repository settings or Personal MCP servers (`github.com/copilot`). Query-string auth is unsupported; Copilot code review only invokes tools with `readOnlyHint: true`. |
| **GitHub.com Chat & GitHub Mobile Chat** | Not supported | Not supported | Use GitHub's preconfigured built-in tools only; separate from custom repository/local MCP servers. |

### VS Code remote client (`examples/mcp.remote.json`)

Use VS Code `inputs` with `"password": true` so bearer tokens are never saved in JSON or committed to Git:

```json
{
  "inputs": [
    {
      "type": "promptString",
      "id": "mcp-auth-token",
      "description": "Personal Codebase MCP Bearer Token",
      "password": true
    }
  ],
  "servers": {
    "personal-codebase-remote": {
      "type": "http",
      "url": "https://mcp.internal.example.com/mcp",
      "headers": {
        "Authorization": "Bearer ${input:mcp-auth-token}"
      }
    }
  }
}
```

### GitHub Copilot CLI / portable `.mcp.json` (`examples/copilot-cli-mcp.json`)

```json
{
  "mcpServers": {
    "personal-codebase-remote": {
      "type": "http",
      "url": "https://mcp.internal.example.com/mcp",
      "headers": {
        "Authorization": "Bearer ${MCP_AUTH_TOKEN}"
      },
      "tools": ["search_code", "read_code", "analyze_code"]
    }
  }
}
```

## 5. API Key Configuration (Optional)

AI analysis is **optional** and **developer-initiated**. Without an API key, `search_code`, `read_code`, `propose_file_change`, and `apply_file_change` work completely offline.

### Option A: Environment variables (recommended)

Copy `tools/vscode-codebase-mcp/.env.example` to a private file **outside** the repository (e.g., `~/.config/personal-codebase-mcp/.env`), fill in your values, and export them or point `MCP_ENV_FILE` to that path:

```bash
export AI_ANALYSIS_ENABLED=true
export AI_PROVIDER=openai          # openai | anthropic | gemini | openai-compatible
export AI_MODEL=gpt-4o-mini        # low-cost default
export AI_API_KEY="your-key-here"
export AI_MAX_INPUT_TOKENS=3000
export AI_MAX_OUTPUT_TOKENS=700
```

### Option B: OS-backed keyring

Install optional `keyring` (`pip install keyring`), store your key once, and enable `AI_API_KEY_KEYRING=true`:

```bash
python -c "import keyring; keyring.set_password('personal-codebase-mcp', 'ai_api_key', input('API key: '))"
export AI_ANALYSIS_ENABLED=true
export AI_API_KEY_KEYRING=true
```

API keys are never hardcoded, never committed to Git, never returned in tool outputs, and scrubbed from logs and error messages.

## 6. AI Analysis Usage (`analyze_code`)

Invoke `analyze_code` explicitly when deeper reasoning is needed:

- `question`: Specific developer question.
- `task_type`: `general`, `architecture`, `auth_flow`, `bugs_security`, `dependencies`, `change_impact`, `code_review`, or `explain`.
- `paths` (optional): Workspace-relative file list (deduplicated and capped at `AI_MAX_CONTEXT_FILES`, default `5`).
- `max_snippets` (optional): Max lexical snippets to attach (capped at `AI_MAX_SNIPPETS`, default `6`).

How token usage is minimized:
1. Local lexical search runs first (0 API tokens) to pick only relevant chunks.
2. Context is strictly capped by `AI_MAX_INPUT_TOKENS` and output by `AI_MAX_OUTPUT_TOKENS`.
3. Duplicate paths are read once; identical queries over unchanged files reuse the in-memory TTL cache (`AI_CACHE_TTL_SECONDS`) at 0 API cost.
4. `analyze_code` is strictly read-only (`readOnlyHint: true`) and treats all source code as untrusted data.

## 7. Security & Authentication

- **Developer-only boundary**: Standalone tool under `tools/vscode-codebase-mcp/`; never bundled into HelpBot / JOT ERP frontend or customer chatbot widgets.
- **Secret & file exclusions**: `.env`, `.env.*`, private keys (`.pem`, `.key`, `.p12`, `.pfx`), databases (`.sqlite3`, `.db`, `.mdf`), lockfiles, minified bundles, `node_modules`, `.git`, and files > 1 MB are excluded. Credential-like literals are redacted on read and rejected on proposals.
- **Path & symlink protection**: Enforces workspace-relative paths, rejects `..` traversal, absolute paths, and symbolic links.
- **Approval-gated edits**: `propose_file_change` never writes. `apply_file_change` requires exact `APPROVE <proposal_id>`, re-checks SHA-256 hashes before atomic replacement, and never commits or pushes.
- **Remote hardening**: Mandatory Bearer auth (constant-time compare), rejects query-string tokens (`400`), per-developer workspace/proposal isolation, sliding-window rate limiting (`429`), DNS-rebinding host allowlist (`MCP_ALLOWED_HOSTS`), and `no-store`/`nosniff` response headers.

## 8. Troubleshooting

- **`Configuration error: Refusing to start remote Streamable HTTP server without authentication`**: Set `MCP_AUTH_TOKEN` or `MCP_AUTH_TOKENS_JSON` before running with `MCP_TRANSPORT=streamable-http`.
- **`AI analysis is disabled` / `AI analysis requires an API key`**: Set `AI_ANALYSIS_ENABLED=true` and `AI_API_KEY` (or `AI_API_KEY_KEYRING=true`). Ordinary search, read, and proposal tools do not require this.
- **HTTP `421` / Invalid Host header behind reverse proxy**: Add your public proxy hostname to `MCP_ALLOWED_HOSTS` (e.g., `MCP_ALLOWED_HOSTS=mcp.internal.example.com`).
- **SSE disconnects or hangs behind Nginx**: Ensure `proxy_buffering off;` and `proxy_http_version 1.1;` are set in your reverse proxy config.
- **Run automated tests**:
  ```bash
  pytest tools/vscode-codebase-mcp/tests
  ```
