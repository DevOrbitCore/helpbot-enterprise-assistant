# CampusDesk Migration Baseline Audit & Replacement Mapping

**Issue:** GitHub Issue #10 — Migrate CampusDesk to ERP-Aligned Frontend and Backend Architecture  
**Audit Date:** 2026-12-04  
**Starting Git Branch:** `feature/pankaj-ScreenshotBKS`  
**Scope Boundary:** `campusdesk-demo/` only. `helpbot-service/` is strictly excluded and remains unchanged.

---

## 1. ERP Reference Repository Check

No separate ERP reference application or source directory was present in the supplied repository snapshot or workspace. Per Issue #10 instructions, this migration follows the target architecture explicitly defined in the issue specification:

- **Frontend:** Next.js App Router, React, TypeScript (`campusdesk-demo/frontend/`)
- **Backend:** ASP.NET Core Web API (.NET 10, C#) with clean 3-project separation (`CampusDesk.Api`, `CampusDesk.Infrastructure`, `CampusDesk.Models`) under `campusdesk-demo/backend/`
- **Database:** Microsoft SQL Server with Entity Framework Core 10

ERP-specific conventions from an external unseen repository could not be verified and are not fabricated.

---

## 2. Starting Git Working Tree State

`git status --short` on the extracted snapshot reported mode/line-ending modifications across tracked files on branch `feature/pankaj-ScreenshotBKS`. No destructive Git commands (`reset`, `clean`, `checkout`) were run.

---

## 3. Existing Frontend Screens & Routes (`campusdesk-demo/src/router/index.js`)

| Route Path | Vue Component | Allowed Roles | Nav Item | Module / Screen ID |
| --- | --- | --- | --- | --- |
| `/login` | `LoginPage.vue` | Public (redirects to `/dashboard` if authenticated) | No | `auth` / `login` |
| `/` | Redirect -> `/dashboard` | Authenticated | No | — |
| `/dashboard` | `DashboardPage.vue` | `hod`, `professor`, `student` | Yes | `dashboard` / `role-dashboard` |
| `/profile` | `ProfilePage.vue` | `hod`, `professor`, `student` | Yes | `profile` / `profile-view` |
| `/profile/edit` | `ProfileEditPage.vue` | `professor`, `student` | No | `profile` / `profile-edit` |
| `/users` | `UsersPage.vue` | `hod` | Yes | `user-management` / `user-directory` |
| `/users/new` | `UserFormPage.vue` | `hod` | No | `user-management` / `user-create` |
| `/users/:id/edit` | `UserFormPage.vue` | `hod` | No | `user-management` / `user-edit` |
| `/approvals` | `ProfileApprovalsPage.vue` | `hod` | Yes | `profile-approvals` / `approval-queue` |
| `/courses` | `CoursesPage.vue` | `hod`, `professor`, `student` | Yes | `courses` / `course-list` |
| `/courses/new` | `CourseFormPage.vue` | `hod`, `professor` | No | `courses` / `course-create` |
| `/courses/:id/edit` | `CourseFormPage.vue` | `hod`, `professor` | No | `courses` / `course-edit` |
| `/courses/:id` | `CourseDetailPage.vue` | `hod`, `professor`, `student` | No | `courses` / `course-detail` |
| `/library` | `LibraryPage.vue` | `hod`, `professor`, `student` | Yes | `library` / `library-catalog` |
| `/library/upload` | `LibraryFormPage.vue` | `hod`, `professor` | No | `library` / `library-upload` |
| `/library/:id/edit` | `LibraryFormPage.vue` | `hod`, `professor` | No | `library` / `library-edit` |
| `/fees` | `FeesPage.vue` | `hod`, `professor`, `student` | Yes | `fees` / `fee-dashboard` |
| `/fees/new` | `FeeFormPage.vue` | `hod`, `professor` | No | `fees` / `fee-create` |
| `/fees/:id/edit` | `FeeFormPage.vue` | `hod`, `professor` | No | `fees` / `fee-edit` |
| `/fees/:id/pay` | `DemoPaymentPage.vue` | `student` | No | `fees` / `demo-payment-gateway` |
| `/exams` | `ExamsPage.vue` | `hod`, `professor`, `student` | Yes | `exams` / `exam-list` |
| `/exams/new` | `ExamFormPage.vue` | `hod`, `professor` | No | `exams` / `exam-create` |
| `/exams/:id/edit` | `ExamFormPage.vue` | `hod`, `professor` | No | `exams` / `exam-edit` |
| `/exams/:id/attempt` | `ExamAttemptPage.vue` | `student` | No | `exams` / `exam-attempt` |
| `/exams/:id/evaluate` | `ExamEvaluatePage.vue` | `hod`, `professor` | No | `exams` / `exam-evaluate` |
| `/:pathMatch(.*)*` | Redirect -> `/dashboard` | Authenticated | No | — |

*Note:* Six legacy static demo files (`CampusFacilitiesPage.vue`, `StudentProfilePage.vue`, `CourseRegistrationPage.vue`, `LibraryServicesPage.vue`, `FeeInformationPage.vue`, `ExaminationHelpPage.vue`) and `src/data/mockPortalData.js` exist in the repository but are not registered in `src/router/index.js` and are unused by the live ERP application.

---

## 4. Existing Backend API Endpoints (`campusdesk-demo/backend/app/routes/`)

All protected routes require `Authorization: Bearer <token>` (and `GET /api/library/{id}/file` also accepts `?token=<token>` for inline iframe viewing/download).

### 4.1 System, Auth, Departments, Notifications & Dashboard (`auth.py`)
| Method & Path | Roles | Request | Success Status & Response | Key Error Statuses |
| --- | --- | --- | --- | --- |
| `GET /api/health` | Public | — | `200` `{ status, service, version }` | — |
| `POST /api/auth/login` | Public | `{ identifier, password }` | `200` `{ access_token, token_type, user }` | `401` invalid credentials, `403` deactivated |
| `POST /api/auth/logout` | Any auth | — | `200` `{ logged_out: true }` | `401` |
| `GET /api/auth/me` | Any auth | — | `200` `{ user }` | `401`, `403` |
| `GET /api/departments` | Any auth | — | `200` `Department[]` | `401` |
| `GET /api/notifications` | Any auth | — | `200` `NotificationItem[]` (role-specific live counts) | `401` |
| `GET /api/dashboard/summary` | Any auth | — | `200` `{ role, profile_status?, metrics }` | `401` |

### 4.2 Users (`users.py`)
| Method & Path | Roles | Request / Query | Success Status & Response | Key Error Statuses |
| --- | --- | --- | --- | --- |
| `GET /api/users` | `hod`, `professor` (students only) | `?role=&search=` | `200` `UserListItem[]` | `403` student |
| `GET /api/users/{user_id}` | `hod` | — | `200` `UserDetail` | `403`, `404` |
| `POST /api/users` | `hod` | `{ username, email, password, role, full_name, department_id?, is_active?, program?, academic_year?, designation? }` | `201` `UserDetail` (auto-creates Draft student/professor profile) | `409` duplicate |
| `PUT /api/users/{user_id}` | `hod` | `{ email?, full_name?, role?, department_id?, is_active? }` | `200` `UserDetail` (revokes sessions on deactivation) | `400` self-deactivate, `404`, `409` |
| `POST /api/users/{user_id}/reset-password` | `hod` | `{ new_password }` | `200` `{ reset: true, user_id }` (revokes active sessions) | `404` |
| `DELETE /api/users/{user_id}` | `hod` | — | `200` `{ deleted: true, id }` | `400` self-delete, `404`, `409` FK audit retention |

### 4.3 Profiles & Approvals (`profiles.py`)
| Method & Path | Roles | Request / Query | Success Status & Response | Key Error Statuses |
| --- | --- | --- | --- | --- |
| `GET /api/profiles/me` | Any auth | — | `200` own profile + `is_editable` + `history` (+ `assigned_courses` for professor) | `401` |
| `PUT /api/profiles/me` | `student`, `professor` | Student or Professor profile fields | `200` updated profile | `409` locked (`Submitted`/`Approved`) |
| `POST /api/profiles/me/submit` | `student`, `professor` | — | `200` profile with `status="Submitted"` + history log | `409` not `Draft`/`Rejected` |
| `GET /api/profiles/review` | `hod` | `?profile_type=&status=` | `200` `ProfileReviewItem[]` | `403` |
| `POST /api/profiles/review/{profile_type}/{profile_id}/approve` | `hod` | `{ reason? }` | `200` updated profile (`Approved`) | `400`, `404`, `409` not `Submitted` |
| `POST /api/profiles/review/{profile_type}/{profile_id}/reject` | `hod` | `{ reason }` (required) | `200` updated profile (`Rejected`) | `400` missing reason, `404`, `409` |
| `POST /api/profiles/review/{profile_type}/{profile_id}/reopen` | `hod` | `{ reason? }` | `200` updated profile (`Draft`) | `400`, `404` |

### 4.4 Courses, Registrations & Q&A Activities (`courses.py`)
| Method & Path | Roles | Request | Success Status & Response | Key Error Statuses |
| --- | --- | --- | --- | --- |
| `GET /api/courses` | Any auth | — | `200` role-scoped course list | `401` |
| `POST /api/courses` | `hod`, `professor` | `{ code, name, description, department_id?, professor_id?, academic_year, duration, learning_material, status }` | `201` `Course` | `409` duplicate code |
| `GET /api/courses/{course_id}` | Any auth (prof: own only) | — | `200` course detail + activities + submissions/enrolled | `403`, `404` |
| `PUT /api/courses/{course_id}` | `hod`, `professor` (own) | Partial course fields | `200` updated course | `403`, `404` |
| `DELETE /api/courses/{course_id}` | `hod`, `professor` (own) | — | `200` `{ deleted: true, id }` | `403`, `404`, `409` linked exam attempts |
| `POST /api/courses/{course_id}/register` | `student` | — | `201` `CourseRegistration` | `404` not published, `409` already registered |
| `POST /api/courses/{course_id}/activities` | `hod`, `professor` (own) | `{ title, instructions, questions[], max_marks, deadline, is_published }` | `201` `CourseActivity` | `400` empty questions, `403`, `404` |
| `POST /api/courses/activities/{activity_id}/submit` | `student` | `{ answers[] }` | `201` `ActivitySubmission` + `course_progress_percent` | `403` not registered, `404` |
| `POST /api/courses/submissions/{submission_id}/grade` | `hod`, `professor` (own) | `{ marks_awarded, feedback }` | `200` graded submission | `400` exceeds max marks, `403`, `404` |

### 4.5 Academic Library (`library.py`)
| Method & Path | Roles | Request / Query | Success Status & Response | Key Error Statuses |
| --- | --- | --- | --- | --- |
| `GET /api/library` | Any auth | `?subject=&search=` | `200` `LibraryBook[]` | `401` |
| `POST /api/library` | `hod`, `professor` | Multipart: `title`, `description`, `subject`, `file` (.pdf) | `201` `LibraryBook` | `400` non-PDF / missing `%PDF-` / empty, `413` > max MB |
| `PUT /api/library/{book_id}` | `hod`, `professor` (own) | `{ title?, description?, subject? }` | `200` updated book | `403`, `404` |
| `DELETE /api/library/{book_id}` | `hod`, `professor` (own) | — | `200` `{ deleted: true, id }` + unlinks stored PDF | `403`, `404` |
| `GET /api/library/{book_id}/file` | Any auth (header or `?token=`) | `?download=false|true` | `200` `application/pdf` stream (`inline` or `attachment`) | `401`, `404` |

### 4.6 Fees & Simulated Demo Payments (`fees.py`)
| Method & Path | Roles | Request | Success Status & Response | Key Error Statuses |
| --- | --- | --- | --- | --- |
| `GET /api/fees` | Any auth (role-scoped) | — | `200` `{ summary, fees, transactions }` | `401` |
| `POST /api/fees` | `hod`, `professor` | `{ student_id, title, description, amount, due_date }` | `201` `FeeAssignment` | `404` target student not found |
| `PUT /api/fees/{fee_id}` | `hod`, `professor` (own) | `{ title?, description?, amount?, due_date? }` | `200` updated fee (recalculates status) | `400` < paid_amount, `403`, `404` |
| `POST /api/fees/{fee_id}/pay-demo` | `student` (own fee) | `{ amount, outcome: "success"|"failure" }` | `201` `{ payment_status, message, transaction, fee }` | `400` > balance, `403`, `404`, `409` already paid |

### 4.7 Online Examinations (`exams.py`)
| Method & Path | Roles | Request | Success Status & Response | Key Error Statuses |
| --- | --- | --- | --- | --- |
| `GET /api/exams` | Any auth (role-scoped) | — | `200` `ExamListItem[]` (hides student `total_score` if unpublished) | `401` |
| `POST /api/exams` | `hod`, `professor` (own course) | `{ course_id, title, description, instructions, duration_minutes, start_at, end_at, is_published, assigned_student_ids[], questions[] }` | `201` `Examination` | `403`, `404` |
| `GET /api/exams/{exam_id}` | Any auth (student: assigned+published; prof: own) | — | `200` exam detail + questions + attempts/my_attempt | `403`, `404` |
| `PUT /api/exams/{exam_id}` | `hod`, `professor` (own) | Partial exam + optional assignments/questions | `200` updated exam | `403`, `404`, `409` replacing questions after attempts exist |
| `DELETE /api/exams/{exam_id}` | `hod`, `professor` (own) | — | `200` `{ deleted: true, id }` | `403`, `404`, `409` linked attempts |
| `POST /api/exams/{exam_id}/start` | `student` (assigned, in window) | — | `200` `ExamAttempt` (`InProgress`) | `403` not assigned / outside window, `404`, `409` already submitted |
| `PUT /api/exams/{exam_id}/save-progress` | `student` | `{ answers: { [question_id]: text } }` | `200` `{ saved: true, attempt_id }` | `404`, `409` already submitted |
| `POST /api/exams/{exam_id}/submit` | `student` | `{ answers: { [question_id]: text } }` | `200` `{ submitted: true, attempt_status, attempt_id }` (auto-grades MCQ & True/False) | `404`, `409` already submitted |
| `POST /api/exams/attempts/{attempt_id}/evaluate` | `hod`, `professor` (own) | `{ evaluations: [{ question_id, marks_awarded, feedback }] }` | `200` updated `ExamAttempt` (`Evaluated`) | `400` exceeds max marks, `403`, `404` |
| `POST /api/exams/{exam_id}/publish-results` | `hod`, `professor` (own) | — | `200` `{ results_published: true, exam_id }` | `403`, `404` |

---

## 5. Existing SQLite Database Schema & Snapshot Row Counts

Source database: `campusdesk-demo/backend/data/campusdesk_erp.db` (preserved untouched as migration source/backup).  
Library PDF storage: `campusdesk-demo/backend/data/library_pdfs/` (contains 1 file: `seed_algorithms_guide.pdf`, 639 bytes).

| # | Table Name | Snapshot Rows | Primary Key | Key Constraints & Indexes |
| --- | --- | ---: | --- | --- |
| 1 | `departments` | 3 | `id` | `UNIQUE(code)`, `UNIQUE(name)` |
| 2 | `users` | 3 | `id` | `UNIQUE(username)`, `UNIQUE(email)`, `CHECK(role IN ...)`, `FK(department_id)`, `idx_users_role` |
| 3 | `user_sessions` | 2 | `token_hash` | `FK(user_id) CASCADE` |
| 4 | `student_profiles` | 1 | `id` | `UNIQUE(user_id)`, `UNIQUE(student_code)`, `CHECK(status IN ...)`, `FK(user_id)`, `FK(reviewed_by)` |
| 5 | `professor_profiles` | 1 | `id` | `UNIQUE(user_id)`, `UNIQUE(professor_code)`, `CHECK(status IN ...)`, `FK(user_id)`, `FK(reviewed_by)` |
| 6 | `profile_approval_history` | 0 | `id` | `CHECK(profile_type IN ...)`, `CHECK(action IN ...)`, `FK(actor_user_id)` |
| 7 | `courses` | 2 | `id` | `UNIQUE(code)`, `CHECK(status IN ...)`, `FK(department_id)`, `FK(professor_id)`, `idx_courses_professor` |
| 8 | `course_registrations` | 1 | `id` | `UNIQUE(course_id, student_id)`, `CHECK(status IN ...)`, `idx_course_reg_student` |
| 9 | `course_activities` | 1 | `id` | `FK(course_id)`, `FK(created_by)` |
| 10 | `activity_submissions` | 0 | `id` | `UNIQUE(activity_id, student_id)`, `CHECK(status IN ...)`, `FK(activity_id)`, `FK(student_id)`, `FK(graded_by)` |
| 11 | `library_books` | 1 | `id` | `FK(department_id)`, `FK(uploaded_by)` |
| 12 | `fee_assignments` | 2 | `id` | `CHECK(amount > 0)`, `CHECK(paid_amount >= 0)`, `CHECK(status IN ...)`, `idx_fees_student` |
| 13 | `payment_transactions` | 2 | `id` | `UNIQUE(receipt_number)`, `CHECK(amount > 0)`, `CHECK(status IN ...)`, `idx_payments_student` |
| 14 | `examinations` | 1 | `id` | `CHECK(duration_minutes > 0)`, `FK(course_id)`, `FK(created_by)` |
| 15 | `exam_assignments` | 1 | `id` | `UNIQUE(exam_id, student_id)`, `FK(exam_id)`, `FK(student_id)` |
| 16 | `exam_questions` | 3 | `id` | `CHECK(question_type IN ...)`, `CHECK(marks > 0)`, `FK(exam_id)` |
| 17 | `exam_attempts` | 1 | `id` | `UNIQUE(exam_id, student_id)`, `CHECK(status IN ...)`, `idx_exam_attempts_student` |
| 18 | `exam_answers` | 0 | `id` | `UNIQUE(attempt_id, question_id)`, `FK(attempt_id)`, `FK(question_id)` |
| 19 | `schema_migrations` | 1 | `version` | Replaced in SQL Server by EF Core `__EFMigrationsHistory` |

---

## 6. Baseline Test Coverage & Sandbox Results

- **Frontend HelpBot Loader Tests (`node --test tests/*.test.mjs`):** **3/3 PASSED** (verified in sandbox on Node v18.20.4).
- **Backend E2E Suite (`python3 tests/test_erp_e2e.py`):** Could not run against the system-installed Pydantic v1 (`fastapi 0.92.0`) in the sandbox because `exams.py` uses Pydantic v2 `Field(..., min_length=1)` on list types.

---

## 7. Source-to-Target Migration Mapping

| Legacy Component | Target Replacement |
| --- | --- |
| `campusdesk-demo/src/` (Vue 3 + Vite + JS) | `campusdesk-demo/frontend/src/` (Next.js App Router + React + TypeScript) |
| `campusdesk-demo/src/router/index.js` | `campusdesk-demo/frontend/src/app/**` + `PortalShell.tsx` role guards |
| `campusdesk-demo/src/services/api.js` | `campusdesk-demo/frontend/src/services/apiClient.ts` (`NEXT_PUBLIC_CAMPUSDESK_API_URL`) |
| `campusdesk-demo/src/services/authStore.js` | `campusdesk-demo/frontend/src/hooks/useAuth.tsx` |
| `campusdesk-demo/src/integrations/helpbot-loader.js` | `campusdesk-demo/frontend/src/services/helpbotLoader.ts` (isolated, optional, non-blocking) |
| `campusdesk-demo/src/styles/{theme,portal}.css` | `campusdesk-demo/frontend/src/styles/{theme,portal}.css` |
| `campusdesk-demo/backend/app/` (FastAPI + Python) | `campusdesk-demo/backend/src/CampusDesk.{Api,Infrastructure,Models}/` (ASP.NET Core 10, C#) |
| `campusdesk-demo/backend/migrations/001_initial_erp_schema.sql` | EF Core 10 Fluent API + `Migrations/20261204000000_InitialCampusDeskSchema.cs` |
| `campusdesk-demo/backend/data/campusdesk_erp.db` (SQLite) | Microsoft SQL Server (`CampusDeskDb`) + `CampusDesk.DataMigration` CLI utility (source SQLite preserved untouched) |
| `campusdesk-demo/backend/data/library_pdfs/` | Preserved under `campusdesk-demo/backend/data/library_pdfs/` (external to `public/` / `wwwroot/`) |
| `campusdesk-demo/backend/tests/test_erp_e2e.py` | `campusdesk-demo/backend/tests/CampusDesk.Tests/` (xUnit integration & unit tests) |
