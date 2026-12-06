"""Student and Professor profile management and HOD approval workflow routes."""

from __future__ import annotations

from typing import Any

from fastapi import APIRouter, Depends, HTTPException, Query, Request, status
from pydantic import BaseModel, Field

from app.database import ERPDatabase, row_to_dict, rows_to_list
from app.security import get_current_user, require_roles

router = APIRouter(prefix="/api/profiles", tags=["profiles"])


class StudentProfileUpdate(BaseModel):
    full_name: str | None = Field(default=None, min_length=2, max_length=120)
    photo_url: str | None = Field(default=None, max_length=500)
    phone: str | None = Field(default=None, max_length=40)
    address: str | None = Field(default=None, max_length=300)
    program: str | None = Field(default=None, max_length=140)
    academic_year: str | None = Field(default=None, max_length=40)
    guardian_contact: str | None = Field(default=None, max_length=120)
    bio: str | None = Field(default=None, max_length=1000)


class ProfessorProfileUpdate(BaseModel):
    full_name: str | None = Field(default=None, min_length=2, max_length=120)
    photo_url: str | None = Field(default=None, max_length=500)
    phone: str | None = Field(default=None, max_length=40)
    office_location: str | None = Field(default=None, max_length=140)
    designation: str | None = Field(default=None, max_length=120)
    qualification: str | None = Field(default=None, max_length=160)
    specialization: str | None = Field(default=None, max_length=200)
    bio: str | None = Field(default=None, max_length=1000)


class ProfileDecisionRequest(BaseModel):
    reason: str = Field(default="", max_length=500)


def _fetch_own_profile(conn: Any, user: dict[str, Any]) -> dict[str, Any]:
    role = user["role"]
    uid = user["id"]
    if role == "student":
        row = conn.execute(
            """
            SELECT sp.*, u.username, u.email, u.full_name, u.role, u.department_id,
                   d.name AS department_name
            FROM student_profiles sp
            JOIN users u ON u.id = sp.user_id
            LEFT JOIN departments d ON d.id = u.department_id
            WHERE sp.user_id = ?
            """,
            (uid,),
        ).fetchone()
        if row is None:
            conn.execute(
                "INSERT INTO student_profiles (user_id, student_code, status) VALUES (?, ?, 'Draft')",
                (uid, f"STU-{uid:04d}"),
            )
            return _fetch_own_profile(conn, user)
        data = row_to_dict(row) or {}
        data["profile_type"] = "student"
        data["is_editable"] = data["status"] in ("Draft", "Rejected")
        history = rows_to_list(
            conn.execute(
                """
                SELECT h.*, u.full_name AS actor_name
                FROM profile_approval_history h
                LEFT JOIN users u ON u.id = h.actor_user_id
                WHERE h.profile_type = 'student' AND h.profile_id = ?
                ORDER BY h.created_at DESC
                """,
                (data["id"],),
            ).fetchall()
        )
        data["history"] = history
        return data

    if role == "professor":
        row = conn.execute(
            """
            SELECT pp.*, u.username, u.email, u.full_name, u.role, u.department_id,
                   d.name AS department_name
            FROM professor_profiles pp
            JOIN users u ON u.id = pp.user_id
            LEFT JOIN departments d ON d.id = u.department_id
            WHERE pp.user_id = ?
            """,
            (uid,),
        ).fetchone()
        if row is None:
            conn.execute(
                "INSERT INTO professor_profiles (user_id, professor_code, status) VALUES (?, ?, 'Draft')",
                (uid, f"PROF-{uid:04d}"),
            )
            return _fetch_own_profile(conn, user)
        data = row_to_dict(row) or {}
        data["profile_type"] = "professor"
        data["is_editable"] = data["status"] in ("Draft", "Rejected")
        courses = rows_to_list(
            conn.execute(
                "SELECT id, code, name, status FROM courses WHERE professor_id = ? ORDER BY code",
                (uid,),
            ).fetchall()
        )
        data["assigned_courses"] = courses
        history = rows_to_list(
            conn.execute(
                """
                SELECT h.*, u.full_name AS actor_name
                FROM profile_approval_history h
                LEFT JOIN users u ON u.id = h.actor_user_id
                WHERE h.profile_type = 'professor' AND h.profile_id = ?
                ORDER BY h.created_at DESC
                """,
                (data["id"],),
            ).fetchall()
        )
        data["history"] = history
        return data

    # HOD basic profile view
    return {
        "profile_type": "hod",
        "user_id": uid,
        "full_name": user["full_name"],
        "username": user["username"],
        "email": user["email"],
        "role": "hod",
        "department_name": user.get("department_name"),
        "status": "Approved",
        "is_editable": False,
        "history": [],
    }


@router.get("/me")
def get_my_profile(
    request: Request,
    current_user: dict[str, Any] = Depends(get_current_user),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        return _fetch_own_profile(conn, current_user)


@router.put("/me")
def update_my_profile(
    payload: dict[str, Any],
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("student", "professor")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    role = current_user["role"]
    uid = current_user["id"]

    with db.transaction() as conn:
        current = _fetch_own_profile(conn, current_user)
        if current["status"] not in ("Draft", "Rejected"):
            raise HTTPException(
                status_code=status.HTTP_409_CONFLICT,
                detail=f"Profile is currently '{current['status']}' and locked from editing.",
            )

        if role == "student":
            parsed = StudentProfileUpdate(**payload)
            if parsed.full_name is not None:
                conn.execute("UPDATE users SET full_name = ?, updated_at = datetime('now') WHERE id = ?", (parsed.full_name.strip(), uid))
            conn.execute(
                """
                UPDATE student_profiles
                SET photo_url = COALESCE(?, photo_url),
                    phone = COALESCE(?, phone),
                    address = COALESCE(?, address),
                    program = COALESCE(?, program),
                    academic_year = COALESCE(?, academic_year),
                    guardian_contact = COALESCE(?, guardian_contact),
                    bio = COALESCE(?, bio),
                    updated_at = datetime('now')
                WHERE user_id = ?
                """,
                (
                    parsed.photo_url,
                    parsed.phone,
                    parsed.address,
                    parsed.program,
                    parsed.academic_year,
                    parsed.guardian_contact,
                    parsed.bio,
                    uid,
                ),
            )
        else:
            parsed_p = ProfessorProfileUpdate(**payload)
            if parsed_p.full_name is not None:
                conn.execute("UPDATE users SET full_name = ?, updated_at = datetime('now') WHERE id = ?", (parsed_p.full_name.strip(), uid))
            conn.execute(
                """
                UPDATE professor_profiles
                SET photo_url = COALESCE(?, photo_url),
                    phone = COALESCE(?, phone),
                    office_location = COALESCE(?, office_location),
                    designation = COALESCE(?, designation),
                    qualification = COALESCE(?, qualification),
                    specialization = COALESCE(?, specialization),
                    bio = COALESCE(?, bio),
                    updated_at = datetime('now')
                WHERE user_id = ?
                """,
                (
                    parsed_p.photo_url,
                    parsed_p.phone,
                    parsed_p.office_location,
                    parsed_p.designation,
                    parsed_p.qualification,
                    parsed_p.specialization,
                    parsed_p.bio,
                    uid,
                ),
            )
        return _fetch_own_profile(conn, current_user)


@router.post("/me/submit")
def submit_my_profile(
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("student", "professor")),
) -> dict[str, Any]:
    """Submit profile to the HOD office, transitioning Draft/Rejected -> Submitted (locked)."""
    db: ERPDatabase = request.app.state.db
    role = current_user["role"]
    table = "student_profiles" if role == "student" else "professor_profiles"

    with db.transaction() as conn:
        current = _fetch_own_profile(conn, current_user)
        if current["status"] not in ("Draft", "Rejected"):
            raise HTTPException(
                status_code=status.HTTP_409_CONFLICT,
                detail=f"Profile cannot be submitted from '{current['status']}' status.",
            )
        conn.execute(
            f"""
            UPDATE {table}
            SET status = 'Submitted',
                rejection_reason = '',
                submitted_at = datetime('now'),
                updated_at = datetime('now')
            WHERE id = ?
            """,
            (current["id"],),
        )
        conn.execute(
            """
            INSERT INTO profile_approval_history (profile_type, profile_id, action, actor_user_id, reason)
            VALUES (?, ?, 'Submitted', ?, 'Submitted to HOD office for verification')
            """,
            (role, current["id"], current_user["id"]),
        )
        return _fetch_own_profile(conn, current_user)


@router.get("/review")
def list_profiles_for_review(
    request: Request,
    profile_type: str | None = Query(default=None),
    status_filter: str | None = Query(default=None, alias="status"),
    current_user: dict[str, Any] = Depends(require_roles("hod")),
) -> list[dict[str, Any]]:
    """HOD: list all student and/or professor profiles for review and administration."""
    db: ERPDatabase = request.app.state.db
    results: list[dict[str, Any]] = []

    with db.transaction() as conn:
        if profile_type in (None, "", "student"):
            sql = """
                SELECT sp.*, 'student' AS profile_type, u.username, u.email, u.full_name,
                       d.name AS department_name
                FROM student_profiles sp
                JOIN users u ON u.id = sp.user_id
                LEFT JOIN departments d ON d.id = u.department_id
            """
            params: list[Any] = []
            if status_filter:
                sql += " WHERE sp.status = ?"
                params.append(status_filter)
            sql += " ORDER BY CASE sp.status WHEN 'Submitted' THEN 0 WHEN 'Rejected' THEN 1 WHEN 'Draft' THEN 2 ELSE 3 END, sp.updated_at DESC"
            results.extend(rows_to_list(conn.execute(sql, params).fetchall()))

        if profile_type in (None, "", "professor"):
            sql = """
                SELECT pp.*, 'professor' AS profile_type, u.username, u.email, u.full_name,
                       d.name AS department_name
                FROM professor_profiles pp
                JOIN users u ON u.id = pp.user_id
                LEFT JOIN departments d ON d.id = u.department_id
            """
            params_p: list[Any] = []
            if status_filter:
                sql += " WHERE pp.status = ?"
                params_p.append(status_filter)
            sql += " ORDER BY CASE pp.status WHEN 'Submitted' THEN 0 WHEN 'Rejected' THEN 1 WHEN 'Draft' THEN 2 ELSE 3 END, pp.updated_at DESC"
            results.extend(rows_to_list(conn.execute(sql, params_p).fetchall()))

    return results


def _transition_profile_by_hod(
    db: ERPDatabase,
    profile_type: str,
    profile_id: int,
    new_status: str,
    action: str,
    actor_id: int,
    reason: str = "",
) -> dict[str, Any]:
    if profile_type not in ("student", "professor"):
        raise HTTPException(status_code=status.HTTP_400_BAD_REQUEST, detail="Invalid profile type.")
    table = "student_profiles" if profile_type == "student" else "professor_profiles"

    with db.transaction() as conn:
        existing = conn.execute(f"SELECT * FROM {table} WHERE id = ?", (profile_id,)).fetchone()
        if existing is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Profile not found.")

        if action in ("Approved", "Rejected") and existing["status"] != "Submitted":
            raise HTTPException(
                status_code=status.HTTP_409_CONFLICT,
                detail="Only Submitted profiles can be approved or rejected.",
            )
        if action == "Rejected" and not reason.strip():
            raise HTTPException(
                status_code=status.HTTP_400_BAD_REQUEST,
                detail="A rejection reason is required when rejecting a profile.",
            )

        conn.execute(
            f"""
            UPDATE {table}
            SET status = ?,
                rejection_reason = ?,
                reviewed_at = datetime('now'),
                reviewed_by = ?,
                updated_at = datetime('now')
            WHERE id = ?
            """,
            (new_status, reason.strip() if action == "Rejected" else "", actor_id, profile_id),
        )
        conn.execute(
            """
            INSERT INTO profile_approval_history (profile_type, profile_id, action, actor_user_id, reason)
            VALUES (?, ?, ?, ?, ?)
            """,
            (profile_type, profile_id, action, actor_id, reason.strip()),
        )
        updated = conn.execute(f"SELECT * FROM {table} WHERE id = ?", (profile_id,)).fetchone()
        data = row_to_dict(updated) or {}
        data["profile_type"] = profile_type
        return data


@router.post("/review/{profile_type}/{profile_id}/approve")
def approve_profile(
    profile_type: str,
    profile_id: int,
    request: Request,
    payload: ProfileDecisionRequest | None = None,
    current_user: dict[str, Any] = Depends(require_roles("hod")),
) -> dict[str, Any]:
    return _transition_profile_by_hod(
        db=request.app.state.db,
        profile_type=profile_type,
        profile_id=profile_id,
        new_status="Approved",
        action="Approved",
        actor_id=current_user["id"],
        reason=(payload.reason if payload else "Approved by HOD"),
    )


@router.post("/review/{profile_type}/{profile_id}/reject")
def reject_profile(
    profile_type: str,
    profile_id: int,
    payload: ProfileDecisionRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod")),
) -> dict[str, Any]:
    return _transition_profile_by_hod(
        db=request.app.state.db,
        profile_type=profile_type,
        profile_id=profile_id,
        new_status="Rejected",
        action="Rejected",
        actor_id=current_user["id"],
        reason=payload.reason,
    )


@router.post("/review/{profile_type}/{profile_id}/reopen")
def reopen_profile(
    profile_type: str,
    profile_id: int,
    request: Request,
    payload: ProfileDecisionRequest | None = None,
    current_user: dict[str, Any] = Depends(require_roles("hod")),
) -> dict[str, Any]:
    return _transition_profile_by_hod(
        db=request.app.state.db,
        profile_type=profile_type,
        profile_id=profile_id,
        new_status="Draft",
        action="Reopened",
        actor_id=current_user["id"],
        reason=(payload.reason if payload and payload.reason.strip() else "Reopened by HOD for editing"),
    )
