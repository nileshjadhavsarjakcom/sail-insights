# SAIL Insights architecture

## 1. Shape of the system

```mermaid
flowchart LR
    subgraph Sources
      A["iCMS • Arthkosh • SCL Connect"]
    end
    A -->|data engineering pipelines| DW[("SQL Server warehouse<br/>dw.* columnstore")]
    META[("SQL Server metadata<br/>bi.BI_*")]

    WEB["React app<br/>SAIL.Insights.Web"] -->|Entra ID token| API["ASP.NET Core API<br/>SAIL.Insights.Api"]
    API --> META
    API -->|"parameterised, read-only SELECT<br/>(sail_query login)"| DW
    API <--> REDIS[("Redis cache")]
    API -->|"user's token forwarded"| AI["Jennifer<br/>FastAPI"]
    AI -->|"/api/datasets, /api/query<br/>as the user"| API
    AI --> LLM["Azure OpenAI<br/>(structured plan only)"]
    API --> JOBS["Quartz.NET jobs<br/>subscriptions, alerts"]
```

One common engine serves every module application. An application is a row in `BI_Application`; its datasets,
measures, reports and dashboards are rows in the other `BI_*` tables. Adding a report or a dashboard is a data change,
not a deployment.

## 2. Metadata-driven core

| Concept | Stored in | Rendered by |
| --- | --- | --- |
| Dataset (semantic layer) | `BI_Dataset`, `BI_DatasetField`, `BI_Measure` | Report builder field list, Jennifer's catalogue |
| Report | `BI_Report.Definition` (JSON) + `BI_ReportColumn` / `BI_ReportFilter` projections | `ReportViewPage` + `DataGrid` |
| Dashboard | `BI_Dashboard.FiltersJson`, `BI_Widget.Config` (JSON), `BI_WidgetLayout` | `DashboardView` + widget registry |

A report definition:

```json
{
  "query": {
    "datasetKey": "booking-performance",
    "dimensions": ["customerName"],
    "measures": ["totalTeus", "freightRevenue", "grossProfit"],
    "filters": [{ "field": "tradeDirection", "operator": "in", "values": ["Export"] }],
    "sort": [{ "key": "grossProfit", "direction": "desc" }],
    "limit": 500
  },
  "display": { "type": "grid", "conditionalFormats": [{ "key": "grossProfit", "rule": "negative", "style": "danger" }] }
}
```

A widget config uses the same `query`, plus a `visual` block (axes, series, measure) and an optional `refreshSeconds`.
The React widget registry (`src/widgets/registry.ts`) maps `widgetType` to a renderer; adding a widget type is one entry.

### The query contract

Everything that reads data (report viewer, report builder preview, dashboard widgets, filter value lists, Excel
exports, scheduled subscriptions and Jennifer) sends the same `QueryRequest` to `POST /api/query`. It names fields and
measures **by key**. It never contains SQL.

`SemanticQueryCompiler` turns it into T-SQL:

- identifiers come only from metadata and are bracket-quoted; keys from the request are looked up, never concatenated;
- every value is a SQL parameter, typed by the field's data type;
- measure expressions come only from HOD-approved `BI_Measure` rows;
- only `SELECT TOP (@n) … FROM [schema].[approved object]` is produced, with a row cap per dataset;
- the statement runs with the `sail_query` login, which can only `SELECT` from `dw` and cannot read `bi`.

## 3. Security model

Security is evaluated on the server for every request and is the same for every channel.

| Level | Where | Behaviour |
| --- | --- | --- |
| Application | `BI_UserAccess` (ApplicationId) | Landing page shows only assigned applications; every endpoint checks access |
| Dataset | `BI_UserAccess` (DatasetId, null = all in app) | No access → 403 |
| Row | `BI_RowSecurity` (field + allowed values) | Always AND-ed into the WHERE clause. Values OR within a field, AND across fields. Users without `UnrestrictedRows` and without rules get no rows (fail closed) |
| Column / measure | `BI_FieldSecurity` (Role or User, Deny) | Denied keys are hidden from catalogues and rejected in queries with a clear message. Denying a source field (e.g. `directCost`) automatically denies every measure that reads it (`RequiredFieldKeys`) |
| Export | `BI_UserAccess.CanExport` | View-only users can't download Excel |
| Sharing | `BI_UserAccess.CanShare/ShareScope`, `BI_ReportShare` | A shared report always runs with the **viewer's** security |
| Subscriptions | `SubscriptionDispatchJob` | Runs under the subscription owner's security and export permission |
| AI | Jennifer calls the API with the user's token | Jennifer can only see what the user could see in a report |
| Audit | `BI_AuditLog`, `BI_AIQueryLog` | Every query, denial, export, save and AI interaction is logged |

Cached results are keyed by the compiled SQL **and** its parameters, which include the row-security values, so users
with different access never share a cache entry.

## 4. Jennifer (AI agent)

```mermaid
flowchart TD
    Q["User question"] --> I["API: identify user, check app access and CanUseAI"]
    I --> D["Jennifer: list datasets the user can access"]
    D --> C["Jennifer: fetch the user's catalogue<br/>(restricted fields/measures already removed)"]
    C --> R{"Question names a restricted item?"}
    R -->|yes| DENY["Explain what is not in their access"]
    R -->|no| P["Planner (Azure OpenAI or rules)<br/>→ structured QueryPlan JSON, no SQL"]
    P --> V{"Validate plan against catalogue"}
    V -->|invalid| CL["Ask for clarification"]
    V -->|valid| X["POST /api/query as the user<br/>(compiler re-checks everything)"]
    X --> N["Answer + chart + references:<br/>dataset, filters, data scope, calculation basis"]
    N --> L["API logs BI_AIQueryLog"]
```

Guarantees:

1. **No LLM-generated SQL is ever executed.** The model produces a `QueryPlan` that names catalogue keys. The plan is
   validated in Python, then compiled and re-validated by the .NET semantic layer, which is the authority.
2. **The model sees only the user's permitted catalogue.** Restricted measures are not in its context.
3. **Jennifer holds no database credentials.** It reads data only through the API, with the user's identity.
   Prompt injection can at most produce a query the user was already allowed to run.
4. **Every answer cites its basis**: dataset, applied filters, the user's data scope and the approved measure definitions.

## 5. What is in this starter and what is next

| Done | Next |
| --- | --- |
| `BI_*` schema (all Section 10 tables) and sample Booking warehouse | Data pipelines from iCMS / Arthkosh / SCL Connect |
| Semantic compiler with row / column / measure security, fail-closed defaults | Calculated fields, `BI_DatasetRelation` joins, time intelligence (YoY, MTD) |
| Report builder (drag and drop), saved reports, Excel export | Sharing UI, CSV / PDF export, conditional formatting editor |
| Dashboards rendered from JSON, drag / resize for owners, cross-filtering, full-screen | Widget designer UI, drill-through to iCMS transactions |
| Jennifer: catalogue-scoped planning, validation, explanations, add to dashboard | Contributing-factor analysis, forecasting, conversation memory, feedback capture (`BI_AIFeedback`) |
| Quartz.NET subscription job (builds Excel under owner's security) | Email delivery, alerts and proactive insights (Phase 5) |
