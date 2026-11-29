"""Authentication, session, department, notification, and role-aware dashboard routes."""

from __future__ import annotations

from typing import Any

from fastapi import APIRouter, Depends, HTTPException, Request, status
from pydantic import BaseModel, Field

from app.database import ERPDatabase, row_to_dict, rows_to_list
from app.security import (
    create_session_token,
    get_current_user,
    revoke_session_token,
    verify_password,
)

router = APIRouter(prefix="/api", tags=["auth-and-dashboard"])


class LoginRequest(BaseModel):
    identifier: str = Field(..., min_length=1, max_length=160)
    password: str = Field(..., min_length=1, max_length=200)


@router.get("/health")
def health_check() -> dict[str, str]:
    return {"status": "ok", "service": "campusdesk-erp-backend", "version": "1.0.0"}


@router.post("/auth/login")
def login(payload: LoginRequest, request: Request) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    settings = request.app.state.settings
    ident = payload.identifier.strip().lower()

    with db.transaction() as conn:
        row = conn.execute(
            """
            SELECT u.*, d.name AS department_name, d.code AS department_code
            FROM users u
            LEFT JOIN departments d ON d.id = u.department_id
            WHERE lower(u.username) = ? OR lower(u.email) = ?
            """,
            (ident, ident),
        ).fetchone()

    if row is None or not verify_password(payload.password, row["password_hash"]):
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="Invalid username/email or password.",
        )

    if not row["is_active"]:
        raise HTTPException(
            status_code=status.HTTP_403_FORBIDDEN,
            detail="This account has been deactivated. Contact the HOD office.",
        )

    token = create_session_token(
        db=db,
        user_id=row["id"],
        secret_key=settings.secret_key,
        ttl_hours=settings.token_ttl_hours,
    )

    user_data = {
        "id": row["id"],
        "username": row["username"],
        "email": row["email"],
        "role": row["role"],
        "full_name": row["full_name"],
        "department_id": row["department_id"],
        "department_name": row["department_name"],
        "department_code": row["department_code"],
        "is_active": bool(row["is_active"]),
    }
    return {"access_token": token, "token_type": "bearer", "user": user_data}


@router.post("/auth/logout")
def logout(request: Request, current_user: dict[str, Any] = Depends(get_current_user)) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    settings = request.app.state.settings
    raw_token = current_user.get("_raw_token")
    if raw_token:
        revoke_session_token(db, raw_token, settings.secret_key)
    return {"logged_out": True}


@router.get("/auth/me")
def get_me(current_user: dict[str, Any] = Depends(get_current_user)) -> dict[str, Any]:
    clean = {k: v for k, v in current_user.items() if not k.startswith("_")}
    clean["is_active"] = bool(clean.get("is_active", True))
    return {"user": clean}


@router.get("/departments")
def list_departments(
    request: Request,
    current_user: dict[str, Any] = Depends(get_current_user),
) -> list[dict[str, Any]]:
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        rows = conn.execute("SELECT id, code, name FROM departments ORDER BY name").fetchall()
    return rows_to_list(rows)


@router.get("/notifications")
def get_notifications(
    request: Request,
    current_user: dict[str, Any] = Depends(get_current_user),
) -> list[dict[str, Any]]:
    """Return role-appropriate actionable notifications derived from live database state."""
    db: ERPDatabase = request.app.state.db
    role = current_user["role"]
    uid = current_user["id"]
    items: list[dict[str, Any]] = []

    with db.transaction() as conn:
        if role == "hod":
            pending_stu = conn.execute(
                "SELECT COUNT(*) AS c FROM student_profiles WHERE status = 'Submitted'"
            ).fetchone()["c"]
            pending_prof = conn.execute(
                "SELECT COUNT(*) AS c FROM professor_profiles WHERE status = 'Submitted'"
            ).fetchone()["c"]
            if pending_stu + pending_prof > 0:
                items.append(
                    {
                        "id": "pending-profiles",
                        "severity": "warning",
                        "title": f"{pending_stu + pending_prof} profile approval(s) awaiting review",
                        "detail": f"{pending_stu} student, {pending_prof} professor profile(s) submitted.",
                        "route": "/approvals",
                    }
                )
            unpaid = conn.execute(
                "SELECT COUNT(*) AS c FROM fee_assignments WHERE status != 'Paid'"
            ).fetchone()["c"]
            if unpaid > 0:
                items.append(
                    {
                        "id": "outstanding-fees",
                        "severity": "info",
                        "title": f"{unpaid} active fee assignment(s) pending settlement",
                        "detail": "Review fee collection status in Fee Management.",
                        "route": "/fees",
                    }
                )
        elif role == "professor":
            prof_p = conn.execute(
                "SELECT status, rejection_reason FROM professor_profiles WHERE user_id = ?",
                (uid,),
            ).fetchone()
            if prof_p and prof_p["status"] == "Rejected":
                items.append(
                    {
                        "id": "profile-rejected",
                        "severity": "danger",
                        "title": "Your profile was returned for revision",
                        "detail": prof_p["rejection_reason"] or "Review feedback and resubmit.",
                        "route": "/profile",
                    }
                )
            ungraded = conn.execute(
                """
                SELECT COUNT(*) AS c
                FROM activity_submissions s
                JOIN course_activities a ON a.id = s.activity_id
                JOIN courses c ON c.id = a.course_id
                WHERE c.professor_id = ? AND s.status = 'Submitted'
                """,
                (uid,),
            ).fetchone()["c"]
            if ungraded > 0:
                items.append(
                    {
                        "id": "ungraded-activities",
                        "severity": "warning",
                        "title": f"{ungraded} student activity submission(s) awaiting grading",
                        "detail": "Open Courses to review and provide marks.",
                        "route": "/courses",
                    }
                )
            unscored_exams = conn.execute(
                """
                SELECT COUNT(*) AS c
                FROM exam_attempts ea
                JOIN examinations e ON e.id = ea.exam_id
                WHERE e.created_by = ? AND ea.status = 'Submitted'
                """,
                (uid,),
            ).fetchone()["c"]
            if unscored_exams > 0:
                items.append(
                    {
                        "id": "unscored-exams",
                        "severity": "info",
                        "title": f"{unscored_exams} submitted exam attempt(s) ready for evaluation",
                        "detail": "Review short answers and publish results.",
                        "route": "/exams",
                    }
                )
        elif role == "student":
            stu_p = conn.execute(
                "SELECT status, rejection_reason FROM student_profiles WHERE user_id = ?",
                (uid,),
            ).fetchone()
            if stu_p and stu_p["status"] == "Rejected":
                items.append(
                    {
                        "id": "student-profile-rejected",
                        "severity": "danger",
                        "title": "Profile returned by HOD office",
                        "detail": stu_p["rejection_reason"] or "Update your profile and resubmit.",
                        "route": "/profile",
                    }
                )
            pending_fees = conn.execute(
                "SELECT COUNT(*) AS c, COALESCE(SUM(amount - paid_amount), 0) AS bal FROM fee_assignments WHERE student_id = ? AND status != 'Paid'",
                (uid,),
            ).fetchone()
            if pending_fees["c"] > 0:
                items.append(
                    {
                        "id": "student-pending-fees",
                        "severity": "warning",
                        "title": f"{pending_fees['c']} pending fee item(s) (${pending_fees['bal']:.2f} due)",
                        "detail": "Proceed to Fee Information to pay via the demo gateway.",
                        "route": "/fees",
                    }
                )
            open_exams = conn.execute(
                """
                SELECT COUNT(*) AS c
                FROM exam_assignments ea
                JOIN examinations e ON e.id = ea.exam_id
                LEFT JOIN exam_attempts att ON att.exam_id = e.id AND att.student_id = ea.student_id
                WHERE ea.student_id = ? AND e.is_published = 1 AND (att.id IS NULL OR att.status = 'InProgress')
                """,
                (uid,),
            ).fetchone()["c"]
            if open_exams > 0:
                items.append(
                    {
                        "id": "student-open-exams",
                        "severity": "info",
                        "title": f"{open_exams} assigned online examination(s) available",
                        "detail": "Visit Online Exams to view instructions and start.",
                        "route": "/exams",
                    }
                )

    return items


@router.get("/dashboard/summary")
def dashboard_summary(
    request: Request,
    current_user: dict[str, Any] = Depends(get_current_user),
) -> dict[str, Any]:
    """Database-driven summary tailored to the authenticated user's role."""
    db: ERPDatabase = request.app.state.db
    role = current_user["role"]
    uid = current_user["id"]

    with db.transaction() as conn:
        if role == "hod":
            total_students = conn.execute("SELECT COUNT(*) AS c FROM users WHERE role = 'student'").fetchone()["c"]
            total_professors = conn.execute("SELECT COUNT(*) AS c FROM users WHERE role = 'professor'").fetchone()["c"]
            total_courses = conn.execute("SELECT COUNT(*) AS c FROM courses").fetchone()["c"]
            pending_approvals = (
                conn.execute("SELECT COUNT(*) AS c FROM student_profiles WHERE status = 'Submitted'").fetchone()["c"]
                + conn.execute("SELECT COUNT(*) AS c FROM professor_profiles WHERE status = 'Submitted'").fetchone()["c"]
            )
            total_registrations = conn.execute("SELECT COUNT(*) AS c FROM course_registrations").fetchone()["c"]
            exam_attempts = conn.execute("SELECT COUNT(*) AS c FROM exam_attempts").fetchone()["c"]
            active_exams = conn.execute("SELECT COUNT(*) AS c FROM examinations WHERE is_published = 1").fetchone()["c"]
            fee_row = conn.execute(
                "SELECT COALESCE(SUM(amount), 0) AS total_assigned, COALESCE(SUM(paid_amount), 0) AS total_collected FROM fee_assignments"
            ).fetchone()
            return {
                "role": "hod",
                "metrics": {
                    "total_students": total_students,
                    "total_professors": total_professors,
                    "total_courses": total_courses,
                    "pending_profile_approvals": pending_approvals,
                    "course_registrations": total_registrations,
                    "published_exams": active_exams,
                    "exam_attempts": exam_attempts,
                    "total_fees_assigned": round(fee_row["total_assigned"], 2),
                    "total_fees_collected": round(fee_row["total_collected"], 2),
                    "outstanding_fees": round(fee_row["total_assigned"] - fee_row["total_collected"], 2),
                },
            }

        if role == "professor":
            my_courses = conn.execute("SELECT COUNT(*) AS c FROM courses WHERE professor_id = ?", (uid,)).fetchone()["c"]
            my_students = conn.execute(
                """
                SELECT COUNT(DISTINCT cr.student_id) AS c
                FROM course_registrations cr
                JOIN courses c ON c.id = cr.course_id
                WHERE c.professor_id = ?
                """,
                (uid,),
            ).fetchone()["c"]
            pending_grading = conn.execute(
                """
                SELECT COUNT(*) AS c
                FROM activity_submissions s
                JOIN course_activities a ON a.id = s.activity_id
                JOIN courses c ON c.id = a.course_id
                WHERE c.professor_id = ? AND s.status = 'Submitted'
                """,
                (uid,),
            ).fetchone()["c"]
            my_exams = conn.execute("SELECT COUNT(*) AS c FROM examinations WHERE created_by = ?", (uid,)).fetchone()["c"]
            prof_profile = row_to_dict(
                conn.execute("SELECT status, designation, professor_code FROM professor_profiles WHERE user_id = ?", (uid,)).fetchone()
            )
            return {
                "role": "professor",
                "profile_status": prof_profile["status"] if prof_profile else "Draft",
                "metrics": {
                    "assigned_courses": my_courses,
                    "enrolled_students": my_students,
                    "pending_activity_reviews": pending_grading,
                    "managed_exams": my_exams,
                },
            }

        # Student dashboard metrics
        stu_profile = row_to_dict(
            conn.execute("SELECT status, program, academic_year, student_code FROM student_profiles WHERE user_id = ?", (uid,)).fetchone()
        )
        registered_courses = conn.execute("SELECT COUNT(*) AS c FROM course_registrations WHERE student_id = ?", (uid,)).fetchone()["c"]
        completed_activities = conn.execute("SELECT COUNT(*) AS c FROM activity_submissions WHERE student_id = ?", (uid,)).fetchone()["c"]
        assigned_exams = conn.execute(
            "SELECT COUNT(*) AS c FROM exam_assignments ea JOIN examinations e ON e.id = ea.exam_id WHERE ea.student_id = ? AND e.is_published = 1",
            (uid,),
        ).fetchone()["c"]
        fee_row = conn.execute(
            "SELECT COALESCE(SUM(amount), 0) AS total_assigned, COALESCE(SUM(paid_amount), 0) AS total_paid FROM fee_assignments WHERE student_id = ?",
            (uid,),
        ).fetchone()
        return {
            "role": "student",
            "profile_status": stu_profile["status"] if stu_profile else "Draft",
            "metrics": {
                "registered_courses": registered_courses,
                "completed_activities": completed_activities,
                "assigned_exams": assigned_exams,
                "outstanding_balance": round(fee_row["total_assigned"] - fee_row["total_paid"], 2),
            },
        }
