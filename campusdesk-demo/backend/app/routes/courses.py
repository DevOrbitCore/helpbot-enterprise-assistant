"""Course CRUD, student registration, Q&A activities, submissions, and grading routes."""

from __future__ import annotations

import json
import sqlite3
from typing import Any

from fastapi import APIRouter, Depends, HTTPException, Request, status
from pydantic import BaseModel, Field

from app.database import ERPDatabase, row_to_dict, rows_to_list
from app.security import get_current_user, require_roles

router = APIRouter(prefix="/api/courses", tags=["courses"])


class CourseCreateRequest(BaseModel):
    code: str = Field(..., min_length=2, max_length=32)
    name: str = Field(..., min_length=3, max_length=160)
    description: str = Field(default="", max_length=2000)
    department_id: int | None = None
    professor_id: int | None = None
    academic_year: str = Field(default="2026-2027", max_length=40)
    duration: str = Field(default="16 Weeks", max_length=60)
    learning_material: str = Field(default="", max_length=4000)
    status: str = Field(default="Published", regex="^(Draft|Published|Archived)$")


class CourseUpdateRequest(BaseModel):
    name: str | None = Field(default=None, min_length=3, max_length=160)
    description: str | None = Field(default=None, max_length=2000)
    department_id: int | None = None
    professor_id: int | None = None
    academic_year: str | None = Field(default=None, max_length=40)
    duration: str | None = Field(default=None, max_length=60)
    learning_material: str | None = Field(default=None, max_length=4000)
    status: str | None = Field(default=None, regex="^(Draft|Published|Archived)$")


class ActivityCreateRequest(BaseModel):
    title: str = Field(..., min_length=3, max_length=160)
    instructions: str = Field(default="", max_length=2000)
    questions: list[str] = Field(..., min_items=1)
    max_marks: float = Field(default=10.0, gt=0)
    deadline: str = Field(default="", max_length=60)
    is_published: bool = True


class ActivitySubmissionRequest(BaseModel):
    answers: list[str] = Field(..., min_items=1)


class SubmissionGradeRequest(BaseModel):
    marks_awarded: float = Field(..., ge=0)
    feedback: str = Field(default="", max_length=1000)


def _recalculate_student_progress(conn: Any, course_id: int, student_id: int) -> int:
    total_pub = conn.execute(
        "SELECT COUNT(*) AS c FROM course_activities WHERE course_id = ? AND is_published = 1",
        (course_id,),
    ).fetchone()["c"]
    if total_pub == 0:
        progress = 0
    else:
        submitted = conn.execute(
            """
            SELECT COUNT(*) AS c
            FROM activity_submissions s
            JOIN course_activities a ON a.id = s.activity_id
            WHERE a.course_id = ? AND a.is_published = 1 AND s.student_id = ?
            """,
            (course_id, student_id),
        ).fetchone()["c"]
        progress = min(100, int(round((submitted / total_pub) * 100)))

    new_status = "Completed" if (total_pub > 0 and progress >= 100) else "Registered"
    conn.execute(
        """
        UPDATE course_registrations
        SET progress_percent = ?,
            status = ?,
            completed_at = CASE WHEN ? = 'Completed' THEN COALESCE(completed_at, datetime('now')) ELSE NULL END
        WHERE course_id = ? AND student_id = ?
        """,
        (progress, new_status, new_status, course_id, student_id),
    )
    return progress


@router.get("")
def list_courses(
    request: Request,
    current_user: dict[str, Any] = Depends(get_current_user),
) -> list[dict[str, Any]]:
    db: ERPDatabase = request.app.state.db
    role = current_user["role"]
    uid = current_user["id"]

    with db.transaction() as conn:
        if role == "student":
            rows = conn.execute(
                """
                SELECT c.*, u.full_name AS professor_name, d.name AS department_name,
                       cr.id AS registration_id, cr.status AS registration_status,
                       COALESCE(cr.progress_percent, 0) AS progress_percent,
                       (SELECT COUNT(*) FROM course_activities a WHERE a.course_id = c.id AND a.is_published = 1) AS activity_count
                FROM courses c
                JOIN users u ON u.id = c.professor_id
                LEFT JOIN departments d ON d.id = c.department_id
                LEFT JOIN course_registrations cr ON cr.course_id = c.id AND cr.student_id = ?
                WHERE c.status = 'Published' OR cr.id IS NOT NULL
                ORDER BY c.code
                """,
                (uid,),
            ).fetchall()
            items = rows_to_list(rows)
            for item in items:
                item["is_registered"] = item["registration_id"] is not None
            return items

        if role == "professor":
            rows = conn.execute(
                """
                SELECT c.*, u.full_name AS professor_name, d.name AS department_name,
                       (SELECT COUNT(*) FROM course_registrations cr WHERE cr.course_id = c.id) AS enrolled_count,
                       (SELECT COUNT(*) FROM course_activities a WHERE a.course_id = c.id) AS activity_count
                FROM courses c
                JOIN users u ON u.id = c.professor_id
                LEFT JOIN departments d ON d.id = c.department_id
                WHERE c.professor_id = ?
                ORDER BY c.created_at DESC
                """,
                (uid,),
            ).fetchall()
            return rows_to_list(rows)

        # HOD sees all courses
        rows = conn.execute(
            """
            SELECT c.*, u.full_name AS professor_name, d.name AS department_name,
                   (SELECT COUNT(*) FROM course_registrations cr WHERE cr.course_id = c.id) AS enrolled_count,
                   (SELECT COUNT(*) FROM course_activities a WHERE a.course_id = c.id) AS activity_count
            FROM courses c
            JOIN users u ON u.id = c.professor_id
            LEFT JOIN departments d ON d.id = c.department_id
            ORDER BY c.created_at DESC
            """
        ).fetchall()
        return rows_to_list(rows)


@router.post("", status_code=status.HTTP_201_CREATED)
def create_course(
    payload: CourseCreateRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod", "professor")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    professor_id = current_user["id"] if current_user["role"] == "professor" else (payload.professor_id or current_user["id"])
    dept_id = payload.department_id if payload.department_id is not None else current_user.get("department_id")

    try:
        with db.transaction() as conn:
            cur = conn.execute(
                """
                INSERT INTO courses (code, name, description, department_id, professor_id, academic_year, duration, learning_material, status)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)
                """,
                (
                    payload.code.strip().upper(),
                    payload.name.strip(),
                    payload.description.strip(),
                    dept_id,
                    professor_id,
                    payload.academic_year.strip(),
                    payload.duration.strip(),
                    payload.learning_material.strip(),
                    payload.status,
                ),
            )
            row = conn.execute(
                """
                SELECT c.*, u.full_name AS professor_name, d.name AS department_name
                FROM courses c
                JOIN users u ON u.id = c.professor_id
                LEFT JOIN departments d ON d.id = c.department_id
                WHERE c.id = ?
                """,
                (cur.lastrowid,),
            ).fetchone()
    except sqlite3.IntegrityError as exc:
        raise HTTPException(status_code=status.HTTP_409_CONFLICT, detail="Course code already exists.") from exc
    return row_to_dict(row) or {}


@router.get("/{course_id}")
def get_course_detail(
    course_id: int,
    request: Request,
    current_user: dict[str, Any] = Depends(get_current_user),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    role = current_user["role"]
    uid = current_user["id"]

    with db.transaction() as conn:
        course = row_to_dict(
            conn.execute(
                """
                SELECT c.*, u.full_name AS professor_name, d.name AS department_name
                FROM courses c
                JOIN users u ON u.id = c.professor_id
                LEFT JOIN departments d ON d.id = c.department_id
                WHERE c.id = ?
                """,
                (course_id,),
            ).fetchone()
        )
        if course is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Course not found.")

        if role == "professor" and course["professor_id"] != uid:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="You can only manage your assigned courses.")

        if role == "student":
            reg = row_to_dict(
                conn.execute(
                    "SELECT * FROM course_registrations WHERE course_id = ? AND student_id = ?",
                    (course_id, uid),
                ).fetchone()
            )
            course["is_registered"] = reg is not None
            course["registration"] = reg

            act_rows = rows_to_list(
                conn.execute(
                    "SELECT * FROM course_activities WHERE course_id = ? AND is_published = 1 ORDER BY created_at DESC",
                    (course_id,),
                ).fetchall()
            )
            for act in act_rows:
                act["questions"] = json.loads(act.pop("questions_json", "[]"))
                act["is_published"] = bool(act["is_published"])
                sub = row_to_dict(
                    conn.execute(
                        "SELECT * FROM activity_submissions WHERE activity_id = ? AND student_id = ?",
                        (act["id"], uid),
                    ).fetchone()
                )
                if sub:
                    sub["answers"] = json.loads(sub.pop("answers_json", "[]"))
                act["my_submission"] = sub
            course["activities"] = act_rows
            return course

        # HOD / Professor detail view
        enrolled = rows_to_list(
            conn.execute(
                """
                SELECT cr.*, u.full_name AS student_name, u.email AS student_email, sp.student_code
                FROM course_registrations cr
                JOIN users u ON u.id = cr.student_id
                LEFT JOIN student_profiles sp ON sp.user_id = u.id
                WHERE cr.course_id = ?
                ORDER BY u.full_name
                """,
                (course_id,),
            ).fetchall()
        )
        act_rows = rows_to_list(
            conn.execute(
                "SELECT * FROM course_activities WHERE course_id = ? ORDER BY created_at DESC",
                (course_id,),
            ).fetchall()
        )
        for act in act_rows:
            act["questions"] = json.loads(act.pop("questions_json", "[]"))
            act["is_published"] = bool(act["is_published"])
            subs = rows_to_list(
                conn.execute(
                    """
                    SELECT s.*, u.full_name AS student_name, sp.student_code
                    FROM activity_submissions s
                    JOIN users u ON u.id = s.student_id
                    LEFT JOIN student_profiles sp ON sp.user_id = u.id
                    WHERE s.activity_id = ?
                    ORDER BY s.submitted_at DESC
                    """,
                    (act["id"],),
                ).fetchall()
            )
            for s in subs:
                s["answers"] = json.loads(s.pop("answers_json", "[]"))
            act["submissions"] = subs

        course["enrolled_students"] = enrolled
        course["activities"] = act_rows
        return course


@router.put("/{course_id}")
def update_course(
    course_id: int,
    payload: CourseUpdateRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod", "professor")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        existing = conn.execute("SELECT * FROM courses WHERE id = ?", (course_id,)).fetchone()
        if existing is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Course not found.")
        if current_user["role"] == "professor" and existing["professor_id"] != current_user["id"]:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="Cannot edit another professor's course.")

        new_prof = payload.professor_id if (current_user["role"] == "hod" and payload.professor_id is not None) else existing["professor_id"]
        conn.execute(
            """
            UPDATE courses
            SET name = COALESCE(?, name),
                description = COALESCE(?, description),
                department_id = COALESCE(?, department_id),
                professor_id = ?,
                academic_year = COALESCE(?, academic_year),
                duration = COALESCE(?, duration),
                learning_material = COALESCE(?, learning_material),
                status = COALESCE(?, status),
                updated_at = datetime('now')
            WHERE id = ?
            """,
            (
                payload.name,
                payload.description,
                payload.department_id,
                new_prof,
                payload.academic_year,
                payload.duration,
                payload.learning_material,
                payload.status,
                course_id,
            ),
        )
        updated = conn.execute("SELECT * FROM courses WHERE id = ?", (course_id,)).fetchone()
    return row_to_dict(updated) or {}


@router.delete("/{course_id}")
def delete_course(
    course_id: int,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod", "professor")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        existing = conn.execute("SELECT * FROM courses WHERE id = ?", (course_id,)).fetchone()
        if existing is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Course not found.")
        if current_user["role"] == "professor" and existing["professor_id"] != current_user["id"]:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="Cannot delete another professor's course.")
        try:
            conn.execute("DELETE FROM courses WHERE id = ?", (course_id,))
        except sqlite3.IntegrityError as exc:
            raise HTTPException(
                status_code=status.HTTP_409_CONFLICT,
                detail="Course has linked examination attempts that must be retained for audit purposes.",
            ) from exc
    return {"deleted": True, "id": course_id}


@router.post("/{course_id}/register", status_code=status.HTTP_201_CREATED)
def register_for_course(
    course_id: int,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("student")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        course = conn.execute("SELECT id, status FROM courses WHERE id = ?", (course_id,)).fetchone()
        if course is None or course["status"] != "Published":
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Published course not found.")
        try:
            conn.execute(
                "INSERT INTO course_registrations (course_id, student_id) VALUES (?, ?)",
                (course_id, current_user["id"]),
            )
        except sqlite3.IntegrityError as exc:
            raise HTTPException(status_code=status.HTTP_409_CONFLICT, detail="You are already registered for this course.") from exc
        reg = conn.execute(
            "SELECT * FROM course_registrations WHERE course_id = ? AND student_id = ?",
            (course_id, current_user["id"]),
        ).fetchone()
    return row_to_dict(reg) or {}


@router.post("/{course_id}/activities", status_code=status.HTTP_201_CREATED)
def create_activity(
    course_id: int,
    payload: ActivityCreateRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod", "professor")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    clean_questions = [q.strip() for q in payload.questions if q.strip()]
    if not clean_questions:
        raise HTTPException(status_code=status.HTTP_400_BAD_REQUEST, detail="At least one question is required.")

    with db.transaction() as conn:
        course = conn.execute("SELECT * FROM courses WHERE id = ?", (course_id,)).fetchone()
        if course is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Course not found.")
        if current_user["role"] == "professor" and course["professor_id"] != current_user["id"]:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="Cannot add activity to another professor's course.")

        cur = conn.execute(
            """
            INSERT INTO course_activities (course_id, title, instructions, questions_json, max_marks, deadline, is_published, created_by)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?)
            """,
            (
                course_id,
                payload.title.strip(),
                payload.instructions.strip(),
                json.dumps(clean_questions),
                payload.max_marks,
                payload.deadline.strip(),
                1 if payload.is_published else 0,
                current_user["id"],
            ),
        )
        act = row_to_dict(conn.execute("SELECT * FROM course_activities WHERE id = ?", (cur.lastrowid,)).fetchone()) or {}
        act["questions"] = json.loads(act.pop("questions_json", "[]"))
        act["is_published"] = bool(act["is_published"])
    return act


@router.post("/activities/{activity_id}/submit", status_code=status.HTTP_201_CREATED)
def submit_activity(
    activity_id: int,
    payload: ActivitySubmissionRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("student")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        act = conn.execute("SELECT * FROM course_activities WHERE id = ? AND is_published = 1", (activity_id,)).fetchone()
        if act is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Published activity not found.")

        reg = conn.execute(
            "SELECT id FROM course_registrations WHERE course_id = ? AND student_id = ?",
            (act["course_id"], current_user["id"]),
        ).fetchone()
        if reg is None:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="Register for the course before submitting activities.")

        existing = conn.execute(
            "SELECT id FROM activity_submissions WHERE activity_id = ? AND student_id = ?",
            (activity_id, current_user["id"]),
        ).fetchone()
        if existing:
            conn.execute(
                """
                UPDATE activity_submissions
                SET answers_json = ?, status = 'Submitted', submitted_at = datetime('now')
                WHERE id = ?
                """,
                (json.dumps(payload.answers), existing["id"]),
            )
            sub_id = existing["id"]
        else:
            cur = conn.execute(
                """
                INSERT INTO activity_submissions (activity_id, student_id, answers_json)
                VALUES (?, ?, ?)
                """,
                (activity_id, current_user["id"], json.dumps(payload.answers)),
            )
            sub_id = cur.lastrowid

        progress = _recalculate_student_progress(conn, act["course_id"], current_user["id"])
        sub = row_to_dict(conn.execute("SELECT * FROM activity_submissions WHERE id = ?", (sub_id,)).fetchone()) or {}
        sub["answers"] = json.loads(sub.pop("answers_json", "[]"))
        sub["course_progress_percent"] = progress
    return sub


@router.post("/submissions/{submission_id}/grade")
def grade_submission(
    submission_id: int,
    payload: SubmissionGradeRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod", "professor")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        sub = conn.execute(
            """
            SELECT s.*, a.max_marks, c.professor_id
            FROM activity_submissions s
            JOIN course_activities a ON a.id = s.activity_id
            JOIN courses c ON c.id = a.course_id
            WHERE s.id = ?
            """,
            (submission_id,),
        ).fetchone()
        if sub is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Submission not found.")
        if current_user["role"] == "professor" and sub["professor_id"] != current_user["id"]:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="Cannot grade submissions outside your courses.")
        if payload.marks_awarded > sub["max_marks"]:
            raise HTTPException(
                status_code=status.HTTP_400_BAD_REQUEST,
                detail=f"Marks cannot exceed maximum marks ({sub['max_marks']}).",
            )

        conn.execute(
            """
            UPDATE activity_submissions
            SET marks_awarded = ?, feedback = ?, status = 'Graded',
                graded_at = datetime('now'), graded_by = ?
            WHERE id = ?
            """,
            (payload.marks_awarded, payload.feedback.strip(), current_user["id"], submission_id),
        )
        updated = row_to_dict(conn.execute("SELECT * FROM activity_submissions WHERE id = ?", (submission_id,)).fetchone()) or {}
        updated["answers"] = json.loads(updated.pop("answers_json", "[]"))
    return updated
