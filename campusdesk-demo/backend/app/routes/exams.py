"""Online Examination management, student attempts, auto-grading, manual evaluation, and result release."""

from __future__ import annotations

import json
import sqlite3
from datetime import datetime, timezone
from typing import Any

from fastapi import APIRouter, Depends, HTTPException, Request, status
from pydantic import BaseModel, Field

from app.database import ERPDatabase, row_to_dict, rows_to_list
from app.security import get_current_user, require_roles

router = APIRouter(prefix="/api/exams", tags=["exams"])


class ExamQuestionInput(BaseModel):
    question_type: str = Field(..., regex="^(mcq|true_false|short_answer)$")
    prompt: str = Field(..., min_length=3, max_length=2000)
    options: list[str] = Field(default_factory=list)
    correct_answer: str = Field(default="", max_length=500)
    marks: float = Field(default=1.0, gt=0)


class ExamCreateRequest(BaseModel):
    course_id: int
    title: str = Field(..., min_length=3, max_length=160)
    description: str = Field(default="", max_length=2000)
    instructions: str = Field(default="", max_length=2000)
    duration_minutes: int = Field(default=30, gt=0, le=300)
    start_at: str = Field(..., min_length=4, max_length=60)
    end_at: str = Field(..., min_length=4, max_length=60)
    is_published: bool = False
    assigned_student_ids: list[int] = Field(default_factory=list)
    questions: list[ExamQuestionInput] = Field(..., min_items=1)


class ExamUpdateRequest(BaseModel):
    title: str | None = Field(default=None, min_length=3, max_length=160)
    description: str | None = Field(default=None, max_length=2000)
    instructions: str | None = Field(default=None, max_length=2000)
    duration_minutes: int | None = Field(default=None, gt=0, le=300)
    start_at: str | None = None
    end_at: str | None = None
    is_published: bool | None = None
    assigned_student_ids: list[int] | None = None
    questions: list[ExamQuestionInput] | None = None


class SaveAnswersRequest(BaseModel):
    answers: dict[str, str] = Field(default_factory=dict)  # {question_id: answer_text}


class EvaluateAnswerItem(BaseModel):
    question_id: int
    marks_awarded: float = Field(..., ge=0)
    feedback: str = Field(default="", max_length=500)


class EvaluateAttemptRequest(BaseModel):
    evaluations: list[EvaluateAnswerItem]


def _parse_iso(ts: str) -> datetime | None:
    try:
        cleaned = ts.strip().replace("Z", "+00:00")
        dt = datetime.fromisoformat(cleaned)
        if dt.tzinfo is None:
            dt = dt.replace(tzinfo=timezone.utc)
        return dt
    except Exception:
        return None


@router.get("")
def list_exams(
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
                SELECT e.*, c.code AS course_code, c.name AS course_name, u.full_name AS professor_name,
                       att.id AS attempt_id, att.status AS attempt_status,
                       att.total_score, att.max_score, att.submitted_at,
                       (SELECT COUNT(*) FROM exam_questions q WHERE q.exam_id = e.id) AS question_count
                FROM exam_assignments ea
                JOIN examinations e ON e.id = ea.exam_id
                JOIN courses c ON c.id = e.course_id
                JOIN users u ON u.id = e.created_by
                LEFT JOIN exam_attempts att ON att.exam_id = e.id AND att.student_id = ea.student_id
                WHERE ea.student_id = ? AND e.is_published = 1
                ORDER BY e.start_at DESC
                """,
                (uid,),
            ).fetchall()
            items = rows_to_list(rows)
            for item in items:
                item["is_published"] = bool(item["is_published"])
                item["results_published"] = bool(item["results_published"])
                if not item["results_published"]:
                    item["total_score"] = None
            return items

        where_sql = "WHERE e.created_by = ?" if role == "professor" else ""
        params = (uid,) if role == "professor" else ()
        rows = conn.execute(
            f"""
            SELECT e.*, c.code AS course_code, c.name AS course_name, u.full_name AS professor_name,
                   (SELECT COUNT(*) FROM exam_questions q WHERE q.exam_id = e.id) AS question_count,
                   (SELECT COUNT(*) FROM exam_assignments ea WHERE ea.exam_id = e.id) AS assigned_count,
                   (SELECT COUNT(*) FROM exam_attempts att WHERE att.exam_id = e.id) AS attempt_count
            FROM examinations e
            JOIN courses c ON c.id = e.course_id
            JOIN users u ON u.id = e.created_by
            {where_sql}
            ORDER BY e.created_at DESC
            """,
            params,
        ).fetchall()
        items = rows_to_list(rows)
        for item in items:
            item["is_published"] = bool(item["is_published"])
            item["results_published"] = bool(item["results_published"])
        return items


@router.post("", status_code=status.HTTP_201_CREATED)
def create_exam(
    payload: ExamCreateRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod", "professor")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        course = conn.execute("SELECT * FROM courses WHERE id = ?", (payload.course_id,)).fetchone()
        if course is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Course not found.")
        if current_user["role"] == "professor" and course["professor_id"] != current_user["id"]:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="Cannot create an exam for another professor's course.")

        cur = conn.execute(
            """
            INSERT INTO examinations
                (course_id, title, description, instructions, duration_minutes, start_at, end_at, is_published, created_by)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)
            """,
            (
                payload.course_id,
                payload.title.strip(),
                payload.description.strip(),
                payload.instructions.strip(),
                payload.duration_minutes,
                payload.start_at.strip(),
                payload.end_at.strip(),
                1 if payload.is_published else 0,
                current_user["id"],
            ),
        )
        exam_id = cur.lastrowid

        for idx, q in enumerate(payload.questions):
            conn.execute(
                """
                INSERT INTO exam_questions (exam_id, order_index, question_type, prompt, options_json, correct_answer, marks)
                VALUES (?, ?, ?, ?, ?, ?, ?)
                """,
                (
                    exam_id,
                    idx,
                    q.question_type,
                    q.prompt.strip(),
                    json.dumps(q.options),
                    q.correct_answer.strip(),
                    q.marks,
                ),
            )

        # If no explicit students specified, assign all currently registered students in the course
        target_students = payload.assigned_student_ids
        if not target_students:
            target_students = [
                r["student_id"]
                for r in conn.execute("SELECT student_id FROM course_registrations WHERE course_id = ?", (payload.course_id,)).fetchall()
            ]
        for sid in set(target_students):
            conn.execute(
                "INSERT OR IGNORE INTO exam_assignments (exam_id, student_id) VALUES (?, ?)",
                (exam_id, sid),
            )

        exam = row_to_dict(conn.execute("SELECT * FROM examinations WHERE id = ?", (exam_id,)).fetchone()) or {}
        exam["is_published"] = bool(exam["is_published"])
        exam["results_published"] = bool(exam["results_published"])
    return exam


@router.get("/{exam_id}")
def get_exam_detail(
    exam_id: int,
    request: Request,
    current_user: dict[str, Any] = Depends(get_current_user),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    role = current_user["role"]
    uid = current_user["id"]

    with db.transaction() as conn:
        exam = row_to_dict(
            conn.execute(
                """
                SELECT e.*, c.code AS course_code, c.name AS course_name, u.full_name AS professor_name
                FROM examinations e
                JOIN courses c ON c.id = e.course_id
                JOIN users u ON u.id = e.created_by
                WHERE e.id = ?
                """,
                (exam_id,),
            ).fetchone()
        )
        if exam is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Examination not found.")

        exam["is_published"] = bool(exam["is_published"])
        exam["results_published"] = bool(exam["results_published"])

        if role == "student":
            assigned = conn.execute(
                "SELECT id FROM exam_assignments WHERE exam_id = ? AND student_id = ?",
                (exam_id, uid),
            ).fetchone()
            if assigned is None or not exam["is_published"]:
                raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="This examination is not available to you.")

            q_rows = rows_to_list(
                conn.execute(
                    "SELECT id, order_index, question_type, prompt, options_json, marks FROM exam_questions WHERE exam_id = ? ORDER BY order_index",
                    (exam_id,),
                ).fetchall()
            )
            for q in q_rows:
                q["options"] = json.loads(q.pop("options_json", "[]"))
            exam["questions"] = q_rows

            attempt = row_to_dict(
                conn.execute(
                    "SELECT * FROM exam_attempts WHERE exam_id = ? AND student_id = ?",
                    (exam_id, uid),
                ).fetchone()
            )
            if attempt:
                ans_rows = rows_to_list(
                    conn.execute("SELECT * FROM exam_answers WHERE attempt_id = ?", (attempt["id"],)).fetchall()
                )
                if not exam["results_published"]:
                    attempt["objective_score"] = None
                    attempt["subjective_score"] = None
                    attempt["total_score"] = None
                    for a in ans_rows:
                        a["is_correct"] = None
                        a["marks_awarded"] = None
                        a["feedback"] = ""
                attempt["answers"] = ans_rows
            exam["my_attempt"] = attempt
            return exam

        if role == "professor" and exam["created_by"] != uid:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="You can only manage your own examinations.")

        q_rows = rows_to_list(
            conn.execute("SELECT * FROM exam_questions WHERE exam_id = ? ORDER BY order_index", (exam_id,)).fetchall()
        )
        for q in q_rows:
            q["options"] = json.loads(q.pop("options_json", "[]"))
        exam["questions"] = q_rows
        exam["assigned_student_ids"] = [
            r["student_id"]
            for r in conn.execute("SELECT student_id FROM exam_assignments WHERE exam_id = ?", (exam_id,)).fetchall()
        ]
        attempts = rows_to_list(
            conn.execute(
                """
                SELECT att.*, u.full_name AS student_name, sp.student_code
                FROM exam_attempts att
                JOIN users u ON u.id = att.student_id
                LEFT JOIN student_profiles sp ON sp.user_id = u.id
                WHERE att.exam_id = ?
                ORDER BY att.started_at DESC
                """,
                (exam_id,),
            ).fetchall()
        )
        for att in attempts:
            att["answers"] = rows_to_list(
                conn.execute("SELECT * FROM exam_answers WHERE attempt_id = ?", (att["id"],)).fetchall()
            )
        exam["attempts"] = attempts
        return exam


@router.put("/{exam_id}")
def update_exam(
    exam_id: int,
    payload: ExamUpdateRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod", "professor")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        existing = conn.execute("SELECT * FROM examinations WHERE id = ?", (exam_id,)).fetchone()
        if existing is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Examination not found.")
        if current_user["role"] == "professor" and existing["created_by"] != current_user["id"]:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="Cannot edit another professor's examination.")

        conn.execute(
            """
            UPDATE examinations
            SET title = COALESCE(?, title),
                description = COALESCE(?, description),
                instructions = COALESCE(?, instructions),
                duration_minutes = COALESCE(?, duration_minutes),
                start_at = COALESCE(?, start_at),
                end_at = COALESCE(?, end_at),
                is_published = COALESCE(?, is_published),
                updated_at = datetime('now')
            WHERE id = ?
            """,
            (
                payload.title,
                payload.description,
                payload.instructions,
                payload.duration_minutes,
                payload.start_at,
                payload.end_at,
                (1 if payload.is_published else 0) if payload.is_published is not None else None,
                exam_id,
            ),
        )

        if payload.assigned_student_ids is not None:
            conn.execute("DELETE FROM exam_assignments WHERE exam_id = ?", (exam_id,))
            for sid in set(payload.assigned_student_ids):
                conn.execute(
                    "INSERT OR IGNORE INTO exam_assignments (exam_id, student_id) VALUES (?, ?)",
                    (exam_id, sid),
                )

        if payload.questions is not None:
            has_attempts = conn.execute("SELECT COUNT(*) AS c FROM exam_attempts WHERE exam_id = ?", (exam_id,)).fetchone()["c"]
            if has_attempts > 0:
                raise HTTPException(
                    status_code=status.HTTP_409_CONFLICT,
                    detail="Cannot replace exam questions after students have already started attempts.",
                )
            conn.execute("DELETE FROM exam_questions WHERE exam_id = ?", (exam_id,))
            for idx, q in enumerate(payload.questions):
                conn.execute(
                    """
                    INSERT INTO exam_questions (exam_id, order_index, question_type, prompt, options_json, correct_answer, marks)
                    VALUES (?, ?, ?, ?, ?, ?, ?)
                    """,
                    (exam_id, idx, q.question_type, q.prompt.strip(), json.dumps(q.options), q.correct_answer.strip(), q.marks),
                )

        updated = row_to_dict(conn.execute("SELECT * FROM examinations WHERE id = ?", (exam_id,)).fetchone()) or {}
        updated["is_published"] = bool(updated["is_published"])
        updated["results_published"] = bool(updated["results_published"])
    return updated


@router.delete("/{exam_id}")
def delete_exam(
    exam_id: int,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod", "professor")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        existing = conn.execute("SELECT * FROM examinations WHERE id = ?", (exam_id,)).fetchone()
        if existing is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Examination not found.")
        if current_user["role"] == "professor" and existing["created_by"] != current_user["id"]:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="Cannot delete another professor's examination.")
        try:
            conn.execute("DELETE FROM examinations WHERE id = ?", (exam_id,))
        except sqlite3.IntegrityError as exc:
            raise HTTPException(
                status_code=status.HTTP_409_CONFLICT,
                detail="Examination has student attempt records that must be retained for audit purposes.",
            ) from exc
    return {"deleted": True, "id": exam_id}


@router.post("/{exam_id}/start")
def start_exam_attempt(
    exam_id: int,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("student")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    uid = current_user["id"]
    now = datetime.now(timezone.utc)

    with db.transaction() as conn:
        exam = conn.execute("SELECT * FROM examinations WHERE id = ?", (exam_id,)).fetchone()
        if exam is None or not exam["is_published"]:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Published examination not found.")

        assigned = conn.execute(
            "SELECT id FROM exam_assignments WHERE exam_id = ? AND student_id = ?",
            (exam_id, uid),
        ).fetchone()
        if assigned is None:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="You are not assigned to this examination.")

        start_dt = _parse_iso(exam["start_at"])
        end_dt = _parse_iso(exam["end_at"])
        if start_dt and now < start_dt:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="Examination has not opened yet.")
        if end_dt and now > end_dt:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="Examination availability window has closed.")

        existing = conn.execute(
            "SELECT * FROM exam_attempts WHERE exam_id = ? AND student_id = ?",
            (exam_id, uid),
        ).fetchone()
        if existing:
            if existing["status"] != "InProgress":
                raise HTTPException(status_code=status.HTTP_409_CONFLICT, detail="You have already submitted this examination.")
            return row_to_dict(existing) or {}

        max_score = conn.execute(
            "SELECT COALESCE(SUM(marks), 0) AS m FROM exam_questions WHERE exam_id = ?",
            (exam_id,),
        ).fetchone()["m"]
        cur = conn.execute(
            "INSERT INTO exam_attempts (exam_id, student_id, status, max_score) VALUES (?, ?, 'InProgress', ?)",
            (exam_id, uid, max_score),
        )
        attempt = conn.execute("SELECT * FROM exam_attempts WHERE id = ?", (cur.lastrowid,)).fetchone()
    return row_to_dict(attempt) or {}


@router.put("/{exam_id}/save-progress")
def save_exam_progress(
    exam_id: int,
    payload: SaveAnswersRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("student")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    uid = current_user["id"]
    with db.transaction() as conn:
        attempt = conn.execute(
            "SELECT * FROM exam_attempts WHERE exam_id = ? AND student_id = ?",
            (exam_id, uid),
        ).fetchone()
        if attempt is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Start the examination before saving answers.")
        if attempt["status"] != "InProgress":
            raise HTTPException(status_code=status.HTTP_409_CONFLICT, detail="Submitted examinations cannot be modified.")

        valid_qids = {
            str(r["id"])
            for r in conn.execute("SELECT id FROM exam_questions WHERE exam_id = ?", (exam_id,)).fetchall()
        }
        for qid_str, ans_text in payload.answers.items():
            if qid_str not in valid_qids:
                continue
            conn.execute(
                """
                INSERT INTO exam_answers (attempt_id, question_id, answer_text)
                VALUES (?, ?, ?)
                ON CONFLICT(attempt_id, question_id) DO UPDATE SET answer_text = excluded.answer_text
                """,
                (attempt["id"], int(qid_str), str(ans_text)),
            )
    return {"saved": True, "attempt_id": attempt["id"]}


@router.post("/{exam_id}/submit")
def submit_exam_attempt(
    exam_id: int,
    payload: SaveAnswersRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("student")),
) -> dict[str, Any]:
    """Finalize exam attempt, auto-grade objective questions (MCQ / True-False), and lock attempt."""
    db: ERPDatabase = request.app.state.db
    uid = current_user["id"]

    with db.transaction() as conn:
        attempt = conn.execute(
            "SELECT * FROM exam_attempts WHERE exam_id = ? AND student_id = ?",
            (exam_id, uid),
        ).fetchone()
        if attempt is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="No active examination attempt found.")
        if attempt["status"] != "InProgress":
            raise HTTPException(status_code=status.HTTP_409_CONFLICT, detail="Examination attempt has already been submitted.")

        questions = conn.execute("SELECT * FROM exam_questions WHERE exam_id = ?", (exam_id,)).fetchall()
        obj_score = 0.0
        has_short_answer = False

        for q in questions:
            qid = q["id"]
            ans_text = str(payload.answers.get(str(qid), "")).strip()
            if q["question_type"] in ("mcq", "true_false"):
                is_correct = 1 if ans_text.lower() == q["correct_answer"].strip().lower() else 0
                marks_awarded = float(q["marks"]) if is_correct else 0.0
                obj_score += marks_awarded
            else:
                has_short_answer = True
                is_correct = None
                marks_awarded = 0.0

            conn.execute(
                """
                INSERT INTO exam_answers (attempt_id, question_id, answer_text, is_correct, marks_awarded)
                VALUES (?, ?, ?, ?, ?)
                ON CONFLICT(attempt_id, question_id) DO UPDATE SET
                    answer_text = excluded.answer_text,
                    is_correct = excluded.is_correct,
                    marks_awarded = excluded.marks_awarded
                """,
                (attempt["id"], qid, ans_text, is_correct, marks_awarded),
            )

        final_status = "Submitted" if has_short_answer else "Evaluated"
        conn.execute(
            """
            UPDATE exam_attempts
            SET status = ?, submitted_at = datetime('now'),
                objective_score = ?, total_score = ?
            WHERE id = ?
            """,
            (final_status, round(obj_score, 2), round(obj_score, 2), attempt["id"]),
        )
        updated = row_to_dict(conn.execute("SELECT * FROM exam_attempts WHERE id = ?", (attempt["id"],)).fetchone()) or {}
    return {"submitted": True, "attempt_status": updated["status"], "attempt_id": updated["id"]}


@router.post("/attempts/{attempt_id}/evaluate")
def evaluate_attempt(
    attempt_id: int,
    payload: EvaluateAttemptRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod", "professor")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        attempt = conn.execute(
            """
            SELECT att.*, e.created_by
            FROM exam_attempts att
            JOIN examinations e ON e.id = att.exam_id
            WHERE att.id = ?
            """,
            (attempt_id,),
        ).fetchone()
        if attempt is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Exam attempt not found.")
        if current_user["role"] == "professor" and attempt["created_by"] != current_user["id"]:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="Cannot evaluate attempts for another professor's exam.")

        q_map = {
            r["id"]: r
            for r in conn.execute("SELECT * FROM exam_questions WHERE exam_id = ?", (attempt["exam_id"],)).fetchall()
        }
        for ev in payload.evaluations:
            q = q_map.get(ev.question_id)
            if q is None:
                continue
            if ev.marks_awarded > float(q["marks"]):
                raise HTTPException(
                    status_code=status.HTTP_400_BAD_REQUEST,
                    detail=f"Awarded marks for question {ev.question_id} exceed max marks ({q['marks']}).",
                )
            conn.execute(
                """
                UPDATE exam_answers
                SET marks_awarded = ?, feedback = ?
                WHERE attempt_id = ? AND question_id = ?
                """,
                (round(ev.marks_awarded, 2), ev.feedback.strip(), attempt_id, ev.question_id),
            )

        subj_score = conn.execute(
            """
            SELECT COALESCE(SUM(a.marks_awarded), 0) AS s
            FROM exam_answers a
            JOIN exam_questions q ON q.id = a.question_id
            WHERE a.attempt_id = ? AND q.question_type = 'short_answer'
            """,
            (attempt_id,),
        ).fetchone()["s"]
        obj_score = conn.execute(
            """
            SELECT COALESCE(SUM(a.marks_awarded), 0) AS s
            FROM exam_answers a
            JOIN exam_questions q ON q.id = a.question_id
            WHERE a.attempt_id = ? AND q.question_type != 'short_answer'
            """,
            (attempt_id,),
        ).fetchone()["s"]
        total = round(float(obj_score) + float(subj_score), 2)

        conn.execute(
            """
            UPDATE exam_attempts
            SET objective_score = ?, subjective_score = ?, total_score = ?,
                status = 'Evaluated', evaluated_by = ?, evaluated_at = datetime('now')
            WHERE id = ?
            """,
            (round(float(obj_score), 2), round(float(subj_score), 2), total, current_user["id"], attempt_id),
        )
        updated = row_to_dict(conn.execute("SELECT * FROM exam_attempts WHERE id = ?", (attempt_id,)).fetchone()) or {}
    return updated


@router.post("/{exam_id}/publish-results")
def publish_exam_results(
    exam_id: int,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod", "professor")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        existing = conn.execute("SELECT * FROM examinations WHERE id = ?", (exam_id,)).fetchone()
        if existing is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Examination not found.")
        if current_user["role"] == "professor" and existing["created_by"] != current_user["id"]:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="Cannot publish results for another professor's exam.")
        conn.execute(
            "UPDATE examinations SET results_published = 1, updated_at = datetime('now') WHERE id = ?",
            (exam_id,),
        )
    return {"results_published": True, "exam_id": exam_id}
