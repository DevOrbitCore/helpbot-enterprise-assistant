# HelpBot — Standalone AI Support Assistant

HelpBot is an independently runnable, embeddable AI support assistant service. It provides a FastAPI backend, a browser-native Shadow DOM widget, document-based knowledge retrieval, AI-powered responses, and tenant/user-isolated conversation persistence.

HelpBot has **zero runtime dependency on CampusDesk or any other ERP application**. It can run independently or be embedded into any web application.

## Key Features

- **Standalone FastAPI Backend:** Provides APIs for chat, document ingestion, retrieval, AI provider management, and codebase intelligence.
- **Embeddable Shadow DOM Widget:** Browser-native `<helpbot-assistant>` Web Component that can be integrated into other applications.
- **Document Knowledge Retrieval:** Supports PDF, DOCX, Markdown, HTML, TXT, VTT, and SRT documents.
- **Provider-Agnostic AI:** Supports Google Gemini through the `google-genai` SDK and offline deterministic `MockAIProvider`.
- **Conversation Persistence:** SQLite-based tenant and user-isolated conversation storage.
- **GitHub Codebase Intelligence:** Optional extension that indexes a configured GitHub repository branch and retrieves relevant source-code evidence during conversations.
- **Incremental Synchronization:** Updates the local codebase index using Git blob SHA comparisons.
- **Optional Semantic Retrieval:** Supports Gemini embeddings alongside local SQLite FTS5 search.
- **GitHub Webhook Synchronization:** Supports authenticated GitHub push webhooks for automatic index updates.

## Architecture Overview

HelpBot consists of two primary components and an optional codebase indexing extension.

| Component | Location | Responsibility |
|---|---|---|
| FastAPI Backend | `backend/app/` | APIs, document ingestion, retrieval, AI providers, and conversation persistence |
| Embeddable Widget | `widget/` | Shadow DOM-based browser Web Component |
| Development Scripts | `scripts/` | Local development server startup |
| Automated Tests | `tests/` | Backend and codebase intelligence tests |
| Codebase Index | `data/codebase_index/` | Separate persistent SQLite index for GitHub source code |

### Project Folder Structure

Verify that you are inside the `helpbot-service/` directory before running setup or server commands.

```text
helpbot-service/
│
├── README.md
├── .env.example
├── .env
├── requirements.txt
│
├── backend/
│   └── app/
│       └── FastAPI application, ingestion, retrieval,
│           AI providers, and SQLite storage
│
├── widget/
│   └── src/
│       └── helpbot-widget.js
│
├── scripts/
│   └── run_dev.py
│
├── tests/
│   └── Automated backend and codebase tests
│
└── data/
    └── codebase_index/
        └── Local persistent codebase index
```

The codebase index directory is created when codebase indexing is used.

## Prerequisites

- Python 3.10 or later (Python 3.11 recommended).
- pip.
- Google Gemini API key (optional; required for live Gemini responses and Gemini embeddings).
- GitHub fine-grained personal access token (optional; required for private repositories).
- Internet connectivity when using GitHub synchronization or live AI services.

Verify Python and pip:

```bash
python --version
pip --version
```

---

## Quick Run — Developers and Testers

The repository provides a root-level `start-dev.ps1` launcher to simplify local development setup and startup.

This is the recommended workflow for developers and testers who want to start the complete development environment without manually opening terminals and executing individual service commands.

### 1. Start the Complete Development Environment

Open PowerShell in the repository root directory:

```powershell
.\start-dev.ps1
```

The launcher automatically handles initial setup and starts the development services in separate CMD windows.

### 2. What Happens During the First Run?

On the first execution, the launcher:

1. Checks the required development tools.
2. Creates the Python virtual environment for the CampusDesk ERP backend.
3. Creates the Python virtual environment for HelpBot.
4. Copies environment templates when configuration files are missing.
5. Installs ERP backend dependencies.
6. Installs HelpBot dependencies.
7. Initializes the CampusDesk ERP database if it does not already exist.
8. Installs frontend dependencies using the project's lockfile.
9. Starts all development services.

### 3. What Happens During Subsequent Runs?

On subsequent executions:

- Completed initial setup is skipped.
- Python dependencies are not reinstalled.
- Frontend dependencies are not reinstalled.
- The existing ERP database is not reseeded.
- All development services are started directly.

The launcher uses the `.dev-setup-complete` marker file in the repository root to identify completed setup.

### 4. Development Service URLs

| Service | Local URL |
|---|---|
| CampusDesk ERP Frontend | http://127.0.0.1:5173 |
| CampusDesk ERP Backend | http://127.0.0.1:8100 |
| HelpBot AI Service | http://127.0.0.1:8200 |

### 5. Running HelpBot Independently

HelpBot does not require CampusDesk to be running.

If you only want to develop or test HelpBot, start it independently from its service directory.

Open a separate terminal:

```powershell
cd helpbot-service
.\.venv\Scripts\python.exe scripts\run_dev.py
```

This starts only the HelpBot service on:

```text
http://127.0.0.1:8200
```

### 6. Re-running Initial Setup

If dependencies or environment setup need to be refreshed, delete the following marker file from the repository root:

```text
.dev-setup-complete
```

Then execute:

```powershell
.\start-dev.ps1
```

The launcher performs initial setup again.

Existing environment files are preserved, and an existing ERP database is not reseeded.

### Important Notes

- Run `start-dev.ps1` from the repository root, not from `helpbot-service/`.
- Keep the launcher and service terminals open while testing.
- Use `Ctrl + C` in the launcher terminal to stop the launcher and its managed service processes.
- The launcher starts the complete development environment. Use the independent startup command when testing only HelpBot.
- Do not commit `.env`, `.env.local`, API keys, GitHub tokens, or local database files.

---

## Step-by-Step Local Setup — Standalone HelpBot

Use this section when setting up or running HelpBot without the root-level project launcher.

### 1. Navigate to the HelpBot Service Directory

```bash
cd helpbot-service
```

All subsequent commands in this section should be executed from this directory.

### 2. Create a Virtual Environment

**Windows CMD**

```cmd
python -m venv .venv
```

**Windows PowerShell**

```powershell
python -m venv .venv
```

**Linux / macOS**

```bash
python3 -m venv .venv
```

### 3. Activate the Virtual Environment

**Windows CMD**

```cmd
.venv\Scripts\activate.bat
```

**Windows PowerShell**

```powershell
.\.venv\Scripts\Activate.ps1
```

If PowerShell blocks script execution, run:

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
.\.venv\Scripts\Activate.ps1
```

**Linux / macOS**

```bash
source .venv/bin/activate
```

### 4. Configure Environment Variables

**Windows CMD**

```cmd
copy .env.example .env
```

**Windows PowerShell**

```powershell
Copy-Item .env.example .env
```

**Linux / macOS**

```bash
cp .env.example .env
```

If `.env` already exists, preserve it and update the required settings rather than overwriting your configuration.

### 5. Install Dependencies

```bash
python -m pip install --upgrade pip
pip install -r requirements.txt
```

### 6. Start the HelpBot Service

```bash
python scripts/run_dev.py
```

The development server listens on:

```text
http://127.0.0.1:8200
```

## Verify the Installation

After starting the server, verify the following endpoints.

| Endpoint | Purpose |
|---|---|
| `http://127.0.0.1:8200/api/ai/status` | Check AI provider readiness |
| `http://127.0.0.1:8200/widget/src/helpbot-widget.js` | Verify widget JavaScript delivery |
| `http://127.0.0.1:8200/api/codebase/status` | Check optional codebase indexing status |

The codebase endpoint is relevant only when the codebase intelligence extension is configured.

---

## AI Provider Configuration

HelpBot supports live Gemini responses and offline mock responses.

Open `helpbot-service/.env` and configure one of the following modes.

### Mode 1: Live Gemini AI

```env
HELPBOT_GEMINI_API_KEY=your_real_gemini_api_key
```

Use a valid Gemini API key to enable live AI responses.

### Mode 2: Offline Mock Mode

```env
HELPBOT_AI_PROVIDER=mock
```

Mock mode provides deterministic offline responses for testing retrieval and conversation persistence. No Gemini API key is required.

### Mode 3: Unconfigured Startup

Leave the Gemini API key unset or at its placeholder value.

The service can start without a configured live AI provider. The AI status endpoint reports:

```json
{
  "ready": false
}
```

Restart the service after changing `.env`.

---

## Embedding HelpBot into Another Application

HelpBot can be embedded into any application that can load JavaScript and communicate with the HelpBot API.

The widget is served from:

```text
http://127.0.0.1:8200/widget/src/helpbot-widget.js
```

Add the widget script and custom element to the host application's page:

```html
<script src="http://127.0.0.1:8200/widget/src/helpbot-widget.js"></script>

<helpbot-assistant></helpbot-assistant>
```

Configure the widget's API connection according to the supported configuration in `widget/src/helpbot-widget.js`.

### Integration Considerations

- Configure the correct HelpBot API base URL for the target environment.
- Ensure the host application's origin is permitted by the backend's CORS configuration.
- Supply a verified tenant and user identity through the application's approved authentication integration.
- Do not rely on development identity headers for production authentication.
- Use HTTPS for production deployments.

The widget uses Shadow DOM to isolate its internal UI and styles from the host application's page.

---

## Optional Extension: Persistent GitHub Codebase Intelligence

Codebase Intelligence is an optional HelpBot extension. It indexes a configured GitHub repository branch and stores source-code chunks and project architecture information in a separate local SQLite database.

It supplements the existing document ingestion and retrieval system. It does not replace:

- PDF and document ingestion.
- Existing knowledge retrieval.
- Conversation persistence.
- AI provider configuration.

The codebase index remains local and persists across HelpBot restarts.

### 1. Create a GitHub Fine-Grained Token

1. Open GitHub Settings.
2. Navigate to Developer settings.
3. Open Personal access tokens → Fine-grained tokens.
4. Generate a new token.
5. Select the repository owner.
6. Restrict access to the required repository.
7. Grant **Contents: Read-only** permission.
8. Generate and securely store the token.

For private repositories, the token must be authorized to access the selected repository.

Public repositories can be indexed without a token, subject to GitHub API rate limits.

### 2. Configure GitHub Environment Variables

Add the following settings to `helpbot-service/.env`:

```env
GITHUB_OWNER=DevOrbitCoreTeam
GITHUB_REPO=helpbot-enterprise-assistant
GITHUB_BRANCH=release-candidate
GITHUB_TOKEN=your_read_only_token

CODEBASE_SYNC_ENABLED=true
CODEBASE_INDEX_PATH=./data/codebase_index
CODEBASE_WEBHOOK_SECRET=
```

Replace the repository owner, name, and branch if you want to index a different repository.

Never commit your GitHub token or `.env` file.

### 3. Optional Semantic Embeddings

By default, codebase search uses the local SQLite FTS5 full-text search index.

To enable semantic vector retrieval, configure:

```env
CODEBASE_EMBEDDINGS_ENABLED=true
HELPBOT_GEMINI_API_KEY=your_real_gemini_api_key
```

When enabled, redacted source chunks and sanitized search queries are sent to the configured Gemini embedding model. Generated vectors are stored in the separate local SQLite index.

Enable embeddings before the initial indexing where possible. If enabled later, missing vectors are generated during subsequent searches.

### 4. Initial Indexing

Start HelpBot:

```bash
python scripts/run_dev.py
```

The initial synchronization starts in a background worker when codebase synchronization is enabled and the repository owner and name are configured.

Alternatively, an authenticated administrator can manually request synchronization.

**Windows CMD**

```cmd
curl.exe -X POST http://127.0.0.1:8200/api/codebase/sync -H "X-HelpBot-Tenant-Id: campusdesk-dev" -H "X-HelpBot-User-Id: codebase-admin" -H "X-HelpBot-User-Role: admin"
```

**Windows PowerShell**

```powershell
Invoke-RestMethod `
  -Method Post `
  -Uri "http://127.0.0.1:8200/api/codebase/sync" `
  -Headers @{
    "X-HelpBot-Tenant-Id" = "campusdesk-dev"
    "X-HelpBot-User-Id" = "codebase-admin"
    "X-HelpBot-User-Role" = "admin"
  }
```

The endpoint returns `202 Accepted` when the synchronization job is queued. Indexing runs asynchronously.

The development identity adapter is enabled by default. These example headers are for local development and testing only.

### 5. Monitor Indexing

Use the following endpoints to monitor synchronization and inspect the indexed repository.

| Endpoint | Purpose |
|---|---|
| `GET /api/codebase/status` | Repository, branch, sync state, last indexed commit, errors, and index counts |
| `GET /api/codebase/structure` | Indexed project architecture |
| `GET /api/codebase/files` | Indexed file listing |
| `GET /api/codebase/search?q=authentication` | Search indexed source code |

Base URL:

```text
http://127.0.0.1:8200
```

Structure, file listing, and search endpoints require an authenticated HelpBot identity. File listings do not expose raw source contents or credentials.

### Supported Source File Types

The codebase indexer supports:

- Python
- JavaScript and TypeScript
- JSX and TSX
- HTML and CSS
- JSON and YAML
- TOML
- SQL
- Markdown
- Plain text

The indexer excludes generated, dependency, and build directories; environment and credential files; private keys; binary and unsupported files; minified files; and files larger than 1 MB.

Common credential values are redacted before local indexing.

## Incremental Synchronization

Each synchronization compares the latest GitHub repository tree against the previously indexed tree.

The indexer:

1. Reads the latest repository commit and file tree.
2. Compares Git blob SHAs with the last successfully indexed version.
3. Fetches only added or modified eligible files.
4. Removes deleted files and their associated FTS chunks.
5. Recognizes same-SHA renames where possible.
6. Updates source chunks and architecture information.
7. Saves the new commit SHA in the same SQLite transaction.

If synchronization fails, the previous successful index remains available. A subsequent synchronization can retry the update.

Multiple webhook pushes are coalesced into a follow-up background synchronization pass. Chat requests do not wait for GitHub indexing jobs.

## GitHub Push Webhook Synchronization

GitHub webhooks can automatically trigger synchronization after a push.

### 1. Configure a Webhook Secret

Generate a long, random secret and configure it in `.env`:

```env
CODEBASE_WEBHOOK_SECRET=your_long_random_webhook_secret
```

Restart HelpBot after updating the environment variables.

### 2. Configure the GitHub Webhook

In the GitHub repository:

1. Open Settings → Webhooks.
2. Select Add webhook.
3. Set the payload URL to:

```text
https://your-host/api/codebase/webhook
```

4. Select `application/json`.
5. Enter the same secret configured in `.env`.
6. Subscribe to push events.
7. Save the webhook.

The webhook endpoint verifies GitHub's `X-Hub-Signature-256` HMAC against the raw request body. It ignores non-push events and pushes to other branches, then queues synchronization work.

**Security:** Expose the webhook through HTTPS and do not expose the development identity adapter or management endpoints directly to untrusted networks.

---

## Running Automated Tests

Run tests from the `helpbot-service/` directory with the virtual environment activated.

### Full Backend Test Suite

```bash
python -m pytest -v
```

### Focused Codebase Intelligence Tests

```bash
python -m pytest -v tests/test_codebase_intelligence.py
```

If pytest is not installed:

```bash
pip install -r requirements.txt
```

---

## Supported Baseline Document Formats

| Format | Extension |
|---|---|
| PDF | `.pdf` |
| Microsoft Word | `.docx` |
| Markdown | `.md` |
| HTML | `.html`, `.htm` |
| Plain text | `.txt` |
| WebVTT subtitles | `.vtt` |
| SubRip subtitles | `.srt` |

### Not Implemented in the Baseline

The following features are reserved for future student assignments, as documented in `../docs/feature-roadmap.md`:

- Image ingestion (PNG/JPEG).
- Semantic/vector search for the baseline document retrieval pipeline.
- Video tutorial playback cards.
- Voice interaction.

**Note:** Optional Gemini-based semantic embeddings for GitHub Codebase Intelligence are separate from the baseline document retrieval pipeline.

---

## Troubleshooting

### 1. `.env.example` Cannot Be Found

**Cause:** The command was executed from the repository root instead of `helpbot-service/`.

**Fix:**

```bash
cd helpbot-service
```

Then copy the environment file:

```cmd
copy .env.example .env
```

### 2. PowerShell Blocks Virtual Environment Activation

**Cause:** PowerShell execution policy prevents running the activation script.

**Fix:**

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
.\.venv\Scripts\Activate.ps1
```

Alternatively, use CMD:

```cmd
.venv\Scripts\activate.bat
```

### 3. `py -3.11` Is Not Recognized

**Cause:** Python 3.11 is not installed through the Windows Python launcher.

**Fix:** Use the installed Python version:

```bash
python -m venv .venv
```

Ensure it is Python 3.10 or later.

### 4. AI Status Returns `ready: false`

**Cause:** The Gemini API key is missing, invalid, or still set to its placeholder value, and mock mode is not configured.

**Fix:** Either configure a valid Gemini API key:

```env
HELPBOT_GEMINI_API_KEY=your_real_gemini_api_key
```

Or use offline mode:

```env
HELPBOT_AI_PROVIDER=mock
```

Restart the service after changing `.env`.

### 5. Port 8200 Is Already in Use

**Cause:** Another HelpBot instance or application is using port 8200.

**Fix — Windows:**

```cmd
netstat -ano | findstr :8200
```

Identify the process ID and stop it:

```cmd
taskkill /PID <PID_NUMBER> /F
```

### 6. `pytest` Is Not Recognized

**Cause:** The virtual environment is not activated or test dependencies are missing.

**Fix:**

```bash
python -m pip install -r requirements.txt
python -m pytest -v
```

### 7. GitHub Synchronization Is Not Available

**Cause:** GitHub repository configuration is missing or codebase synchronization is disabled.

**Fix:** Verify the following settings:

```env
GITHUB_OWNER=your_owner
GITHUB_REPO=your_repository
GITHUB_BRANCH=release-candidate
CODEBASE_SYNC_ENABLED=true
```

Restart HelpBot after updating `.env`.

### 8. GitHub Returns 401 or 403

**Cause:** The token is invalid, expired, or does not have access to the selected repository.

**Fix:** Verify the token's repository selection and Contents: Read-only permission.

### 9. GitHub Returns 404

**Cause:** The owner, repository, or branch name is incorrect, or GitHub cannot expose the private repository to the supplied token.

**Fix:** Check the repository configuration and token access.

### 10. Codebase Search Returns No Results

**Cause:** The relevant files may not have been indexed or may be excluded by the indexer's file filters.

**Fix:**

1. Check `/api/codebase/status`.
2. Check `/api/codebase/files`.
3. Confirm that the file extension is supported.
4. Confirm that the file is below the size limit.
5. Request another synchronization if needed.

---

## Security and Production Deployment

Before deploying HelpBot to a production environment:

- Replace the development identity adapter with verified server-side authentication.
- Enforce tenant and user authorization on protected endpoints.
- Never trust client-supplied identity headers as production authentication.
- Keep API keys, GitHub tokens, and webhook secrets outside source control.
- Use HTTPS for external communication.
- Configure appropriate CORS origins.
- Restrict access to codebase synchronization and management endpoints.
- Review logging and error handling to ensure credentials are never exposed.
- Use persistent storage and appropriate backup policies for SQLite data.

## Independence and Integration

HelpBot is a standalone service and can be deployed independently of any host application.

CampusDesk is one possible integration environment, not a required dependency.

Other ERP systems, CRM applications, internal portals, and web applications can integrate HelpBot through its API and embeddable Web Component.

| Item | Value |
|---|---|
| Service Root | `helpbot-service/` |
| Development Entry Point | `scripts/run_dev.py` |
| Default Development URL | `http://127.0.0.1:8200` |
| Widget Entry Point | `widget/src/helpbot-widget.js` |
| AI Status Endpoint | `/api/ai/status` |
| Optional Codebase Status | `/api/codebase/status` |

**HelpBot is independently runnable, reusable, and embeddable across different applications.**