"""Development launcher for the CampusDesk Academic ERP Backend (port 8100)."""

from __future__ import annotations

import sys
from pathlib import Path

import uvicorn

BACKEND_ROOT = Path(__file__).resolve().parent.parent
if str(BACKEND_ROOT) not in sys.path:
    sys.path.insert(0, str(BACKEND_ROOT))

from app.config import get_erp_settings
from app.database import ERPDatabase
from scripts.seed_erp import seed_database


def main() -> None:
    settings = get_erp_settings()
    settings.ensure_dirs()
    db = ERPDatabase(settings.db_path, settings.migrations_dir)
    seed_database(db, settings.uploads_dir)
    uvicorn.run(
        "app.main:app",
        host=settings.host,
        port=settings.port,
        reload=False,
    )


if __name__ == "__main__":
    main()
