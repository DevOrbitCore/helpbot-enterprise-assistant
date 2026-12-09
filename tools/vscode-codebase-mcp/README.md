# Personal VS Code Codebase Tools

This is developer-only local tooling. It is not part of the HelpBot runtime or customer-facing
widget. It exposes small, relevant snippets from the open workspace to VS Code's MCP clients,
avoiding full-repository prompt context and avoiding an embedding provider.

## Setup

Install the MCP SDK into the same Python environment that VS Code uses to launch MCP servers:

```bash
python -m pip install -r tools/vscode-codebase-mcp/requirements.txt
```

Open the repository root in VS Code and enable the `personal-codebase` MCP server from
`.vscode/mcp.json`. If your Python command is not named `python`, change the `command` value
to the interpreter path you use above. Restart the MCP server after changing the command.

## Tools

- `search_code(query, limit=5)` searches locally and returns at most eight small, line-numbered
  snippets. It uses local lexical matching, not an LLM or remote embedding service.
- `read_code(path, start_line=1, end_line=...)` reads a bounded excerpt (up to 100 lines) and
  includes its SHA-256 for review.
- `propose_file_change(...)` previews a create, exact-text update, or hash-checked delete. It
  returns a diff and an approval phrase but does not write.
- `apply_file_change(proposal_id, approval)` writes only when `approval` exactly matches
  `APPROVE <proposal_id>`. A changed file invalidates its proposal.

The agent must show the diff and wait for your explicit approval before calling
`apply_file_change`, which is marked as a destructive tool so VS Code can display the
appropriate tool approval prompt. Changes remain local; this tool does not commit or push. Supported source
files and secret filtering reuse the project's code parser. Environment files, credentials,
private keys, generated files, dependencies, and files over 1 MB are excluded.

## Example

In Copilot Chat, ask: “Find where the Add button on the registration page is rendered and show
me the smallest way to hide it.” The assistant should search and inspect only relevant snippets.
If you then ask it to propose the change, review the diff. Nothing is written until you explicitly
tell it to apply that displayed proposal using its exact approval phrase.
