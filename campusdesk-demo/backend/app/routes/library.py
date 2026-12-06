"""Library PDF management (upload, view, download, edit metadata, delete) with strict RBAC."""

from __future__ import annotations

import uuid
from pathlib import Path
from typing import Any

from fastapi import APIRouter, Depends, File, Form, HTTPException, Query, Request, UploadFile, status
from fastapi.responses import FileResponse
from pydantic import BaseModel, Field

from app.database import ERPDatabase, row_to_dict, rows_to_list
from app.security import get_current_user, require_roles

router = APIRouter(prefix="/api/library", tags=["library"])


class LibraryUpdateRequest(BaseModel):
    title: str | None = Field(default=None, min_length=2, max_length=200)
    description: str | None = Field(default=None, max_length=2000)
    subject: str | None = Field(default=None, max_length=120)


@router.get("")
def list_books(
    request: Request,
    subject: str | None = Query(default=None),
    search: str | None = Query(default=None),
    current_user: dict[str, Any] = Depends(get_current_user),
) -> list[dict[str, Any]]:
    db: ERPDatabase = request.app.state.db
    clauses: list[str] = []
    params: list[Any] = []
    if subject and subject.strip():
        clauses.append("lower(b.subject) = ?")
        params.append(subject.strip().lower())
    if search and search.strip():
        q = f"%{search.strip().lower()}%"
        clauses.append("(lower(b.title) LIKE ? OR lower(b.description) LIKE ? OR lower(b.subject) LIKE ?)")
        params.extend([q, q, q])

    where_sql = f"WHERE {' AND '.join(clauses)}" if clauses else ""
    with db.transaction() as conn:
        rows = conn.execute(
            f"""
            SELECT b.id, b.title, b.description, b.subject, b.department_id,
                   b.file_name, b.file_size_bytes, b.mime_type, b.uploaded_by,
                   b.created_at, b.updated_at, u.full_name AS uploaded_by_name,
                   d.name AS department_name
            FROM library_books b
            JOIN users u ON u.id = b.uploaded_by
            LEFT JOIN departments d ON d.id = b.department_id
            {where_sql}
            ORDER BY b.created_at DESC
            """,
            params,
        ).fetchall()
    return rows_to_list(rows)


@router.post("", status_code=status.HTTP_201_CREATED)
async def upload_book(
    request: Request,
    title: str = Form(...),
    description: str = Form(""),
    subject: str = Form("General"),
    file: UploadFile = File(...),
    current_user: dict[str, Any] = Depends(require_roles("hod", "professor")),
) -> dict[str, Any]:
    settings = request.app.state.settings
    db: ERPDatabase = request.app.state.db

    original_name = Path(file.filename or "document.pdf").name
    if not original_name.lower().endswith(".pdf"):
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail="Only PDF (.pdf) documents are allowed in the Academic Library.",
        )

    content = await file.read()
    max_bytes = settings.max_pdf_mb * 1024 * 1024
    if not content:
        raise HTTPException(status_code=status.HTTP_400_BAD_REQUEST, detail="Uploaded PDF file is empty.")
    if len(content) > max_bytes:
        raise HTTPException(
            status_code=status.HTTP_413_REQUEST_ENTITY_TOO_LARGE,
            detail=f"PDF file exceeds maximum size of {settings.max_pdf_mb} MB.",
        )
    if not content.startswith(b"%PDF-"):
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail="Invalid PDF file content. File signature must begin with %PDF-.",
        )

    settings.uploads_dir.mkdir(parents=True, exist_ok=True)
    stored_filename = f"{uuid.uuid4().hex}.pdf"
    stored_path = (settings.uploads_dir / stored_filename).resolve()
    stored_path.write_bytes(content)

    with db.transaction() as conn:
        cur = conn.execute(
            """
            INSERT INTO library_books
                (title, description, subject, department_id, file_name, stored_path, file_size_bytes, mime_type, uploaded_by)
            VALUES (?, ?, ?, ?, ?, ?, ?, 'application/pdf', ?)
            """,
            (
                title.strip(),
                description.strip(),
                subject.strip() or "General",
                current_user.get("department_id"),
                original_name,
                stored_filename,
                len(content),
                current_user["id"],
            ),
        )
        row = conn.execute(
            """
            SELECT b.id, b.title, b.description, b.subject, b.department_id,
                   b.file_name, b.file_size_bytes, b.mime_type, b.uploaded_by,
                   b.created_at, u.full_name AS uploaded_by_name
            FROM library_books b
            JOIN users u ON u.id = b.uploaded_by
            WHERE b.id = ?
            """,
            (cur.lastrowid,),
        ).fetchone()
    return row_to_dict(row) or {}


@router.put("/{book_id}")
def update_book(
    book_id: int,
    payload: LibraryUpdateRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod", "professor")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        existing = conn.execute("SELECT * FROM library_books WHERE id = ?", (book_id,)).fetchone()
        if existing is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Library material not found.")
        if current_user["role"] == "professor" and existing["uploaded_by"] != current_user["id"]:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="You can only edit materials you uploaded.")

        conn.execute(
            """
            UPDATE library_books
            SET title = COALESCE(?, title),
                description = COALESCE(?, description),
                subject = COALESCE(?, subject),
                updated_at = datetime('now')
            WHERE id = ?
            """,
            (payload.title, payload.description, payload.subject, book_id),
        )
        updated = conn.execute(
            "SELECT id, title, description, subject, file_name, file_size_bytes, uploaded_by, created_at, updated_at FROM library_books WHERE id = ?",
            (book_id,),
        ).fetchone()
    return row_to_dict(updated) or {}


@router.delete("/{book_id}")
def delete_book(
    book_id: int,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod", "professor")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    settings = request.app.state.settings
    with db.transaction() as conn:
        existing = conn.execute("SELECT * FROM library_books WHERE id = ?", (book_id,)).fetchone()
        if existing is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Library material not found.")
        if current_user["role"] == "professor" and existing["uploaded_by"] != current_user["id"]:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="You can only delete materials you uploaded.")
        conn.execute("DELETE FROM library_books WHERE id = ?", (book_id,))

    file_path = (settings.uploads_dir / existing["stored_path"]).resolve()
    if file_path.is_file() and str(file_path).startswith(str(settings.uploads_dir.resolve())):
        file_path.unlink(missing_ok=True)
    return {"deleted": True, "id": book_id}


@router.get("/{book_id}/file")
def serve_book_pdf(
    book_id: int,
    request: Request,
    download: bool = Query(default=False),
    current_user: dict[str, Any] = Depends(get_current_user),
) -> FileResponse:
    db: ERPDatabase = request.app.state.db
    settings = request.app.state.settings
    with db.transaction() as conn:
        existing = conn.execute("SELECT * FROM library_books WHERE id = ?", (book_id,)).fetchone()
    if existing is None:
        raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Library material not found.")

    file_path = (settings.uploads_dir / existing["stored_path"]).resolve()
    if not file_path.is_file():
        raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Stored PDF file is missing on server.")

    disposition = "attachment" if download else "inline"
    return FileResponse(
        path=str(file_path),
        media_type="application/pdf",
        headers={"Content-Disposition": f'{disposition}; filename="{existing["file_name"]}"'},
    )
