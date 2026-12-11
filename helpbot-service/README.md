# HelpBot Standalone Service

HelpBot is an independently runnable, embeddable AI support assistant service consisting of:

1. **FastAPI Backend (`backend/app/`)**: Knowledge document ingestion, deterministic keyword retrieval baseline, provider-agnostic AI answering (`google-genai` Gemini SDK + offline `MockAIProvider`), and tenant/user-isolated SQLite conversation persistence.
2. **Embeddable Shadow DOM Widget (`widget/`)**: Browser-native `<helpbot-assistant>` Web Component served at `/widget/src/helpbot-widget.js`.

HelpBot has **zero dependency on CampusDesk** and can be embedded into any web application.

---

## Project Folder Structure

Verify you are inside the `helpbot-service/` directory before running any setup or server commands.

```text
helpbot-service/                         <-- Service Root (e.g., D:\Projects\helpbot-enterprise-assistant\helpbot-service)
├── README.md
├── .env.example                         <-- Copy this to .env before running
├── requirements.txt
├── backend/
│   └── app/                             <-- FastAPI application, ingestion, retrieval, AI providers, SQLite storage
├── widget/
│   └── src/
│       └── helpbot-widget.js            <-- Shadow DOM Web Component (<helpbot-assistant>)
├── scripts/
│   └── run_dev.py                       <-- Local development server entry point (Port 8200)
└── tests/                               <-- Pytest automated test suite
```

---

## Prerequisites

- **Python 3.10+** (Python 3.11 recommended) — Verify with `python --version` (or `python3 --version` on macOS/Linux)
- **pip** — Verify with `pip --version`
- **Google Gemini API Key** *(Optional)* — Required for live AI responses. You can run offline without a key using `MockAIProvider`.

---

## Step-by-Step Setup & Running Standalone

Open a terminal and navigate into the `helpbot-service` folder.

### Windows (Command Prompt / CMD)

```bat
cd helpbot-service
python -m venv .venv
.venv\Scripts\activate.bat
copy .env.example .env
pip install -r requirements.txt
python scripts\run_dev.py
```

### Windows (PowerShell)

```powershell
cd helpbot-service
py -3.11 -m venv .venv
.\.venv\Scripts\Activate.ps1
Copy-Item .env.example .env
pip install -r requirements.txt
python scripts\run_dev.py
```

### Linux / macOS

```bash
cd helpbot-service
python3 -m venv .venv
source .venv/bin/activate
cp .env.example .env
pip install -r requirements.txt
python3 scripts/run_dev.py
```

**Success Check:**
- The server starts and listens on **`http://127.0.0.1:8200`** by default.
- Verify the service status in your browser or with `curl` at `http://127.0.0.1:8200/api/ai/status`.
- Verify the widget script is served at `http://127.0.0.1:8200/widget/src/helpbot-widget.js`.

---

## Configuring `.env` & Running Without a Gemini API Key

Open `helpbot-service/.env` in any text editor (e.g., `notepad .env` on Windows) and choose one of the following modes:

| Mode | `.env` Setting | Behavior |
| --- | --- | --- |
| **Live Gemini AI** | `HELPBOT_GEMINI_API_KEY=<your_real_key>` | Connects to the Google Gemini API for live contextual answers. |
| **Offline Mock Mode** | `HELPBOT_AI_PROVIDER=mock` | Uses `MockAIProvider` for deterministic offline testing of grounded retrieval and chat persistence (no API key required). |
| **Unconfigured Startup** | Leave `HELPBOT_GEMINI_API_KEY` as placeholder | Starts gracefully without crashing; `GET /api/ai/status` returns `"ready": false`. |

Restart `run_dev.py` (`Ctrl + C`, then run again) after editing `.env`.

---

## Persistent GitHub Codebase Intelligence

Codebase indexing is an optional HelpBot extension. It reads a configured GitHub branch,
stores source chunks and project architecture in a separate SQLite index under
`data/codebase_index/`, and retrieves code evidence during relevant chat questions. It does
not replace the existing document/PDF ingestion, document retrieval, chat database, or AI
provider. The code index remains local and persists across service restarts.

### GitHub configuration

Create a GitHub token with only the required repository access:

- Open **GitHub Settings → Developer settings → Personal access tokens → Fine-grained tokens → Generate new token**.
- Select the resource owner and only the target repository; under **Repository permissions**, grant **Contents: Read-only** (Metadata access is included).
- Use a **fine-grained token (recommended)** for repository-scoped read-only access.
- **Classic token:** use the minimum `repo` scope needed for a private repository; classic tokens do not offer a read-only `repo` scope.

Set these values in `helpbot-service/.env`; never commit the token:

```dotenv
GITHUB_OWNER=your-organization-or-user
GITHUB_REPO=your-repository
GITHUB_BRANCH=release-candidate
GITHUB_TOKEN=your_read_only_token
CODEBASE_SYNC_ENABLED=true
CODEBASE_INDEX_PATH=./data/codebase_index
CODEBASE_WEBHOOK_SECRET=
```

Public repositories can omit `GITHUB_TOKEN`; private repositories require a token authorized
for the selected repository. `CODEBASE_SYNC_ENABLED` controls manual, startup, and webhook
synchronization. Startup synchronization begins in a background worker only when enabled and
the owner/repository are configured. Missing configuration leaves the ordinary chatbot
available. GitHub API authentication, rate-limit, missing-repository, and network failures
are reported in `/api/codebase/status` without exposing the token.

The indexer accepts Python, JavaScript/TypeScript, JSX/TSX, HTML, CSS, JSON, YAML, TOML, SQL,
Markdown, and text. It excludes generated/dependency/build directories, environment files,
credential/private-key files, binary/unsupported files, minified files, and files over 1 MB.
Common credential values in source are redacted before local indexing. By default, search uses
the local SQLite FTS5 index and does not transmit source or queries to an embedding service.
For semantic vector retrieval, opt in with `CODEBASE_EMBEDDINGS_ENABLED=true` and a valid
`HELPBOT_GEMINI_API_KEY`; redacted source chunks and sanitized queries are then sent to the
configured Gemini embedding model, and vectors are persisted in the separate local SQLite
index. Enable this before initial indexing where possible. If switched on later, missing
vectors are generated on the next search.

### Initial indexing and manual synchronization

After starting HelpBot, a user with the `admin` role can request a sync.
The development identity adapter is enabled by default; production deployments must replace
it with verified server-side authentication before exposing management endpoints.

Windows CMD:

```bat
curl.exe -X POST http://127.0.0.1:8200/api/codebase/sync -H "X-HelpBot-Tenant-Id: campusdesk-dev" -H "X-HelpBot-User-Id: codebase-admin" -H "X-HelpBot-User-Role: admin"
```

PowerShell:

```powershell
Invoke-RestMethod -Method Post -Uri http://127.0.0.1:8200/api/codebase/sync -Headers @{"X-HelpBot-Tenant-Id"="campusdesk-dev"; "X-HelpBot-User-Id"="codebase-admin"; "X-HelpBot-User-Role"="admin"}
```

The endpoint returns `202 Accepted`; the index is built asynchronously. Check progress:

```text
GET http://127.0.0.1:8200/api/codebase/status
GET http://127.0.0.1:8200/api/codebase/structure
GET http://127.0.0.1:8200/api/codebase/files
GET http://127.0.0.1:8200/api/codebase/search?q=authentication
```

The status response reports the repository, branch, last indexed commit, sync state, errors,
and indexed file/chunk counts. Structure, files, and search endpoints require an authenticated
HelpBot identity. Source/file listings do not return credentials or raw file contents.

### Incremental sync and GitHub push webhook

Each sync reads the latest commit and repository tree, then compares Git blob SHAs against the
last successfully indexed tree. It fetches only added/modified eligible files, drops deleted
files and their FTS chunks, recognizes same-SHA renames where possible, and commits updated
chunks, architecture memory, and the new commit SHA in one SQLite transaction. If a sync
fails, the previous successful commit/index remains available and a later sync can retry.
Multiple webhook pushes are coalesced into a follow-up background pass; chat requests do not
wait for the GitHub job.

To enable webhook sync:

1. Generate a long random webhook secret and set `CODEBASE_WEBHOOK_SECRET` in `.env`.
2. Restart HelpBot and expose the service over HTTPS through your normal reverse proxy.
3. In the GitHub repository, add a webhook targeting `https://your-host/api/codebase/webhook`.
4. Choose **application/json**, enter the same secret, and subscribe to **push** events.

The endpoint verifies GitHub's `X-Hub-Signature-256` HMAC before parsing the event, ignores
non-push events and pushes to other branches, and returns quickly after queuing work. Do not
expose the development identity adapter or this service directly to an untrusted network.

### Troubleshooting and tests

- **Not configured:** set `GITHUB_OWNER` and `GITHUB_REPO`; the sync endpoint will otherwise remain unavailable.
- **401/403:** verify the token has read access to that exact repository and that it is not expired; repeated API rate-limit errors are shown in status.
- **404:** check owner, repository, branch spelling, and token access (GitHub may conceal private repositories as 404).
- **Sync error:** inspect `last_error` in `/api/codebase/status`, correct connectivity/configuration, then request sync again.
- **Webhook 401:** verify the webhook secret and signature; GitHub signs the exact raw request body.
- **No code result:** check the indexed file list and ensure the relevant file type is supported and below the size limit.

Run the backend suite from `helpbot-service/`:

```bash
python -m pytest -v
```

Focused codebase tests also run with `python -m pytest -v tests/test_codebase_intelligence.py`.

---

## Supported Baseline Document Formats

- **Supported:** `.pdf`, `.docx`, `.md`, `.html`/`.htm`, `.txt`, `.vtt`, `.srt`
- **Not Implemented in Baseline:** Image ingestion (PNG/JPEG), semantic/vector search, video tutorial playback cards, and voice interaction are reserved for student assignments (see `../docs/feature-roadmap.md`).

---

## Running Automated Tests

Ensure your `.venv` virtual environment is activated inside `helpbot-service/`, then run:

```bash
cd helpbot-service
pytest -v
```

---

## Troubleshooting & Common Issues

### 1. `The system cannot find the file specified` when copying `.env.example`
- **Cause:** You ran `copy .env.example .env` from the parent repository root instead of inside `helpbot-service/`.
- **Fix:** Run `cd helpbot-service` first, then run the copy command.

### 2. PowerShell blocks `.venv\Scripts\Activate.ps1` (`ExecutionPolicy` error)
- **Cause:** Windows PowerShell restricts local script execution by default.
- **Fix:** Either use **Command Prompt (`cmd`)** with `.venv\Scripts\activate.bat`, or allow scripts for the current PowerShell session:
  ```powershell
  Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
  .\.venv\Scripts\Activate.ps1
  ```

### 3. `py -3.11` is not recognized on Windows
- **Cause:** Python 3.11 is not installed via the Windows `py` launcher, or another Python 3.10+ version is your default.
- **Fix:** Use `python -m venv .venv` instead of `py -3.11 -m venv .venv`.

### 4. `GET /api/ai/status` returns `"ready": false`
- **Cause:** `HELPBOT_GEMINI_API_KEY` is missing or still set to the placeholder value, and `HELPBOT_AI_PROVIDER` is not set to `mock`.
- **Fix:** Add a valid Gemini API key to `helpbot-service/.env`, or set `HELPBOT_AI_PROVIDER=mock` for offline testing, then restart the server.

### 5. `Address already in use` on Port `8200`
- **Cause:** Another instance of HelpBot (or another app) is already using port `8200`.
- **Fix:** Close the existing terminal, or find and stop the process on Windows:
  ```bat
  netstat -ano | findstr :8200
  taskkill /PID <PID_NUMBER> /F
  ```

### 6. `pytest` is not recognized
- **Cause:** The virtual environment is not activated, or `requirements.txt` was not installed inside `.venv`.
- **Fix:** Activate `.venv` and run `pip install -r requirements.txt` before running `pytest -v`.