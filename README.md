# PrintPal History

A web API that records and serves the print history of [PrintPal](https://github.com/parsaj-dev/PrintPal),
a Windows app that finds, crops and prints shipping labels. PrintPal keeps its history in a local
SQLite file on the one PC it runs on. This service gives that history a home on a server: every
job, the labels in it, the printers they went to, whether they printed, and search over all of it.

An ASP.NET Core 10 API on SQL Server (EF Core 10), and an Angular 22 web app for browsing it.

**Live demo: [kind-water-00f17591e.4.azurestaticapps.net](https://kind-water-00f17591e.4.azurestaticapps.net)** (demo data only, see
[below](#the-demo-data-is-made-up)). It runs on free hosting that sleeps when idle, so the first
page can take up to a minute to wake; the app says so while it waits.

![Overview: counts, labels per day, by carrier and by printer](docs/screenshots/overview.png)

## What it does

- **Records jobs.** `POST /api/jobs` takes one printed document with its labels: carrier, tracking
  number, printer, copies, size, a small PNG preview. Writing needs a key; reading is open.
- **Browses them.** Jobs and labels page, sort and filter by carrier, printer, station, status,
  kind and date, with free-text search over tracking number, file name, station and printer.
- **Knows the printers.** A printer is created the first time a label names it, and carries its
  totals and first/last seen dates.
- **Counts.** Totals, labels per carrier, per printer and per day, for any filter, with days cut
  in the caller's time zone.
- **Shows it in a browser.** The web app has an overview with a per-day chart, label and job
  lists with search and filters, a page per label with its preview, and the printers.
- **Imports from the desktop app.** `printhistory-import` reads PrintPal's `history.db` and sends
  it over. It can be run again at any time without creating duplicates.

## How it fits together

```mermaid
flowchart LR
    subgraph PC["Shop PC (Windows)"]
        PP[PrintPal] -->|logs each print| DB[(history.db<br/>SQLite)]
        IMP[printhistory-import] -->|reads, read-only| DB
    end
    IMP -->|POST /api/jobs<br/>X-Api-Key| API
    subgraph Server
        API[PrintHistory.Api<br/>ASP.NET Core] -->|EF Core| SQL[(SQL Server)]
    end
    subgraph Browser
        WEB[Web app<br/>Angular]
    end
    WEB -->|GET, public, CORS| API
    STATIC[Static host] -.->|serves the built app<br/>and config.json| WEB
```

| Project | What it is |
|---|---|
| `src/PrintHistory.Api` | The API: controllers, EF Core model and migrations, ingest, demo seeder |
| `src/PrintHistory.Contracts` | Request and response types, shared by the API and the importer |
| `src/PrintHistory.Importer` | `printhistory-import`, the console tool that reads PrintPal's SQLite history |
| `web` | The Angular app. It only reads; it has no server side of its own |
| `tests/PrintHistory.Tests` | xUnit tests; the API ones run over HTTP against SQL Server in a container |
| `web/e2e` | Playwright browser tests of the app against the real API |
| `deploy` | The scripts that set up and update the hosting |

## The web app

| | |
|---|---|
| ![Label list filtered to one carrier](docs/screenshots/labels.png) | ![One label with its preview](docs/screenshots/label.png) |
| ![A job that partly failed, with its labels](docs/screenshots/job.png) | |

- **The address bar is the state.** Search, filters, order and page live in the query string, so
  any view can be reloaded, bookmarked or sent to someone, and Back works.
- **Signals throughout.** No zone.js and no state library: each page is a resource keyed on the
  route, and the last result stays on screen, dimmed, while the next one loads.
- **One build for every environment.** The API address comes from `config.json`, fetched at
  start. The deploy writes that one file; nothing is compiled in.
- **Honest about a slow server.** Requests that fail because the host is still starting are
  retried, a notice appears after four seconds of waiting, and a failed load offers another try.
- **Says when it is a demo.** A banner shows whenever the newest job is demo data, and demo
  records carry a tag.
- No UI library and no chart library: the chart is a small SVG component, and the whole app is
  about 83 kB over the wire.

```bash
docker compose up --build          # the API with demo data on :8080 (see Run it)
cd web
npm ci
npm start                          # http://localhost:4200
```

## Data model

Four tables, created by EF Core migrations in `src/PrintHistory.Api/Data/Migrations`.

| Table | Holds | Notes |
|---|---|---|
| `Jobs` | One source document printed from one station | Unique on (`Station`, `ClientJobId`) where the id is set, which is what makes ingest idempotent |
| `Labels` | One printed page region: a shipping label or a document page | Belongs to a job and a printer. Filtered index on `Tracking` |
| `Printers` | Each printer seen, by name | Unique name |
| `LabelThumbnails` | The PNG preview of a label | Its own table, so list queries never read image bytes |

The printer sits on the label, not the job, because PrintPal can route the label pages of one
document to a thermal printer and its plain pages to an office printer. Timestamps are stored as
UTC `datetime2`. Status and kind are stored by name.

A job's status is worked out from its labels when it is stored: `Completed`, `PartiallyFailed` or
`Failed`.

## API

| Method | Path | |
|---|---|---|
| `GET` | `/api/jobs` | Jobs, paged. Filters: `q`, `status`, `carrier`, `printerId`, `station`, `kind`, `from`, `to`, `sort`, `page`, `pageSize` |
| `GET` | `/api/jobs/{id}` | One job with its labels |
| `POST` | `/api/jobs` | Record a job. Needs `X-Api-Key`. 201 when stored, 200 when that station and `clientJobId` were already stored |
| `GET` | `/api/labels` | Labels across all jobs, same filters, `status` is the label's |
| `GET` | `/api/labels/{id}` | One label |
| `GET` | `/api/labels/{id}/thumbnail` | Its PNG preview |
| `GET` | `/api/printers`, `/api/printers/{id}` | Printers with totals |
| `GET` | `/api/facets` | Carriers, stations and printers to fill filter controls |
| `GET` | `/api/stats/summary` | Counts for the same filters, plus `utcOffsetMinutes` for the per-day cut |
| `GET` | `/openapi/v1.json` | The OpenAPI document |
| `GET` | `/health/live`, `/health/ready` | Process up; database reachable |

Errors come back as RFC 9457 problem details. Requests are rate limited per client address.

## Run it

Needs Docker.

```bash
cp .env.example .env      # set a SQL Server password and an ingest key
docker compose up --build
```

That starts SQL Server and the API, applies the migrations and seeds demo data.

```bash
curl "http://localhost:8080/api/stats/summary"
curl "http://localhost:8080/api/labels?carrier=UPS&pageSize=5"
```

To work on the code you need the .NET 10 SDK. Point the API at any SQL Server with
`ConnectionStrings__PrintHistory`; in the Development environment it applies migrations on start.

```bash
dotnet run --project src/PrintHistory.Api
dotnet run --project src/PrintHistory.Api -- migrate      # apply migrations and exit
dotnet run --project src/PrintHistory.Api -- seed-demo    # add the demo data and exit
dotnet run --project src/PrintHistory.Api -- clear-demo   # remove it again
```

| Setting | Meaning | Default |
|---|---|---|
| `ConnectionStrings__PrintHistory` | SQL Server connection string | none, required |
| `Ingest__ApiKey` | Key writers send in `X-Api-Key`. Empty means nobody can write | empty |
| `Cors__AllowedOrigins__0`, `__1`, ... | Origins allowed to read from a browser | none |
| `Database__MigrateOnStartup` | Apply migrations when the API starts | `false` |
| `Demo__SeedOnStartup` | Seed demo data after migrating on start | `false` |
| `Demo__RefreshWhenStale` | Rebuild existing demo data when its dates have fallen behind today | `false` |
| `RateLimit__PermitsPerMinute` | Requests per client address per minute | `240` |

### Migrations

```bash
dotnet tool restore
dotnet ef migrations add <Name> --project src/PrintHistory.Api --output-dir Data/Migrations
dotnet ef migrations script --idempotent --project src/PrintHistory.Api -o migrate.sql
```

## The demo data is made up

`seed-demo` fills the database with invented print history so there is something to look at.
None of it is real: no real shipments, customers, printers or volumes. Every demo job has
`isDemo: true` in the API, a station named `DEMO-...`, printers named `Demo ...`, a file name
starting with `demo-`, and tracking numbers that are random digits. The previews are drawings
that only look like a label. `clear-demo` removes all of it and leaves real rows alone.

The live demo holds nothing but this data, and nobody can write to it: it has no ingest key.
Demo dates are counted back from the day of seeding, so with `Demo__RefreshWhenStale` the API
rebuilds the demo when it starts on a later day, in one transaction, touching demo rows only.

## Importing from PrintPal

```bash
printhistory-import --dry-run
PRINTHISTORY_API_KEY=... printhistory-import --api https://your-api/ --station FRONT-DESK
```

By default it reads `%APPDATA%\PrintPal\history.db`; `--db` points it elsewhere. PrintPal logs
one row per printed label, so the importer groups rows from the same document printed within two
minutes of each other into one job. A job that might still be printing is left for the next run.
The history file is opened read-only.

PrintPal only logs a label once it has printed, so imported history is all `Printed`. The API
also accepts `Failed` labels with an error, for a client that reports them.

## Tests

```bash
dotnet test                        # API and importer, needs Docker
cd web
npm test                           # unit tests
npm run e2e                        # browser tests, needs the API on :8080 (docker compose up)
```

**API: 39 tests.** They start SQL Server 2022 with Testcontainers, apply the real migrations and
call the API over HTTP, so queries, indexes and constraints are tested on the engine they run on.
They cover ingest and its validation, idempotent and concurrent posts, every filter, paging,
stats, thumbnails, the demo seeder and its refresh, and the importer end to end from a SQLite
file in PrintPal's schema to rows in SQL Server.

**Web: 17 unit tests and 16 browser tests.** The browser tests (Playwright) use no mocks for the
normal paths: the real app, the real API, SQL Server, demo data. They cover the overview and its
periods, filtering and its survival of a reload, search by tracking number, paging, previews,
job and label pages, printers, and what the app does when the server errors, is still starting,
or has no such record.

The importer has not yet been run against a history file from a real PrintPal install; its test
file is built from the schema in PrintPal's `history.py`.

CI (GitHub Actions) runs all of the above on every pull request, checks formatting, checks the
model and migrations agree, applies the migrations to a fresh SQL Server with the EF tools,
builds the container image and runs it, and scans the git history for secrets. After a merge
that touches `web/`, a second workflow publishes the app and runs the same browser tests against
the live site.

## Hosting

The live demo runs on Azure's free tiers and costs nothing.

```mermaid
flowchart LR
    GH[GitHub Actions] -->|publishes the built app| SWA
    U((Browser)) --> SWA[Static Web Apps<br/>Free plan]
    U -->|GET /api| APP[App Service<br/>F1 Free plan, Linux]
    APP -->|managed identity,<br/>no password| SQLDB[(Azure SQL Database<br/>free offer, serverless)]
```

| Piece | Where | Notes |
|---|---|---|
| Web app | Static Web Apps, Free | Published by `.github/workflows/deploy-web.yml`. Sends a content security policy and falls back to `index.html` for app routes |
| API | App Service, F1 | Published with `deploy/deploy-api.sh`. Unloads when idle |
| Database | Azure SQL Database free offer | Serverless, pauses when idle. Set to stay paused for the rest of the month if the free allowance runs out, rather than bill |

- **No passwords or connection secrets.** The SQL server accepts Microsoft Entra sign-ins only.
  The API signs in with its managed identity and holds `db_datareader` and `db_datawriter`,
  nothing more; migrations are applied by an administrator, not by the running API.
- **Read-only to the world.** No ingest key is set, CORS allows `GET` from the web app's origin
  only, and requests are rate limited per client address (forwarded headers are on, so that is
  the visitor's address and not the platform's proxy).
- **Sleeping is the trade.** After a quiet spell the first request wakes the API and then the
  database. EF Core's retries cover the database resuming, and the web app covers the rest.

`deploy/setup-azure.sh` is the whole setup, start to finish. API: [printpal-history-api.azurewebsites.net/openapi/v1.json](https://printpal-history-api.azurewebsites.net/openapi/v1.json).

## Notes

- Built with AI coding agents (Claude Code), directed and reviewed by me.
- MIT licensed.
