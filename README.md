# CampusDesk — Role-Based Academic ERP & Independent AI HelpBot Suite

This repository contains two **independent** applications:

| Service | Directory | Stack | Default Port | Responsibility |
| --- | --- | --- | --- | --- |
| **CampusDesk ERP Frontend** | `campusdesk-demo/frontend/` | Next.js App Router, React, TypeScript | `3000` | Role-based Academic ERP portal for HOD, Professor, and Student workflows. |
| **CampusDesk ERP Backend** | `campusdesk-demo/backend/` | ASP.NET Core Web API (.NET 10, C#), EF Core 10, SQL Server | `8100` | Authoritative REST API, PBKDF2-SHA256 authentication, bearer session revocation, RBAC, and SQL Server persistence. |
| **HelpBot AI Service** | `helpbot-service/` | Python FastAPI + Shadow DOM Web Component | `8200` | Independent optional AI assistant service. **Unchanged and decoupled from CampusDesk.** |

## Getting Started with CampusDesk

See **[`campusdesk-demo/README.md`](campusdesk-demo/README.md)** for the full Windows Command Prompt (CMD) setup guide, SQL Server LocalDB setup, EF Core migrations, SQLite-to-SQL Server data migration commands, and optional Docker Compose instructions.

See **[`docs/campusdesk-migration-audit.md`](docs/campusdesk-migration-audit.md)** for the complete Issue #10 baseline audit and source-to-target migration mapping.

## HelpBot AI Service (Independent)

`helpbot-service/` remains an independent Python FastAPI service on port `8200`. CampusDesk operates fully without HelpBot running. To run HelpBot optionally:

```bash
cd helpbot-service
cp .env.example .env
pip install -r requirements.txt
python3 scripts/run_dev.py
```
