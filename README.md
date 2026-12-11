# CampusDesk — Role-Based Academic ERP & Contextual AI HelpBot Suite

CampusDesk is a modular, role-based Academic ERP system featuring **HOD**, **Professor**, and **Student** workspaces, persistent SQLite storage with versioned SQL migrations, backend-enforced RBAC, and an independent Shadow DOM **AI HelpBot** powered by the Google Gemini API with dynamic current-page analysis.

---

## Architecture Overview

CampusDesk runs as **three independent local services**. All three must be running simultaneously for the full experience (though the ERP portal remains functional even if HelpBot is offline).

| Service | Directory | Default Port | Responsibility |
| --- | --- | --- | --- |
| **CampusDesk ERP Frontend** | `campusdesk-demo/` | `5173` | Vue 3 + Vue Router 4 SPA with Pantone-inspired Orange & Red Enterprise theme, role-based navigation, default read mode, and dedicated add/edit/detail pages. |
| **CampusDesk ERP Backend** | `campusdesk-demo/backend/` | `8100` | FastAPI + SQLite (`PRAGMA foreign_keys = ON`), SQL migrations, PBKDF2-SHA256 password hashing, bearer session revocation, RBAC, and all academic workflows. |
| **HelpBot AI Service** | `helpbot-service/` | `8200` | Independent FastAPI + Shadow DOM Web Component (`<helpbot-assistant>`) with dynamic DOM page analysis, multi-page workflow continuity, and Gemini API Q&A. |

HelpBot also supports optional persistent GitHub codebase indexing, with separate storage and
incremental synchronization. See [`helpbot-service/README.md`](helpbot-service/README.md#persistent-github-codebase-intelligence)
for GitHub setup, manual sync, webhook configuration, API endpoints, and troubleshooting.

---

## Project Folder Structure

Before running any commands, verify your local repository matches this layout. Always pay attention to **which folder** each terminal is in.

```text
helpbot-enterprise-assistant/            <-- Repository Root (e.g., D:\Projects\helpbot-enterprise-assistant)
├── README.md
├── campusdesk-demo/                     <-- [Terminal 3] Vue 3 Frontend (Port 5173)
│   ├── .env.example                     <-- Copy this to .env.local
│   ├── package.json
│   ├── vite.config.js
│   ├── src/
│   │   ├── App.vue
│   │   ├── router/
│   │   ├── services/
│   │   └── integrations/
│   └── backend/                         <-- [Terminal 1] ERP Backend (Port 8100)
│       ├── .env.example                 <-- Copy this to .env
│       ├── requirements.txt
│       ├── data/                        <-- SQLite database (campusdesk_erp.db) created here
│       ├── scripts/
│       │   ├── seed_erp.py
│       │   └── run_erp.py
│       └── tests/
│           └── test_erp_e2e.py
└── helpbot-service/                     <-- [Terminal 2] HelpBot AI Service (Port 8200)
    ├── .env.example                     <-- Copy this to .env
    ├── requirements.txt
    ├── scripts/
    │   └── run_dev.py
    └── tests/
```

---

## Prerequisites

Ensure the following tools are installed on your machine before starting:

- **Python 3.10+** — Verify with `python --version` (or `python3 --version` on macOS/Linux)
- **Node.js 18+ & npm** — Verify with `node -v` and `npm -v`
- **Git** — Verify with `git --version`
- **Google Gemini API Key** *(Optional)* — Required for live AI responses in HelpBot. If you do not have one, you can run HelpBot in offline `mock` mode.

---

## Step-by-Step Local Setup (Beginner Friendly)

You will need **three separate terminal windows** open at the same time—one for each service. Start from the **repository root** (`helpbot-enterprise-assistant/`) in each terminal.

### Step 1: Start the CampusDesk ERP Backend (Port `8100`)

Open **Terminal 1** at the repository root.

#### Windows (Command Prompt / CMD)
```bat
cd campusdesk-demo\backend
python -m venv .venv
.venv\Scripts\activate.bat
copy .env.example .env
pip install -r requirements.txt
python scripts\seed_erp.py
python scripts\run_erp.py
```

#### Windows (PowerShell)
```powershell
cd campusdesk-demo\backend
python -m venv .venv
.\.venv\Scripts\Activate.ps1
Copy-Item .env.example .env
pip install -r requirements.txt
python scripts\seed_erp.py
python scripts\run_erp.py
```

#### macOS / Linux
```bash
cd campusdesk-demo/backend
python3 -m venv .venv
source .venv/bin/activate
cp .env.example .env
pip install -r requirements.txt
python3 scripts/seed_erp.py
python3 scripts/run_erp.py
```

**Success Check:** You should see `Uvicorn running on http://127.0.0.1:8100`. Leave this terminal open.

---

### Step 2: Start the HelpBot AI Service (Port `8200`)

Open **Terminal 2** at the repository root.

#### Windows (Command Prompt / CMD)
```bat
cd helpbot-service
python -m venv .venv
.venv\Scripts\activate.bat
copy .env.example .env
pip install -r requirements.txt
```

#### Windows (PowerShell)
```powershell
cd helpbot-service
python -m venv .venv
.\.venv\Scripts\Activate.ps1
Copy-Item .env.example .env
pip install -r requirements.txt
```

#### macOS / Linux
```bash
cd helpbot-service
python3 -m venv .venv
source .venv/bin/activate
cp .env.example .env
pip install -r requirements.txt
```

**Configure `.env` before starting:**  
Open `helpbot-service/.env` in any text editor (e.g., `notepad .env` on Windows) and set **one** of the following:
- **Live Gemini AI:** `HELPBOT_GEMINI_API_KEY=<your_real_gemini_api_key>`
- **Offline Testing (No API key needed):** `HELPBOT_AI_PROVIDER=mock`

Save the file, then start the HelpBot server:
```bash
python scripts/run_dev.py
```
*(Use `python3 scripts/run_dev.py` on macOS/Linux.)*

**Success Check:** You should see `Uvicorn running on http://127.0.0.1:8200`. Leave this terminal open.

---

### Step 3: Start the CampusDesk ERP Frontend (Port `5173`)

Open **Terminal 3** at the repository root.

#### Windows (Command Prompt / CMD)
```bat
cd campusdesk-demo
copy .env.example .env.local
npm install
npm run dev
```

#### Windows (PowerShell)
```powershell
cd campusdesk-demo
Copy-Item .env.example .env.local
npm install
npm run dev
```

#### macOS / Linux
```bash
cd campusdesk-demo
cp .env.example .env.local
npm install
npm run dev
```

**Success Check:** Vite will display `Local: http://127.0.0.1:5173/`.

Open **`http://127.0.0.1:5173`** in your browser at 100% zoom and sign in using the demo credentials below.

---

## Initial Demo Credentials

Demo accounts are created by `campusdesk-demo/backend/scripts/seed_erp.py` and stored as PBKDF2-SHA256 hashes in SQLite (never hardcoded in frontend code). You can override the default seed passwords using `SEED_HOD_PASSWORD`, `SEED_PROF_PASSWORD`, and `SEED_STUDENT_PASSWORD` in `campusdesk-demo/backend/.env`.

| Role | Username | Email | Initial Password | Access Scope |
| --- | --- | --- | --- | --- |
| **HOD** | `hod.admin` | `hod@campusdesk.edu` | `HodPass@2026` | Full administrative access: user CRUD, password resets, profile approvals/rejections/reopening, courses, library, fees, exams, and department dashboard. |
| **Professor** | `prof.navarro` | `elena.navarro@campusdesk.edu` | `ProfPass@2026` | Own profile workflow, course & Q&A activity CRUD, submission grading, library PDF uploads, student fee assignment, online exam creation, evaluation, and result publishing. |
| **Student** | `stu.mayachen` | `maya.chen@campusdesk.edu` | `StudentPass@2026` | Own profile edit & Submit to Office, course registration & Q&A submission, read-only library PDF viewer/download, fee dashboard & simulated payment gateway, online exams & released results. |

---

## Running Automated Verification Tests

Open a **4th terminal** (with virtual environments activated where required) to run the test suites:

### 1. Academic ERP Backend End-to-End Suite
Tests Auth, RBAC, all role workflows, and HelpBot guardrails.
```bash
cd campusdesk-demo/backend
# Activate .venv first
python tests/test_erp_e2e.py
```

### 2. Frontend HelpBot Loader & Context Unit Tests
```bash
cd campusdesk-demo
npm test
```

### 3. HelpBot Backend Tests
Requires `pytest` and `sqlalchemy` from `helpbot-service/requirements.txt`.
```bash
cd helpbot-service
# Activate .venv first
pytest
```

---

## Release-candidate build workflow

`.github/workflows/release-candidate-build.yml` runs only when a pull request targeting `release-candidate` is closed as merged. It checks out the latest `release-candidate` branch state, builds and tests the CampusDesk frontend, checks the CampusDesk backend Python sources, and runs the HelpBot backend test suite. Python backends have no separate production build command in this repository.

`.github/workflows/auto-merge-release-candidate.yml` enables GitHub auto-merge for non-draft pull requests targeting `release-candidate`. Auto-merge waits for the repository's configured merge requirements; require code-review approvals and status checks in branch protection or a ruleset, and enable **Allow auto-merge** in repository settings. The workflow does not bypass those requirements or run pull-request code.

The release-candidate build workflow uses Node.js 22 and Python 3.11, and runs these commands from the indicated directories:

| Directory | Commands |
| --- | --- |
| `campusdesk-demo/` | `npm ci --legacy-peer-deps`, `npm run build`, `npm test` |
| `campusdesk-demo/backend/` | `python -m compileall -q app scripts` |
| `helpbot-service/` | `python -m venv "$RUNNER_TEMP/helpbot-venv"`, `"$RUNNER_TEMP/helpbot-venv/bin/python" -m pip install -r requirements.txt`, `"$RUNNER_TEMP/helpbot-venv/bin/python" -m pytest -v` |

No API keys or other repository secrets are required. The npm legacy peer-resolution flag is needed because the committed lockfile pairs Vite 8 with a Vue plugin that declares peer support only through Vite 6; the locked combination builds successfully with this flag. The documented ERP end-to-end script is not run by this workflow because its final HelpBot check currently fails to import `app.providers` after loading the ERP's separate top-level `app` package. To inspect a run or diagnose a failure, open the repository's **Actions** tab, select **Release Candidate Build**, and open the failed run; each dependency installation, build, and test suite has its own named step and reports its command output. A failed install, frontend build, source compilation, or test suite fails the workflow. Verify the step's working directory and dependency file if an install fails, or use the failing command's first error and traceback to diagnose a build or test failure.

---

## Troubleshooting & Common Issues

### 1. `The system cannot find the file specified` when copying `.env.example`
- **Cause:** You ran `copy .env.example .env` from the repository root (`helpbot-enterprise-assistant/`) instead of inside the specific service folder.
- **Fix:** Check your terminal path. Each service has its own `.env.example`:
  - ERP Backend: `campusdesk-demo/backend/.env.example` → copy to `.env`
  - HelpBot Service: `helpbot-service/.env.example` → copy to `.env`
  - ERP Frontend: `campusdesk-demo/.env.example` → copy to `.env.local`

### 2. Do NOT run `npm audit fix --force` in `campusdesk-demo/`
- **Cause:** Running `npm audit fix --force` upgrades Vite to a breaking major version (e.g., Vite 8) that conflicts with `@vitejs/plugin-vue@5.x`.
- **Fix:** If you already ran it and encounter Vite plugin errors, reset your dependencies:
  ```bash
  cd campusdesk-demo
  git checkout -- package.json package-lock.json
  npm install
  ```

### 3. PowerShell blocks `.venv\Scripts\Activate.ps1` (`ExecutionPolicy` error)
- **Cause:** Windows PowerShell restricts local script execution by default.
- **Fix:** Either switch to **Command Prompt (`cmd`)** and use `.venv\Scripts\activate.bat`, or allow scripts for the current PowerShell session:
  ```powershell
  Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
  .\.venv\Scripts\Activate.ps1
  ```

### 4. Header shows `HelpBot Offline (Portal Active)`
- **Cause:** The HelpBot service on port `8200` is not running, or `VITE_HELPBOT_API_URL` in `campusdesk-demo/.env.local` does not match `http://127.0.0.1:8200`.
- **Fix:** Verify Terminal 2 (`helpbot-service`) is running without errors on port `8200`, then refresh the browser.

### 5. `Address already in use` / Port Conflict (`8100`, `8200`, or `5173`)
- **Cause:** Another process or an older terminal window is already using that port.
- **Fix:** Close any old running terminals, or find and stop the process using the port on Windows:
  ```bat
  netstat -ano | findstr :8100
  taskkill /PID <PID_NUMBER> /F
  ```

### 6. Login fails with demo credentials
- **Cause:** The SQLite database was not seeded before starting the backend.
- **Fix:** Stop the ERP backend (`Ctrl + C`), run `python scripts/seed_erp.py` inside `campusdesk-demo/backend/`, and restart `python scripts/run_erp.py`.

### 7. Vue Compiler Error (`Invalid end tag` or template syntax error)
- **Cause:** A mismatched HTML tag in a `.vue` file (e.g., closing a `<button>` with `</span>`).
- **Fix:** Check the exact file and line number printed in the Vite overlay, ensure every opening tag matches its closing tag, and save the file to trigger hot-reload.


