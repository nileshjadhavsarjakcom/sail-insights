# SAIL Insights

**Ask. Analyse. Act.** An AI-powered, self-service business intelligence platform for SAIL, built on one common
reporting engine with module-specific applications (Sales, Booking, Operations, Finance, Equipment and more).

This repository is the starter codebase for the Booking Intelligence pilot. It is a working skeleton: the
metadata-driven core, server-side security and the Jennifer AI agent are implemented end to end on a sample
Booking dataset; alerts, subscriptions delivery and Power BI migration tooling come in later phases.

| Layer | Technology | Folder |
| --- | --- | --- |
| Web app | React + TypeScript + Vite, Ant Design, React Grid Layout, dnd-kit, Apache ECharts, AG Grid, Zustand, TanStack Query, MSAL | `src/SAIL.Insights.Web` |
| API and query engine | ASP.NET Core Web API (.NET 10), Dapper, Quartz.NET, ClosedXML, Microsoft.Identity.Web | `src/SAIL.Insights.Api` |
| AI agent (Jennifer) | Python FastAPI, Azure OpenAI (optional; rule-based planner when not configured) | `src/SAIL.Insights.AI` |
| Database | Microsoft SQL Server, columnstore warehouse, `BI_*` metadata schema | `database/` |
| Cache | Redis (falls back to in-memory) | |
| Auth | Microsoft Entra ID (development personas locally) | |
| CI | Azure DevOps | `azure-pipelines.yml` |

See [docs/architecture.md](docs/architecture.md) for the design, the security model and how Jennifer is kept safe.

## Run it locally

Prerequisites: Docker. For working on individual services: .NET 10 SDK, Node 22, Python 3.11+.

```bash
docker compose up --build
```

Then open http://localhost:5173, pick a development persona and open **Booking Intelligence**.
Switch personas from the top bar to see the same dashboard, report and Jennifer answer change with each user's access:

| Persona | Rows | Cost / profit | Export |
| --- | --- | --- | --- |
| Sales Executive | Assigned customers (C001, C003) | Hidden | No |
| Sales Manager | Mumbai branch | Visible (no carrier buy rate) | Yes |
| Country Head | India | Visible | Yes |
| Overseas Agent | Dubai, assigned customer | Hidden | No |
| Management | Everything | Visible | Yes |

To enable the LLM planner, set `AZURE_OPENAI_ENDPOINT`, `AZURE_OPENAI_API_KEY` and `AZURE_OPENAI_DEPLOYMENT`
before `docker compose up`. Without them Jennifer uses the deterministic rule-based planner.

### Running services individually

```bash
# Database only
docker compose up -d sqlserver db-init redis

# API (http://localhost:5080, OpenAPI at /openapi/v1.json)
cd src/SAIL.Insights.Api && dotnet run --launch-profile http

# Jennifer (http://localhost:8000)
cd src/SAIL.Insights.AI && pip install -e '.[dev]' && SAIL_API_BASE_URL=http://localhost:5080 ALLOW_DEV_IDENTITY=true uvicorn app.main:app --port 8000

# Web (http://localhost:5173, proxies /api to the API)
cd src/SAIL.Insights.Web && npm install && npm run dev
```

`src/SAIL.Insights.Api/SAIL.Insights.Api.http` has sample requests for each persona.

### Tests

```bash
dotnet test src/SAIL.Insights.slnx                      # semantic compiler and security
cd src/SAIL.Insights.AI && pytest                         # planner, validator, agent
cd src/SAIL.Insights.Web && npm run lint && npm run build
```

## Repository layout

```text
database/                     SQL scripts: BI_* schema, sample warehouse, seed metadata, least-privilege logins
docs/architecture.md          Architecture, security model, AI safety
src/
  SAIL.Insights.Api/          ASP.NET Core API: semantic query engine, security, reports, dashboards, exports, jobs
  SAIL.Insights.Api.Tests/    xUnit tests
  SAIL.Insights.AI/           Jennifer (FastAPI)
  SAIL.Insights.Web/          React app
    src/
      applications/           Module applications (Sales, Booking, Operations, Finance, Equipment) + shared pages
      components/             ReportBuilder, DashboardBuilder, WidgetDesigner, FilterBuilder, DataGrid, AIChat
      widgets/                KPI, BarChart, LineChart, PieChart, PivotTable, Heatmap, AIInsights
      services/ hooks/ stores/ layouts/ security/ types/
```

## Production configuration

- **Entra ID:** register an API app (expose scope `access_as_user`) and an SPA app. Set `AzureAd:*` in the API,
  `VITE_AUTH_MODE=entra`, `VITE_ENTRA_CLIENT_ID`, `VITE_ENTRA_TENANT_ID`, `VITE_ENTRA_API_SCOPE` in the web app.
  `Auth:Mode=Development` refuses to start outside the Development environment.
- **Database:** use managed identities where possible; otherwise the two logins in `database/005_readonly_login.sql`
  (`sail_query` read-only on `dw`, `sail_app` on `bi` only). Point the warehouse connection at a reporting replica,
  never at iCMS or Arthkosh production databases.
- **Jennifer:** keep the AI service on an internal network reachable only from the API.
