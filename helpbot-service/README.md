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