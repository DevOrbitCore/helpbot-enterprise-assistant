"""Environment-driven configuration for the CampusDesk Academic ERP backend."""

from __future__ import annotations

import os
from dataclasses import dataclass
from pathlib import Path

BACKEND_ROOT = Path(__file__).resolve().parent.parent


def _load_dotenv_file(env_path: Path) -> None:
    if not env_path.is_file():
        return
    for raw_line in env_path.read_text(encoding="utf-8").splitlines():
        line = raw_line.strip()
        if not line or line.startswith("#") or "=" not in line:
            continue
        key, value = line.split("=", 1)
        key = key.strip()
        value = value.strip().strip('"').strip("'")
        if key and key not in os.environ:
            os.environ[key] = value


_load_dotenv_file(BACKEND_ROOT / ".env")


@dataclass(frozen=True)
class ERPSettings:
    env: str
    host: str
    port: int
    db_path: Path
    uploads_dir: Path
    migrations_dir: Path
    secret_key: str
    token_ttl_hours: int
    max_pdf_mb: int
    cors_origins: list[str]

    def ensure_dirs(self) -> None:
        self.db_path.parent.mkdir(parents=True, exist_ok=True)
        self.uploads_dir.mkdir(parents=True, exist_ok=True)


def get_erp_settings() -> ERPSettings:
    db_raw = os.getenv("ERP_DATABASE_PATH", "./data/campusdesk_erp.db").strip()
    db_path = Path(db_raw)
    if not db_path.is_absolute():
        db_path = (BACKEND_ROOT / db_path).resolve()

    uploads_raw = os.getenv("ERP_LIBRARY_UPLOADS_DIR", "./data/library_pdfs").strip()
    uploads_dir = Path(uploads_raw)
    if not uploads_dir.is_absolute():
        uploads_dir = (BACKEND_ROOT / uploads_dir).resolve()

    origins_raw = os.getenv(
        "ERP_CORS_ORIGINS",
        "http://127.0.0.1:5173,http://localhost:5173",
    )
    cors_origins = [o.strip() for o in origins_raw.split(",") if o.strip()]

    return ERPSettings(
        env=os.getenv("ERP_ENV", "development").strip(),
        host=os.getenv("ERP_HOST", "127.0.0.1").strip(),
        port=int(os.getenv("ERP_PORT", "8100")),
        db_path=db_path,
        uploads_dir=uploads_dir,
        migrations_dir=(BACKEND_ROOT / "migrations").resolve(),
        secret_key=os.getenv(
            "ERP_SECRET_KEY",
            "dev-only-change-me-in-production-campusdesk-erp-secret",
        ),
        token_ttl_hours=int(os.getenv("ERP_TOKEN_TTL_HOURS", "24")),
        max_pdf_mb=int(os.getenv("ERP_MAX_PDF_MB", "15")),
        cors_origins=cors_origins,
    )
