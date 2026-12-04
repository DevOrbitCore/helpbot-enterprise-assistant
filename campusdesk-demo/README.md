# CampusDesk Academic ERP — Local Windows Setup Guide (CMD)

CampusDesk is an independent, ERP-aligned Academic Management application built with:

- **Frontend:** Next.js App Router, React, TypeScript (`campusdesk-demo/frontend/`, port `3000`)
- **Backend:** ASP.NET Core Web API, C#, .NET 10 (`campusdesk-demo/backend/`, port `8100`)
- **Database:** Microsoft SQL Server / LocalDB with Entity Framework Core 10 (`CampusDeskDb`)

> **HelpBot Boundary:** `helpbot-service/` is a completely independent project and service. CampusDesk does not require HelpBot to be running or installed. An optional, isolated client-side adapter (`frontend/src/services/helpbotLoader.ts`) degrades silently if HelpBot is offline.

---

## 1. Prerequisites (Windows CMD)

Install the following tools on Windows, then open **Command Prompt (`cmd.exe`)** and verify each one:

```cmd
git --version
node --version
npm --version
dotnet --version
dotnet ef --version
sqllocaldb info
```

Expected requirements:
- **Node.js 20+** and **npm 10+**
- **.NET 10 SDK** (`dotnet --version` -> `10.0.x`)
- **EF Core CLI tool** (install if missing):
  ```cmd
  dotnet tool install --global dotnet-ef
  ```
- **SQL Server LocalDB** (included with SQL Server Express / Visual Studio) or **SQL Server Express / Developer Edition**

---

## 2. Clone or Extract Repository

```cmd
git clone https://github.com/DevOrbitCore/helpbot-enterprise-assistant.git
cd /d C:\path\to\helpbot-enterprise-assistant\campusdesk-demo
```

---

## 3. Configure SQL Server LocalDB & Database Connection

Ensure LocalDB is started:

```cmd
sqllocaldb start MSSQLLocalDB
sqllocaldb info MSSQLLocalDB
```

The default connection string configured under `ConnectionStrings:DefaultConnection` in `backend\src\CampusDesk.Api\appsettings.json` is:

```text
Server=(localdb)\MSSQLLocalDB;Database=CampusDeskDb;Trusted_Connection=True;MultipleActiveResultSets=True;TrustServerCertificate=True
```

To override secrets or connection strings locally without editing tracked files, set environment variables in CMD before starting the API:

```cmd
set ConnectionStrings__DefaultConnection=Server=(localdb)\MSSQLLocalDB;Database=CampusDeskDb;Trusted_Connection=True;MultipleActiveResultSets=True;TrustServerCertificate=True
set Security__SecretKey=your-local-dev-secret-key-at-least-32-characters
```

---

## 4. Restore Backend, Apply EF Core Migrations, and Run API (Port 8100)

```cmd
cd /d C:\path\to\helpbot-enterprise-assistant\campusdesk-demo\backend
dotnet restore CampusDesk.sln
dotnet ef database update --project src\CampusDesk.Infrastructure --startup-project src\CampusDesk.Api
```

Start the ASP.NET Core Web API on port `8100`:

```cmd
dotnet run --project src\CampusDesk.Api --urls http://localhost:8100
```

Verify the API health endpoint and Swagger UI (Development mode):
- Health check: `http://localhost:8100/api/health`
- Swagger UI: `http://localhost:8100/swagger`

---

## 5. Migrate Existing SQLite Data to SQL Server

The original SQLite database (`backend\data\campusdesk_erp.db`) and demo PDF (`backend\data\library_pdfs\seed_algorithms_guide.pdf`) are preserved untouched as migration sources/backups.

From `campusdesk-demo\backend\`:

**Step A — Dry-run preview (read-only, no writes to SQL Server):**
```cmd
dotnet run --project tools\CampusDesk.DataMigration -- --dry-run
```

**Step B — Execute transactional import (preserves IDs, relationships, and PBKDF2 password hashes):**
```cmd
dotnet run --project tools\CampusDesk.DataMigration -- --execute
```

**Step C — Verify row counts, foreign-key integrity, and PDF files on disk:**
```cmd
dotnet run --project tools\CampusDesk.DataMigration -- --verify-only
```

*(If re-importing into an already populated development database, pass `--execute --force-clean` explicitly.)*

---

## 6. Configure and Start the Next.js Frontend (Port 3000)

Open a second **Command Prompt (`cmd.exe`)** window:

```cmd
cd /d C:\path\to\helpbot-enterprise-assistant\campusdesk-demo\frontend
copy .env.example .env.local
```

Verify `.env.local` contains:

```env
NEXT_PUBLIC_CAMPUSDESK_API_URL=http://localhost:8100
```

Install dependencies and launch Next.js on port `3000`:

```cmd
npm install
npm run dev
```

*(Once `package-lock.json` is generated/committed, use `npm ci` for reproducible installs.)*

Open `http://localhost:3000` in your browser.

---

## 7. Library PDF Storage, Backup & Restore

- **PDF Storage Location:** `campusdesk-demo\backend\data\library_pdfs\` (configured via `LibraryStorage:UploadsPath`, stored outside `public/` and `wwwroot/`).
- **Seeded Demo File:** `seed_algorithms_guide.pdf` is retained and resolves automatically via `library_books.stored_path`.
- **SQL Server Backup (CMD):**
  ```cmd
  sqlcmd -S (localdb)\MSSQLLocalDB -Q "BACKUP DATABASE [CampusDeskDb] TO DISK = N'C:\Backups\CampusDeskDb.bak' WITH FORMAT, INIT"
  ```
- **SQL Server Restore (CMD):**
  ```cmd
  sqlcmd -S (localdb)\MSSQLLocalDB -Q "ALTER DATABASE [CampusDeskDb] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; RESTORE DATABASE [CampusDeskDb] FROM DISK = N'C:\Backups\CampusDeskDb.bak' WITH REPLACE; ALTER DATABASE [CampusDeskDb] SET MULTI_USER;"
  ```
- Always back up `backend\data\library_pdfs\` alongside the SQL Server backup to preserve uploaded PDFs.

---

## 8. Running Tests and Production Builds

**Backend build & xUnit tests:**
```cmd
cd /d C:\path\to\helpbot-enterprise-assistant\campusdesk-demo\backend
dotnet build CampusDesk.sln
dotnet test CampusDesk.sln
```

**Frontend checks & production build:**
```cmd
cd /d C:\path\to\helpbot-enterprise-assistant\campusdesk-demo\frontend
npm test
npm run typecheck
npm run lint
npm run build
```

---

## 9. Optional Docker Compose Alternative

CampusDesk can also run via Docker Compose (SQL Server 2022 + ASP.NET Core 10 API + Next.js) with zero coupling to `helpbot-service`:

```cmd
cd /d C:\path\to\helpbot-enterprise-assistant\campusdesk-demo
set CAMPUSDESK_SQL_PASSWORD=YourStrongDevPassword!2026
set CAMPUSDESK_SESSION_SECRET=replace-with-32-plus-char-random-secret
docker compose up --build
```

---

## 10. Known Local Demo Accounts (Development Only)

Imported from `backend\data\campusdesk_erp.db` with original PBKDF2-SHA256 hashes intact (do not use in production):

| Role | Username | Email | Development Password |
| --- | --- | --- | --- |
| **HOD** | `hod.admin` | `hod@campusdesk.edu` | `HodPass@2026` |
| **Professor** | `prof.navarro` | `elena.navarro@campusdesk.edu` | `ProfPass@2026` |
| **Student** | `stu.mayachen` | `maya.chen@campusdesk.edu` | `StudentPass@2026` |

---

## 11. Troubleshooting

- **`dotnet` or `dotnet-ef` not recognized:** Install .NET 10 SDK and run `dotnet tool install --global dotnet-ef`, then open a new CMD window.
- **LocalDB connection failed:** Run `sqllocaldb start MSSQLLocalDB` and verify `ConnectionStrings:DefaultConnection`.
- **EF migration fails:** Ensure `CampusDeskDb` is reachable and run `dotnet ef database update --project src\CampusDesk.Infrastructure --startup-project src\CampusDesk.Api`.
- **Port 8100 or 3000 already in use:** Check with `netstat -ano | findstr :8100` or `:3000` and terminate the conflicting process.
- **CORS error in browser:** Verify `Cors:AllowedOrigins` in `appsettings.json` includes `http://localhost:3000`.
- **Frontend cannot reach API:** Confirm `.env.local` sets `NEXT_PUBLIC_CAMPUSDESK_API_URL=http://localhost:8100` and restart `npm run dev`.
