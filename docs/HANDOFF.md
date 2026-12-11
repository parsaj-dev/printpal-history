# Handoff

## Card
- Next: session 2 of 2: the Angular app in `web/`, deploy the API and the app somewhere free and live, browser tests, README with architecture and screenshots.
- Needs him: nothing to start. The deploy may need him once (an Azure sign-in, or a yes to another free host).
- Claims: merged #2 · merged #3
- Start: Opus high lean: Print history service, session 2 of 2. Work in /home/user/Programming/printpal-history (public repo parsaj-dev/printpal-history); read docs/HANDOFF.md there first, then README.md. Build the Angular front end in `web/` on the existing API (jobs, labels, printers, status, search and filters, stats), deploy API and app somewhere free and live with demo data only, add browser e2e tests to CI, and finish the README with the architecture and real screenshots. Rules: real only, demo data clearly marked, AI building mentioned plainly but small, scan for secrets before every push, merge your own PRs once checks pass. When it is live: `cx proj inbox PARSAJ-SITE add` a note for the site, `cx proj inbox RESUMES add` a line, mark the plan doc, and end with a handoff that names no Start: line.

Written 2026-12-11, end of session 1.

## What session 2 is for

Building. The API is done and merged; the web app, the deployment, the browser tests and the
final README are not started.

## Where things stand (2026-12-11)

- `main` holds everything; PR #2 merged with all three CI jobs green (tests on SQL Server,
  migrations plus container smoke test, gitleaks). No open PRs.
- Observed locally before the merge: `./run-dotnet.sh format --verify-no-changes` clean,
  `./run-dotnet.sh test` 38 passed (34 before #3), `docker compose up --build` served 166 demo jobs, and
  `printhistory-import` created 2 jobs then reported them as already there on a second run.
- No gate is registered with `cx proj gate`; the gate is the two commands above.
- Nothing is deployed. There is no Angular code.
- PR #1 is closed, not merged: it was opened before the commits were re-authored to the noreply
  address, and the rewrite orphaned it. #2 is the same change.

## Already built: do not rebuild

- The whole API in `src/PrintHistory.Api`. Endpoints and settings are tabled in the README.
- `GET /api/facets` exists to fill the filter dropdowns (carriers, stations, printers).
- `GET /api/stats/summary` takes the same filters as the lists plus `utcOffsetMinutes`
  (send `-new Date().getTimezoneOffset()` from the browser) and returns per-day counts.
- `GET /api/labels/{id}/thumbnail` serves the PNG preview; `hasThumbnail` on each label says
  whether to ask. Demo shipping labels all have one (a drawing made in `DemoLabelImage`);
  demo document pages have none, so the UI needs a placeholder.
- Demo data: `seed-demo` and `clear-demo` commands, or `Demo__SeedOnStartup`. Rows carry `isDemo`.
- CORS is ready: set `Cors__AllowedOrigins__0` to the web app's origin. Development already
  allows `http://localhost:4200`.
- `Dockerfile` and `compose.yaml` (SQL Server plus API, demo seeded) for local work.
- The TypeScript types can be generated from `/openapi/v1.json`, or written by hand from
  `src/PrintHistory.Contracts/Responses.cs`.

## Things that will bite

- **No dotnet, node or openssl on PATH.** Use `./run-dotnet.sh` (nix, .NET 10 SDK). For Node use
  `nix shell nixpkgs#nodejs_24 -c ...`. Tests need Docker (Testcontainers starts SQL Server 2022).
- **JSON enums are strings** (`"Printed"`, `"PartiallyFailed"`), and query-string enums are
  matched by name.
- **Do not turn on `InvariantGlobalization`.** Microsoft.Data.SqlClient refuses to connect with it,
  so the runtime image must have ICU (the default `aspnet:10.0` image does; alpine does not).
- **EF Core will not sort on a projected record.** Order the grouping, then `Select` (see
  `StatsController`).
- **`[Produces("application/json")]` on a controller relabels problem details** as plain JSON.
  It was removed on purpose.
- **`WebApplicationFactory` and top-level `Program`:** settings read before `Build()` only see
  `UseSetting`, not `ConfigureAppConfiguration`. `ApiFixture` does it the working way.
- **The rate limiter keys on the remote address.** Behind a proxy or a container platform every
  caller shares one address until forwarded headers are configured. Do that with the deploy.
- **Demo dates are relative to the day of seeding** (the 45 days before it). A live demo goes
  stale unless it is reseeded (`clear-demo` then `seed-demo`), for example on a schedule.
- **Commits here use the GitHub noreply address** (set in this repo's git config). Keep it.

## Deploy notes (nothing decided yet)

- The API needs SQL Server. Free options checked on paper only: Azure SQL Database free offer
  (serverless, auto-pauses; `EnableRetryOnFailure` is already on for the wake-up) with the API on
  Azure Container Apps scaled to zero. Confirm the free limits are still what the docs say before
  creating anything, and keep it at $0.
- Apply migrations with the `migrate` command or the `migrate-sql` artifact CI produces, not
  `MigrateOnStartup`, on a shared database.
- Leave `Ingest__ApiKey` empty on a demo-only deployment (nobody can write), or put a real key
  in `keyvault` and the host's secret store. Never in the repo.
- The web app is static once built: any free static host works.

## Open

- The importer has only been run against a history file built from PrintPal's schema, never one
  from a real install (that file lives on a Windows PC). The README says so. If a real file turns
  up, run `printhistory-import --dry-run --db <file>` first.
- PrintPal itself does not push to this API; the importer is the only bridge. A sync from the
  desktop app would be new work in the PrintPal repo.

## Known limits, from a review of the ingest code (2026-12-11)

Fixed in #3: null labels, undefined status or kind values, and dates before 2000 are refused.
Not fixed, none of them reachable with demo data only:

- Printers are saved before the job, in a separate save. A post that loses the idempotency race
  can leave a printer with no labels, and two posts updating one printer at once can lose the
  later `LastSeenAt`. One transaction through the execution strategy would close both.
- A job sent without `clientJobId` can be stored twice if the connection drops after the commit
  and EF retries. The importer always sends an id.
- Printer names are matched ordinally in memory but by the database collation in SQL, so names
  that differ only in width or accent can collide on the unique index and fail the post.
- The importer names a job after its first row. If rows are appended to a group after it was
  sent, or two history files share a station name, the later rows are answered with 200 and
  dropped. Use one station name per history file.
- A job of 500 labels with large thumbnails can pass the 32 MB request cap, and a long import
  can hit the rate limit (240 a minute). The importer does not chunk or back off.
- List responses run the count and the page as two queries, so a write in between can make
  `totalCount` disagree with the page.
- Two replicas starting with `Demo__SeedOnStartup` on an empty database can both seed; one fails.
  Seed with the `seed-demo` command instead.
- `copies` is summed as a 32-bit integer in the stats.

## Working rules

- Branch per piece of work, PR, merge once CI is green.
- `./run-dotnet.sh format` and `./run-dotnet.sh test` before every commit.
- A schema change is a new migration (`dotnet ef migrations add`), never an edit to an old one.
  CI fails if the model and the migrations disagree.
- Run gitleaks before pushing: `docker run --rm -v "$PWD:/repo" ghcr.io/gitleaks/gitleaks:latest git /repo --redact`.

## Still placeholder

- All data anywhere near this service is demo data. There is no real print history in it.

## Asks

- 261211-092214-d8ec#1 (build the print history service, session 1 of 2): done as far as session 1
  goes: design, API, EF Core migrations on SQL Server, tests, CI, public repo, PR #2 merged.
  The Angular app, the deploy, browser tests and the final README are session 2, in the Card above.
