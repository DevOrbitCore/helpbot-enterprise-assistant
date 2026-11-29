"""FastAPI application factory for the CampusDesk Role-Based Academic ERP Backend."""

from __future__ import annotations

from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware

from app.config import ERPSettings, get_erp_settings
from app.database import ERPDatabase
from app.routes import auth, courses, exams, fees, library, profiles, users


def create_erp_app(settings: ERPSettings | None = None) -> FastAPI:
    resolved = settings or get_erp_settings()
    resolved.ensure_dirs()

    db = ERPDatabase(resolved.db_path, resolved.migrations_dir)
    db.run_migrations()

    app = FastAPI(
        title="CampusDesk Academic ERP Backend",
        version="1.0.0",
        description="Role-Based Academic ERP API with HOD, Professor, and Student workflows.",
    )

    app.add_middleware(
        CORSMiddleware,
        allow_origins=resolved.cors_origins,
        allow_credentials=False,
        allow_methods=["GET", "POST", "PUT", "DELETE", "OPTIONS"],
        allow_headers=["Authorization", "Content-Type"],
    )

    app.state.settings = resolved
    app.state.db = db

    app.include_router(auth.router)
    app.include_router(users.router)
    app.include_router(profiles.router)
    app.include_router(courses.router)
    app.include_router(library.router)
    app.include_router(fees.router)
    app.include_router(exams.router)

    return app


app = create_erp_app()
