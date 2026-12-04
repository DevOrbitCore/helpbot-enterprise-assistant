# Test CampusDesk — Role-Based Academic ERP & Contextual AI HelpBot Suite

CampusDesk is a modular, role-based Academic ERP system featuring **HOD**, **Professor**, and **Student** workspaces, persistent SQLite storage with versioned SQL migrations, backend-enforced RBAC, and an independent Shadow DOM **AI HelpBot** powered by the Google Gemini API with dynamic current-page analysis.

## Architecture Overview

| Service | Directory | Default Port | Responsibility |
| --- | --- | --- | --- |
| **CampusDesk ERP Frontend** | `campusdesk-demo/` | `5173` | Vue 3 + Vue Router 4 SPA with Pantone-inspired Orange & Red Enterprise theme, role-based navigation, default read mode, and dedicated add/edit/detail pages. |
| **CampusDesk ERP Backend** | `campusdesk-demo/backend/` | `8100` | FastAPI + SQLite (`PRAGMA foreign_keys = ON`), SQL migrations, PBKDF2-SHA256 password hashing, bearer session revocation, RBAC, and all academic workflows. |
| **HelpBot AI Service** | `helpbot-service/` | `8200` | Independent FastAPI + Shadow DOM Web Component (`<helpbot-assistant>`) with dynamic DOM page analysis, multi-page workflow continuity, and Gemini API Q&A. |

## Initial Demo Credentials (Seeded via `scripts/seed_erp.py`)

Demo accounts are created by `campusdesk-demo/backend/scripts/seed_erp.py` and stored as PBKDF2-SHA256 hashes in SQLite (never hardcoded in frontend code). Override default seed passwords using `SEED_HOD_PASSWORD`, `SEED_PROF_PASSWORD`, and `SEED_STUDENT_PASSWORD` in `campusdesk-demo/backend/.env`.

| Role | Username | Email | Initial Password | Access Scope |
| --- | --- | --- | --- | --- |
| **HOD** | `hod.admin` | `hod@campusdesk.edu` | `HodPass@2026` | Full administrative access: user CRUD, password resets, profile approvals/rejections/reopening, courses, library, fees, exams, and department dashboard. |
| **Professor** | `prof.navarro` | `elena.navarro@campusdesk.edu` | `ProfPass@2026` | Own profile workflow, course & Q&A activity CRUD, submission grading, library PDF uploads, student fee assignment, online exam creation, evaluation, and result publishing. |
| **Student** | `stu.mayachen` | `maya.chen@campusdesk.edu` | `StudentPass@2026` | Own profile edit & Submit to Office, course registration & Q&A submission, read-only library PDF viewer/download, fee dashboard & simulated payment gateway, online exams & released results. |

## Local Setup & Running All 3 Services

### 1. Start the CampusDesk Academic ERP Backend (Port `8100`)

```bash
cd campusdesk-demo/backend
cp .env.example .env
pip install -r requirements.txt
python3 scripts/seed_erp.py
python3 scripts/run_erp.py
```

### 2. Start the HelpBot AI Service (Port `8200`)

```bash
cd helpbot-service
cp .env.example .env
# Edit .env and set HELPBOT_GEMINI_API_KEY=<your_real_gemini_key>
# (Or set HELPBOT_AI_PROVIDER=mock for offline deterministic testing)
pip install -r requirements.txt
python3 scripts/run_dev.py
```

### 3. Start the CampusDesk ERP Frontend (Port `5173`)

```bash
cd campusdesk-demo
cp .env.example .env.local
npm install
npm run dev
```

Open `http://127.0.0.1:5173` in your browser at 100% zoom and sign in using any of the seeded role accounts above.

## Running Automated Verification Tests

```bash
# 1. Academic ERP Backend End-to-End Suite (Auth, RBAC, All Role Workflows, HelpBot Guardrails)
cd campusdesk-demo/backend
python3 tests/test_erp_e2e.py

# 2. Frontend HelpBot Loader & Context Unit Tests
cd campusdesk-demo
npm test

# 3. HelpBot Backend Tests (requires pytest + sqlalchemy from helpbot-service/requirements.txt)
cd helpbot-service
pytest
```
