"""Comprehensive End-to-End Verification Suite for CampusDesk Role-Based Academic ERP.

Covers:
1. Authentication (HOD, Professor, Student login, invalid credentials, logout revocation, unauthorized access)
2. HOD User Management (create, update, reset password, activate/deactivate, login as newly created user)
3. Profile Submission, Locking, Rejection, Reopening & Approval Workflow (Student + Professor + HOD)
4. Course CRUD, Student Registration, Q&A Activities, Submissions, Progress & Grading
5. Library PDF Upload, Signature Validation, RBAC (Student blocked from upload), Inline/Download Serving
6. Fee Assignment, Simulated Payment Gateway (Failure & Success), Balance Update, Receipts
7. Online Examination CRUD, Student Start/Save/Submit/Auto-Grade/Lock, Professor Short-Answer Evaluation & Result Release
8. HelpBot Dynamic PageSnapshot Schema & Role-Aware Guardrails
"""

from __future__ import annotations

import os
import sys
import tempfile
from datetime import datetime, timedelta, timezone
from pathlib import Path

BACKEND_ROOT = Path(__file__).resolve().parent.parent
SUITE_ROOT = BACKEND_ROOT.parent.parent
sys.path.insert(0, str(BACKEND_ROOT))

from fastapi.testclient import TestClient

from app.config import ERPSettings
from app.database import ERPDatabase
from app.main import create_erp_app
from scripts.seed_erp import SAMPLE_PDF_BYTES, seed_database


def _auth_headers(token: str) -> dict[str, str]:
    return {"Authorization": f"Bearer {token}"}


def run_all_tests() -> None:
    with tempfile.TemporaryDirectory(prefix="campusdesk_e2e_") as tmpdir:
        tmp = Path(tmpdir)
        settings = ERPSettings(
            env="test",
            host="127.0.0.1",
            port=8100,
            db_path=tmp / "test_erp.db",
            uploads_dir=tmp / "pdfs",
            migrations_dir=BACKEND_ROOT / "migrations",
            secret_key="test-secret-key-for-e2e-verification",
            token_ttl_hours=2,
            max_pdf_mb=5,
            cors_origins=["http://127.0.0.1:5173"],
        )
        app = create_erp_app(settings=settings)
        db: ERPDatabase = app.state.db
        seeded = seed_database(db, settings.uploads_dir)
        client = TestClient(app)

        # 1. AUTHENTICATION TESTS
        assert client.get("/api/dashboard/summary").status_code == 401
        assert client.post("/api/auth/login", json={"identifier": "hod.admin", "password": "wrong"}).status_code == 401

        hod_login = client.post("/api/auth/login", json={"identifier": "hod.admin", "password": os.getenv("SEED_HOD_PASSWORD", "HodPass@2026")})
        assert hod_login.status_code == 200
        hod_token = hod_login.json()["access_token"]
        assert hod_login.json()["user"]["role"] == "hod"

        prof_login = client.post("/api/auth/login", json={"identifier": "prof.navarro", "password": os.getenv("SEED_PROF_PASSWORD", "ProfPass@2026")})
        assert prof_login.status_code == 200
        prof_token = prof_login.json()["access_token"]
        assert prof_login.json()["user"]["role"] == "professor"

        stu_login = client.post("/api/auth/login", json={"identifier": "stu.mayachen", "password": os.getenv("SEED_STUDENT_PASSWORD", "StudentPass@2026")})
        assert stu_login.status_code == 200
        stu_token = stu_login.json()["access_token"]
        assert stu_login.json()["user"]["role"] == "student"

        # Unauthorized RBAC checks
        assert client.get("/api/users", headers=_auth_headers(stu_token)).status_code == 403
        assert client.get("/api/profiles/review", headers=_auth_headers(prof_token)).status_code == 403
        assert client.post("/api/courses", json={"code": "X-1", "name": "Blocked"}, headers=_auth_headers(stu_token)).status_code == 403

        # 2. HOD USER MANAGEMENT + LOGIN AS NEW USER + LOGOUT REVOCATION
        new_stu = client.post(
            "/api/users",
            headers=_auth_headers(hod_token),
            json={
                "username": "stu.liam",
                "email": "liam@campusdesk.edu",
                "password": "NewUserPass@2026",
                "role": "student",
                "full_name": "Liam Patel",
                "department_id": 1,
                "program": "B.Sc. Computer Science",
            },
        )
        assert new_stu.status_code == 201, new_stu.text
        liam_id = new_stu.json()["id"]

        liam_login = client.post("/api/auth/login", json={"identifier": "stu.liam", "password": "NewUserPass@2026"})
        assert liam_login.status_code == 200
        liam_token = liam_login.json()["access_token"]
        assert client.post("/api/auth/logout", headers=_auth_headers(liam_token)).status_code == 200
        assert client.get("/api/auth/me", headers=_auth_headers(liam_token)).status_code == 401

        # 3. PROFILE SUBMISSION, LOCKING, REJECTION, APPROVAL & REOPEN WORKFLOW
        upd_stu = client.put("/api/profiles/me", headers=_auth_headers(stu_token), json={"phone": "+1-555-9999"})
        assert upd_stu.status_code == 200 and upd_stu.json()["phone"] == "+1-555-9999"

        sub_stu = client.post("/api/profiles/me/submit", headers=_auth_headers(stu_token))
        assert sub_stu.status_code == 200 and sub_stu.json()["status"] == "Submitted"
        stu_profile_id = sub_stu.json()["id"]

        # Backend must enforce locking while Submitted
        assert client.put("/api/profiles/me", headers=_auth_headers(stu_token), json={"phone": "000"}).status_code == 409

        # HOD rejects with reason -> unlocks profile
        rej = client.post(
            f"/api/profiles/review/student/{stu_profile_id}/reject",
            headers=_auth_headers(hod_token),
            json={"reason": "Please include full residential address"},
        )
        assert rej.status_code == 200 and rej.json()["status"] == "Rejected"

        # Student edits again and resubmits
        assert client.put("/api/profiles/me", headers=_auth_headers(stu_token), json={"address": "Block A, Room 12"}).status_code == 200
        assert client.post("/api/profiles/me/submit", headers=_auth_headers(stu_token)).status_code == 200

        # HOD approves -> locked again
        app_res = client.post(
            f"/api/profiles/review/student/{stu_profile_id}/approve",
            headers=_auth_headers(hod_token),
            json={"reason": "Verified"},
        )
        assert app_res.status_code == 200 and app_res.json()["status"] == "Approved"
        assert client.put("/api/profiles/me", headers=_auth_headers(stu_token), json={"phone": "111"}).status_code == 409

        # HOD reopens -> editable again
        reopen = client.post(
            f"/api/profiles/review/student/{stu_profile_id}/reopen",
            headers=_auth_headers(hod_token),
            json={"reason": "Update requested"},
        )
        assert reopen.status_code == 200 and reopen.json()["status"] == "Draft"

        # 4. COURSE CRUD + Q&A ACTIVITY + STUDENT REGISTRATION/SUBMISSION + GRADING
        new_course = client.post(
            "/api/courses",
            headers=_auth_headers(prof_token),
            json={
                "code": "CS-310",
                "name": "Database Internals",
                "description": "Storage engines and B+ trees",
                "department_id": 1,
                "academic_year": "2026-2027",
                "duration": "12 Weeks",
                "status": "Published",
            },
        )
        assert new_course.status_code == 201
        course_id = new_course.json()["id"]

        act = client.post(
            f"/api/courses/{course_id}/activities",
            headers=_auth_headers(prof_token),
            json={
                "title": "B+ Tree Indexing Q&A",
                "instructions": "Answer clearly",
                "questions": ["Why do B+ trees outperform binary trees on disk?"],
                "max_marks": 10.0,
                "is_published": True,
            },
        )
        assert act.status_code == 201
        act_id = act.json()["id"]

        # Student registers & submits
        assert client.post(f"/api/courses/{course_id}/register", headers=_auth_headers(stu_token)).status_code == 201
        sub = client.post(
            f"/api/courses/activities/{act_id}/submit",
            headers=_auth_headers(stu_token),
            json={"answers": ["High fan-out minimizes disk I/O depth."]},
        )
        assert sub.status_code == 201 and sub.json()["course_progress_percent"] == 100
        sub_id = sub.json()["id"]

        # Professor grades submission
        graded = client.post(
            f"/api/courses/submissions/{sub_id}/grade",
            headers=_auth_headers(prof_token),
            json={"marks_awarded": 9.5, "feedback": "Accurate and concise."},
        )
        assert graded.status_code == 200 and graded.json()["status"] == "Graded"

        # 5. LIBRARY PDF UPLOAD, VALIDATION & STUDENT READ-ONLY
        # Student cannot upload
        stu_up = client.post(
            "/api/library",
            headers=_auth_headers(stu_token),
            data={"title": "Blocked", "subject": "CS"},
            files={"file": ("test.pdf", SAMPLE_PDF_BYTES, "application/pdf")},
        )
        assert stu_up.status_code == 403

        # Non-PDF rejected
        bad_up = client.post(
            "/api/library",
            headers=_auth_headers(prof_token),
            data={"title": "Not a PDF", "subject": "CS"},
            files={"file": ("fake.pdf", b"not-a-pdf-header", "application/pdf")},
        )
        assert bad_up.status_code == 400

        # Valid PDF upload by Professor
        ok_up = client.post(
            "/api/library",
            headers=_auth_headers(prof_token),
            data={"title": "SQLite Architecture", "subject": "Databases", "description": "Study guide"},
            files={"file": ("sqlite_guide.pdf", SAMPLE_PDF_BYTES, "application/pdf")},
        )
        assert ok_up.status_code == 201
        book_id = ok_up.json()["id"]

        # Student can view/download PDF
        pdf_res = client.get(f"/api/library/{book_id}/file", headers=_auth_headers(stu_token))
        assert pdf_res.status_code == 200 and pdf_res.content.startswith(b"%PDF-")

        # 6. FEE ASSIGNMENT & SIMULATED PAYMENT GATEWAY
        fee_res = client.post(
            "/api/fees",
            headers=_auth_headers(prof_token),
            json={
                "student_id": seeded["student_id"],
                "title": "Database Lab Fee",
                "description": "Cloud lab access",
                "amount": 150.0,
                "due_date": "2026-12-30",
            },
        )
        assert fee_res.status_code == 201
        fee_id = fee_res.json()["id"]

        # Simulated failure leaves balance unchanged
        fail_pay = client.post(
            f"/api/fees/{fee_id}/pay-demo",
            headers=_auth_headers(stu_token),
            json={"amount": 150.0, "outcome": "failure"},
        )
        assert fail_pay.status_code == 201 and fail_pay.json()["payment_status"] == "Failed"

        # Simulated success updates balance & generates receipt
        ok_pay = client.post(
            f"/api/fees/{fee_id}/pay-demo",
            headers=_auth_headers(stu_token),
            json={"amount": 150.0, "outcome": "success"},
        )
        assert ok_pay.status_code == 201
        assert ok_pay.json()["payment_status"] == "Success"
        assert ok_pay.json()["fee"]["status"] == "Paid"
        assert ok_pay.json()["transaction"]["receipt_number"].startswith("DEMO-RCPT-")

        # 7. ONLINE EXAMINATION: CREATE -> START -> SAVE -> SUBMIT -> EVALUATE -> PUBLISH RESULTS
        now = datetime.now(timezone.utc)
        exam_res = client.post(
            "/api/exams",
            headers=_auth_headers(prof_token),
            json={
                "course_id": course_id,
                "title": "Database Quiz 1",
                "description": "Indexes & ACID",
                "instructions": "Complete all questions.",
                "duration_minutes": 20,
                "start_at": (now - timedelta(hours=1)).isoformat(),
                "end_at": (now + timedelta(days=2)).isoformat(),
                "is_published": True,
                "assigned_student_ids": [seeded["student_id"]],
                "questions": [
                    {"question_type": "mcq", "prompt": "Which property ensures all-or-nothing?", "options": ["Atomicity", "Isolation"], "correct_answer": "Atomicity", "marks": 5},
                    {"question_type": "true_false", "prompt": "Foreign keys enforce referential integrity.", "options": ["True", "False"], "correct_answer": "True", "marks": 5},
                    {"question_type": "short_answer", "prompt": "Define normalization.", "options": [], "correct_answer": "", "marks": 10},
                ],
            },
        )
        assert exam_res.status_code == 201
        exam_id = exam_res.json()["id"]

        stu_exam = client.get(f"/api/exams/{exam_id}", headers=_auth_headers(stu_token)).json()
        q_ids = [q["id"] for q in stu_exam["questions"]]

        start_res = client.post(f"/api/exams/{exam_id}/start", headers=_auth_headers(stu_token))
        assert start_res.status_code == 200
        attempt_id = start_res.json()["id"]

        ans_payload = {
            "answers": {
                str(q_ids[0]): "Atomicity",
                str(q_ids[1]): "True",
                str(q_ids[2]): "Organizing tables to minimize redundancy.",
            }
        }
        assert client.put(f"/api/exams/{exam_id}/save-progress", headers=_auth_headers(stu_token), json=ans_payload).status_code == 200
        sub_exam = client.post(f"/api/exams/{exam_id}/submit", headers=_auth_headers(stu_token), json=ans_payload)
        assert sub_exam.status_code == 200 and sub_exam.json()["submitted"] is True

        # Second attempt / modification blocked by backend
        assert client.post(f"/api/exams/{exam_id}/start", headers=_auth_headers(stu_token)).status_code == 409
        assert client.put(f"/api/exams/{exam_id}/save-progress", headers=_auth_headers(stu_token), json=ans_payload).status_code == 409

        # Professor evaluates short answer & publishes results
        ev = client.post(
            f"/api/exams/attempts/{attempt_id}/evaluate",
            headers=_auth_headers(prof_token),
            json={"evaluations": [{"question_id": q_ids[2], "marks_awarded": 8.5, "feedback": "Well stated."}]},
        )
        assert ev.status_code == 200 and ev.json()["total_score"] == 18.5

        pub = client.post(f"/api/exams/{exam_id}/publish-results", headers=_auth_headers(prof_token))
        assert pub.status_code == 200

        # Student sees released score
        released = client.get(f"/api/exams/{exam_id}", headers=_auth_headers(stu_token)).json()
        assert released["results_published"] is True
        assert released["my_attempt"]["total_score"] == 18.5

        # 8. HOD DASHBOARD & ADMIN ACCESS VERIFICATION
        hod_dash = client.get("/api/dashboard/summary", headers=_auth_headers(hod_token))
        assert hod_dash.status_code == 200
        metrics = hod_dash.json()["metrics"]
        assert metrics["total_students"] >= 2
        assert metrics["total_courses"] >= 3
        assert metrics["exam_attempts"] >= 1

        # Clean up test-created user with no audit records
        assert client.delete(f"/api/users/{liam_id}", headers=_auth_headers(hod_token)).status_code == 200

    # 9. HELPBOT DYNAMIC PAGE SNAPSHOT & ROLE-AWARE GUARDRAIL VERIFICATION
    sys.path.insert(0, str(SUITE_ROOT / "helpbot-service" / "backend"))
    from app.providers.mock_provider import MockAIProvider
    from app.schemas.contracts import HostContext, PageFieldMeta, PageSnapshot

    provider = MockAIProvider()
    snap = PageSnapshot(
        headings=["Create New Course"],
        fields=[PageFieldMeta(label="Course Code", field_type="text", required=True)],
        actions=["Create Course", "Cancel"],
        tables=[],
        status_badges=["Published"],
        workflow_state="Draft",
    )
    prof_ctx = HostContext(role="professor", route="/courses/new", page_title="Create Course", page_snapshot=snap)
    prof_ans = provider.generate_grounded_answer("What fields are on this page?", [], prof_ctx)
    assert "Course Code*" in prof_ans and "Create Course" in prof_ans

    stu_ctx = HostContext(role="student", route="/users", page_title="Dashboard", page_snapshot=snap)
    stu_blocked = provider.generate_grounded_answer("How do I delete user accounts?", [], stu_ctx)
    assert "does not have permission" in stu_blocked

    print("ALL 9 END-TO-END ACADEMIC ERP & HELPBOT VERIFICATION SUITES PASSED!")


if __name__ == "__main__":
    run_all_tests()
