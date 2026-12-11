"""Developer-only configuration and secret-safe logging for Personal Codebase MCP."""

from __future__ import annotations

from dataclasses import dataclass, field
import json
import logging
import os
from pathlib import Path
from typing import Literal, Mapping

TransportMode = Literal["stdio", "streamable-http"]
AIProvider = Literal["openai", "anthropic", "gemini", "openai-compatible"]

DEFAULT_MODELS: dict[str, str] = {
    "openai": "gpt-4o-mini",
    "anthropic": "claude-3-5-haiku-latest",
    "gemini": "gemini-2.5-flash",
    "openai-compatible": "gpt-4o-mini",
}

HARD_MAX_INPUT_TOKENS = 12_000
HARD_MAX_OUTPUT_TOKENS = 4_000
KEYRING_SERVICE_NAME = "personal-codebase-mcp"
KEYRING_AI_KEY_ACCOUNT = "ai_api_key"


@dataclass(frozen=True)
class DeveloperGrant:
    """Authorized remote developer identity bound to a fixed workspace root."""

    developer_id: str
    workspace: Path
    token: str = field(repr=False)


@dataclass(frozen=True)
class AIConfig:
    """Optional, developer-only AI analysis configuration."""

    enabled: bool = False
    provider: AIProvider = "openai"
    model: str = "gpt-4o-mini"
    api_key: str = field(default="", repr=False)
    base_url: str = ""
    max_input_tokens: int = 3_000
    max_output_tokens: int = 700
    max_context_files: int = 5
    max_snippets: int = 6
    cache_ttl_seconds: int = 300
    timeout_seconds: float = 30.0

    @property
    def is_ready(self) -> bool:
        return self.enabled and bool(self.api_key.strip())


@dataclass(frozen=True)
class ServerConfig:
    """Complete runtime configuration for local stdio or remote Streamable HTTP mode."""

    transport: TransportMode = "stdio"
    workspace: Path = field(default_factory=Path.cwd)
    host: str = "127.0.0.1"
    port: int = 8765
    endpoint: str = "/mcp"
    auth_grants: tuple[DeveloperGrant, ...] = field(default=(), repr=False)
    allowed_hosts: tuple[str, ...] = ()
    rate_limit_per_minute: int = 60
    ai: AIConfig = field(default_factory=AIConfig)

    def secret_values(self) -> tuple[str, ...]:
        secrets: list[str] = []
        if self.ai.api_key:
            secrets.append(self.ai.api_key)
        for grant in self.auth_grants:
            if grant.token:
                secrets.append(grant.token)
        return tuple(s for s in secrets if len(s) >= 4)

    def safe_summary(self) -> dict[str, object]:
        return {
            "transport": self.transport,
            "workspace": str(self.workspace),
            "host": self.host,
            "port": self.port,
            "endpoint": self.endpoint,
            "auth_grants_configured": len(self.auth_grants),
            "rate_limit_per_minute": self.rate_limit_per_minute,
            "ai_analysis_enabled": self.ai.enabled,
            "ai_api_key_configured": bool(self.ai.api_key),
            "ai_provider": self.ai.provider,
            "ai_model": self.ai.model,
            "ai_max_input_tokens": self.ai.max_input_tokens,
            "ai_max_output_tokens": self.ai.max_output_tokens,
        }


def _parse_bool(raw: str | None, *, default: bool) -> bool:
    if raw is None or not raw.strip():
        return default
    lowered = raw.strip().lower()
    if lowered in {"1", "true", "yes", "on"}:
        return True
    if lowered in {"0", "false", "no", "off"}:
        return False
    raise ValueError(f"Invalid boolean setting: {raw!r}")


def _parse_int(
    raw: str | None, *, default: int, minimum: int, maximum: int, name: str
) -> int:
    if raw is None or not raw.strip():
        return default
    try:
        value = int(raw.strip())
    except ValueError as exc:
        raise ValueError(f"{name} must be an integer.") from exc
    if not minimum <= value <= maximum:
        raise ValueError(f"{name} must be between {minimum} and {maximum}.")
    return value


def _load_dotenv_file(path: Path) -> dict[str, str]:
    """Parse a simple developer-only .env file without external dependencies."""
    values: dict[str, str] = {}
    if not path.is_file():
        return values
    for raw_line in path.read_text(encoding="utf-8").splitlines():
        line = raw_line.strip()
        if not line or line.startswith("#") or "=" not in line:
            continue
        key, value = line.split("=", 1)
        key = key.strip()
        value = value.strip()
        if len(value) >= 2 and value[0] == value[-1] and value[0] in {"'", '"'}:
            value = value[1:-1]
        if key:
            values[key] = value
    return values


def _read_keyring_secret(service: str, account: str) -> str:
    """Optionally read a secret from the OS keyring if `keyring` is installed."""
    try:
        import keyring  # type: ignore[import-not-found]
    except ImportError:
        return ""
    try:
        value = keyring.get_password(service, account)
        return value.strip() if isinstance(value, str) else ""
    except Exception:
        return ""


def _parse_auth_grants(
    env: Mapping[str, str], default_workspace: Path
) -> tuple[DeveloperGrant, ...]:
    grants: list[DeveloperGrant] = []
    seen_tokens: set[str] = set()

    single_token = env.get("MCP_AUTH_TOKEN", "").strip()
    if single_token:
        grants.append(
            DeveloperGrant(
                developer_id=env.get("MCP_DEVELOPER_ID", "developer").strip()
                or "developer",
                workspace=default_workspace,
                token=single_token,
            )
        )
        seen_tokens.add(single_token)

    multi_raw = env.get("MCP_AUTH_TOKENS_JSON", "").strip()
    if multi_raw:
        try:
            parsed = json.loads(multi_raw)
        except json.JSONDecodeError as exc:
            raise ValueError("MCP_AUTH_TOKENS_JSON must be valid JSON.") from exc
        if not isinstance(parsed, dict):
            raise ValueError(
                "MCP_AUTH_TOKENS_JSON must be a JSON object mapping tokens to developer configs."
            )
        for token, entry in parsed.items():
            if not isinstance(token, str) or not token.strip():
                raise ValueError("Each token in MCP_AUTH_TOKENS_JSON must be a non-empty string.")
            clean_token = token.strip()
            if clean_token in seen_tokens:
                raise ValueError("Duplicate token configured in MCP_AUTH_TOKENS_JSON.")
            if isinstance(entry, str):
                dev_id = f"dev-{len(grants) + 1}"
                ws_path = Path(entry).expanduser().resolve(strict=True)
            elif isinstance(entry, dict):
                dev_id = str(entry.get("developer_id") or f"dev-{len(grants) + 1}").strip()
                raw_ws = entry.get("workspace")
                ws_path = (
                    Path(str(raw_ws)).expanduser().resolve(strict=True)
                    if raw_ws
                    else default_workspace
                )
            else:
                raise ValueError(
                    "Each entry in MCP_AUTH_TOKENS_JSON must be a workspace path string or object."
                )
            if not ws_path.is_dir():
                raise ValueError(f"Configured workspace for {dev_id} is not a directory.")
            grants.append(
                DeveloperGrant(developer_id=dev_id, workspace=ws_path, token=clean_token)
            )
            seen_tokens.add(clean_token)

    return tuple(grants)


def load_config(
    *,
    env: Mapping[str, str] | None = None,
    workspace_override: Path | None = None,
    transport_override: str | None = None,
    host_override: str | None = None,
    port_override: int | None = None,
    endpoint_override: str | None = None,
) -> ServerConfig:
    """Build validated ServerConfig from environment variables and optional CLI overrides."""
    merged_env: dict[str, str] = dict(os.environ if env is None else env)

    # Optional developer-only env file (never auto-loaded from target workspaces).
    env_file = merged_env.get("MCP_ENV_FILE", "").strip()
    if env_file:
        for key, value in _load_dotenv_file(Path(env_file).expanduser()).items():
            merged_env.setdefault(key, value)

    raw_transport = (
        transport_override or merged_env.get("MCP_TRANSPORT") or "stdio"
    ).strip().lower()
    if raw_transport in {"http", "streamable_http"}:
        raw_transport = "streamable-http"
    if raw_transport not in {"stdio", "streamable-http"}:
        raise ValueError("MCP_TRANSPORT must be 'stdio' or 'streamable-http'.")
    transport: TransportMode = raw_transport  # type: ignore[assignment]

    raw_workspace = (
        workspace_override
        if workspace_override is not None
        else Path(merged_env.get("MCP_WORKSPACE") or Path.cwd())
    )
    workspace = raw_workspace.expanduser().resolve(strict=True)
    if not workspace.is_dir():
        raise ValueError("Workspace root must be a directory.")

    host = (host_override or merged_env.get("MCP_HOST") or "127.0.0.1").strip()
    port = (
        port_override
        if port_override is not None
        else _parse_int(
            merged_env.get("MCP_PORT"),
            default=8765,
            minimum=1,
            maximum=65535,
            name="MCP_PORT",
        )
    )
    endpoint = (endpoint_override or merged_env.get("MCP_ENDPOINT") or "/mcp").strip()
    if not endpoint.startswith("/"):
        endpoint = f"/{endpoint}"

    allowed_hosts_raw = merged_env.get("MCP_ALLOWED_HOSTS", "").strip()
    allowed_hosts = tuple(
        item.strip() for item in allowed_hosts_raw.split(",") if item.strip()
    )

    rate_limit = _parse_int(
        merged_env.get("MCP_RATE_LIMIT_PER_MINUTE"),
        default=60,
        minimum=1,
        maximum=10_000,
        name="MCP_RATE_LIMIT_PER_MINUTE",
    )

    auth_grants = _parse_auth_grants(merged_env, workspace)

    # Optional AI analysis configuration
    raw_provider = (merged_env.get("AI_PROVIDER") or "openai").strip().lower()
    if raw_provider not in DEFAULT_MODELS:
        raise ValueError(
            f"AI_PROVIDER must be one of: {', '.join(sorted(DEFAULT_MODELS))}."
        )
    provider: AIProvider = raw_provider  # type: ignore[assignment]
    model = (merged_env.get("AI_MODEL") or DEFAULT_MODELS[provider]).strip()
    base_url = merged_env.get("AI_API_BASE_URL", "").strip()

    api_key = merged_env.get("AI_API_KEY", "").strip()
    if not api_key and _parse_bool(merged_env.get("AI_API_KEY_KEYRING"), default=False):
        api_key = _read_keyring_secret(KEYRING_SERVICE_NAME, KEYRING_AI_KEY_ACCOUNT)

    # Enabled defaults to True only when an API key is configured and not explicitly disabled.
    ai_enabled = _parse_bool(
        merged_env.get("AI_ANALYSIS_ENABLED"),
        default=bool(api_key),
    )

    max_input_tokens = _parse_int(
        merged_env.get("AI_MAX_INPUT_TOKENS"),
        default=3_000,
        minimum=256,
        maximum=HARD_MAX_INPUT_TOKENS,
        name="AI_MAX_INPUT_TOKENS",
    )
    max_output_tokens = _parse_int(
        merged_env.get("AI_MAX_OUTPUT_TOKENS"),
        default=700,
        minimum=64,
        maximum=HARD_MAX_OUTPUT_TOKENS,
        name="AI_MAX_OUTPUT_TOKENS",
    )
    max_context_files = _parse_int(
        merged_env.get("AI_MAX_CONTEXT_FILES"),
        default=5,
        minimum=1,
        maximum=15,
        name="AI_MAX_CONTEXT_FILES",
    )
    max_snippets = _parse_int(
        merged_env.get("AI_MAX_SNIPPETS"),
        default=6,
        minimum=1,
        maximum=8,
        name="AI_MAX_SNIPPETS",
    )
    cache_ttl = _parse_int(
        merged_env.get("AI_CACHE_TTL_SECONDS"),
        default=300,
        minimum=0,
        maximum=3_600,
        name="AI_CACHE_TTL_SECONDS",
    )

    ai_config = AIConfig(
        enabled=ai_enabled,
        provider=provider,
        model=model,
        api_key=api_key,
        base_url=base_url,
        max_input_tokens=max_input_tokens,
        max_output_tokens=max_output_tokens,
        max_context_files=max_context_files,
        max_snippets=max_snippets,
        cache_ttl_seconds=cache_ttl,
    )

    return ServerConfig(
        transport=transport,
        workspace=workspace,
        host=host,
        port=port,
        endpoint=endpoint,
        auth_grants=auth_grants,
        allowed_hosts=allowed_hosts,
        rate_limit_per_minute=rate_limit,
        ai=ai_config,
    )


class SecretRedactingFilter(logging.Filter):
    """Logging filter that strips configured tokens and API keys from log records."""

    def __init__(self, secrets: tuple[str, ...]) -> None:
        super().__init__()
        self._secrets = tuple(s for s in secrets if s)

    def filter(self, record: logging.LogRecord) -> bool:
        if not self._secrets:
            return True
        message = record.getMessage()
        changed = False
        for secret in self._secrets:
            if secret in message:
                message = message.replace(secret, "[REDACTED]")
                changed = True
        if changed:
            record.msg = message
            record.args = ()
        return True


def configure_logging(config: ServerConfig) -> None:
    """Configure stderr logging with secret redaction so stdio MCP frames stay clean."""
    root_logger = logging.getLogger()
    if not root_logger.handlers:
        logging.basicConfig(level=logging.INFO)
    redactor = SecretRedactingFilter(config.secret_values())
    for handler in root_logger.handlers:
        handler.addFilter(redactor)
