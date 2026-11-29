"""HOD User Management routes (full CRUD for students and professors, status, password reset)."""

from __future__ import annotations

import sqlite3
from typing import Any

from fastapi import APIRouter, Depends, HTTPException, Query, Request, status
from pydantic import BaseModel, Field

from app.database import ERPDatabase, row_to_dict, rows_to_list
from app.security import get_current_user, hash_password, require_roles

router = APIRouter(prefix="/api/users", tags=["users"])


class UserCreateRequest(BaseModel):
    username: str = Field(..., min_length=3, max_length=64)
    email: str = Field(..., min_length=5, max_length=160)
    password: str = Field(..., min_length=8, max_length=128)
    role: str = Field(..., regex="^(hod|professor|student)$")
    full_name: str = Field(..., min_length=2, max_length=120)
    department_id: int | None = None
    is_active: bool = True
    program: str = ""
    academic_year: str = "Year 1"
    designation: str = "Assistant Professor"


class UserUpdateRequest(BaseModel):
    email: str | None = Field(default=None, min_length=5, max_length=160)
    full_name: str | None = Field(default=None, min_length=2, max_length=120)
    role: str | None = Field(default=None, regex="^(hod|professor|student)$")
    department_id: int | None = None
    is_active: bool | None = None


class PasswordResetRequest(BaseModel):
    new_password: str = Field(..., min_length=8, max_length=128)


@router.get("")
def list_users(
    request: Request,
    role: str | None = Query(default=None),
    search: str | None = Query(default=None),
    current_user: dict[str, Any] = Depends(get_current_user),
) -> list[dict[str, Any]]:
    """List users. HOD sees all users; Professor can list students for fee/exam assignment."""
    if current_user["role"] == "student":
        raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="Students cannot list user accounts.")
    if current_user["role"] == "professor" and role != "student":
        role = "student"

    db: ERPDatabase = request.app.state.db
    clauses: list[str] = []
    params: list[Any] = []

    if role:
        clauses.append("u.role = ?")
        params.append(role)
    if search and search.strip():
        q = f"%{search.strip().lower()}%"
        clauses.append("(lower(u.full_name) LIKE ? OR lower(u.username) LIKE ? OR lower(u.email) LIKE ?)")
        params.extend([q, q, q])

    where_sql = f"WHERE {' AND '.join(clauses)}" if clauses else ""
    sql = f"""
        SELECT u.id, u.username, u.email, u.role, u.full_name, u.department_id,
               u.is_active, u.created_at, u.updated_at,
               d.name AS department_name, d.code AS department_code,
               COALESCE(sp.student_code, pp.professor_code, '') AS member_code,
               COALESCE(sp.status, pp.status, 'N/A') AS profile_status
        FROM users u
        LEFT JOIN departments d ON d.id = u.department_id
        LEFT JOIN student_profiles sp ON sp.user_id = u.id
        LEFT JOIN professor_profiles pp ON pp.user_id = u.id
        {where_sql}
        ORDER BY u.role, u.full_name
    """
    with db.transaction() as conn:
        rows = conn.execute(sql, params).fetchall()
    result = rows_to_list(rows)
    for item in result:
        item["is_active"] = bool(item["is_active"])
    return result


@router.get("/{user_id}")
def get_user(
    user_id: int,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        row = conn.execute(
            """
            SELECT u.id, u.username, u.email, u.role, u.full_name, u.department_id,
                   u.is_active, u.created_at, u.updated_at,
                   d.name AS department_name
            FROM users u
            LEFT JOIN departments d ON d.id = u.department_id
            WHERE u.id = ?
            """,
            (user_id,),
        ).fetchone()
    if row is None:
        raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="User not found.")
    data = row_to_dict(row) or {}
    data["is_active"] = bool(data["is_active"])
    return data


@router.post("", status_code=status.HTTP_201_CREATED)
def create_user(
    payload: UserCreateRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    pw_hash = hash_password(payload.password)

    try:
        with db.transaction() as conn:
            cur = conn.execute(
                """
                INSERT INTO users (username, email, password_hash, role, full_name, department_id, is_active)
                VALUES (?, ?, ?, ?, ?, ?, ?)
                """,
                (
                    payload.username.strip().lower(),
                    payload.email.strip().lower(),
                    pw_hash,
                    payload.role,
                    payload.full_name.strip(),
                    payload.department_id,
                    1 if payload.is_active else 0,
                ),
            )
            new_id = cur.lastrowid

            if payload.role == "student":
                conn.execute(
                    """
                    INSERT INTO student_profiles (user_id, student_code, program, academic_year, status)
                    VALUES (?, ?, ?, ?, 'Draft')
                    """,
                    (new_id, f"STU-{new_id:04d}", payload.program.strip(), payload.academic_year.strip()),
                )
            elif payload.role == "professor":
                conn.execute(
                    """
                    INSERT INTO professor_profiles (user_id, professor_code, designation, status)
                    VALUES (?, ?, ?, 'Draft')
                    """,
                    (new_id, f"PROF-{new_id:04d}", payload.designation.strip()),
                )

            created = conn.execute(
                """
                SELECT u.id, u.username, u.email, u.role, u.full_name, u.department_id,
                       u.is_active, u.created_at, d.name AS department_name
                FROM users u
                LEFT JOIN departments d ON d.id = u.department_id
                WHERE u.id = ?
                """,
                (new_id,),
            ).fetchone()
    except sqlite3.IntegrityError as exc:
        raise HTTPException(
            status_code=status.HTTP_409_CONFLICT,
            detail="A user with that username or email already exists.",
        ) from exc

    data = row_to_dict(created) or {}
    data["is_active"] = bool(data["is_active"])
    return data


@router.put("/{user_id}")
def update_user(
    user_id: int,
    payload: UserUpdateRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        existing = conn.execute("SELECT * FROM users WHERE id = ?", (user_id,)).fetchone()
        if existing is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="User not found.")

        if user_id == current_user["id"] and payload.is_active is False:
            raise HTTPException(status_code=status.HTTP_400_BAD_REQUEST, detail="You cannot deactivate your own HOD account.")

        new_email = payload.email.strip().lower() if payload.email is not None else existing["email"]
        new_name = payload.full_name.strip() if payload.full_name is not None else existing["full_name"]
        new_role = payload.role if payload.role is not None else existing["role"]
        new_dept = payload.department_id if payload.department_id is not None else existing["department_id"]
        new_active = (1 if payload.is_active else 0) if payload.is_active is not None else existing["is_active"]

        try:
            conn.execute(
                """
                UPDATE users
                SET email = ?, full_name = ?, role = ?, department_id = ?, is_active = ?, updated_at = datetime('now')
                WHERE id = ?
                """,
                (new_email, new_name, new_role, new_dept, new_active, user_id),
            )
            if new_active == 0:
                conn.execute(
                    "UPDATE user_sessions SET revoked_at = datetime('now') WHERE user_id = ? AND revoked_at IS NULL",
                    (user_id,),
                )
        except sqlite3.IntegrityError as exc:
            raise HTTPException(status_code=status.HTTP_409_CONFLICT, detail="Email is already in use.") from exc

        updated = conn.execute(
            """
            SELECT u.id, u.username, u.email, u.role, u.full_name, u.department_id,
                   u.is_active, u.updated_at, d.name AS department_name
            FROM users u
            LEFT JOIN departments d ON d.id = u.department_id
            WHERE u.id = ?
            """,
            (user_id,),
        ).fetchone()
    data = row_to_dict(updated) or {}
    data["is_active"] = bool(data["is_active"])
    return data


@router.post("/{user_id}/reset-password")
def reset_password(
    user_id: int,
    payload: PasswordResetRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    new_hash = hash_password(payload.new_password)
    with db.transaction() as conn:
        existing = conn.execute("SELECT id FROM users WHERE id = ?", (user_id,)).fetchone()
        if existing is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="User not found.")
        conn.execute(
            "UPDATE users SET password_hash = ?, updated_at = datetime('now') WHERE id = ?",
            (new_hash, user_id),
        )
        conn.execute(
            "UPDATE user_sessions SET revoked_at = datetime('now') WHERE user_id = ? AND revoked_at IS NULL",
            (user_id,),
        )
    return {"reset": True, "user_id": user_id}


@router.delete("/{user_id}")
def delete_user(
    user_id: int,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod")),
) -> dict[str, Any]:
    if user_id == current_user["id"]:
        raise HTTPException(status_code=status.HTTP_400_BAD_REQUEST, detail="You cannot delete your own HOD account.")
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        existing = conn.execute("SELECT id FROM users WHERE id = ?", (user_id,)).fetchone()
        if existing is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="User not found.")
        try:
            conn.execute("DELETE FROM users WHERE id = ?", (user_id,))
        except sqlite3.IntegrityError as exc:
            raise HTTPException(
                status_code=status.HTTP_409_CONFLICT,
                detail="This user has historical academic, payment, or examination records that must be retained for audit purposes. Deactivate the account instead.",
            ) from exc
    return {"deleted": True, "id": user_id}
