# Handoff

## Card
- Next: nothing scheduled. The print history service is built, live and documented; the two-session plan is finished.
- Needs him: one thing with a date. The Azure subscription is a free account opened 2026-12-10. Free accounts are disabled after 30 days unless upgraded to pay-as-you-go, so upgrade it before about 2027-01-09 or the live demo stops. Everything here stays on free tiers after the upgrade.
- Claims: recreated parsaj-dev/printpal-history from main · deploy-web run 48829761837 passed (live browser tests) · CI run on main passed

Written 2026-12-11, end of session 2 of 2. Updated the same day after the repository was recreated.

## Where things stand (2026-12-11)

- Live: https://kind-water-00f17591e.4.azurestaticapps.net (web) and
  https://printpal-history-api.azurewebsites.net (API). Demo data only, 155 jobs.
- `main` holds everything. The work went in through pull requests #2 to #7 of the first
  repository; the "Merge pull request #N" commits on `main` are their record.
- **The GitHub repository was deleted and recreated on 2026-12-11**, same name, from `main`
  only (same commits, tip 8793a10). Reason: an orphaned commit under the old pull request 1
  carried a personal email address, and GitHub keeps such commits for as long as the repository
  lives. The old pull requests, their CI logs and the merged feature branches are gone; numbers
  in merge commits point at nothing now, and new pull requests start again from 1.
  Restored: description, public visibility, the `AZURE_STATIC_WEB_APPS_API_TOKEN` secret (read
  again from Azure), the `API_BASE_URL` and `WEB_BASE_URL` variables, default Actions settings.
  There was nothing else to restore: no branch protection, topics, homepage, environments or
  Azure federated credential, and the repository was not pinned on the profile.
- Observed: CI green on each PR (API tests on SQL Server, migrations and container smoke test,
  web unit and browser tests, gitleaks). Locally `./run-dotnet.sh test` 39 passed, `npm test`
  17 passed, `npm run e2e` 16 passed. The deploy workflow published the web app and its 16
  browser tests passed against the live site (from the recreated repository: run 48829761837 on 2026-12-11).
- No gate is registered with `cx proj gate`.

## What is deployed, and how

All in the Azure resource group `printpal-history`, all on free tiers:

| Piece | Azure resource | Updated by |
|---|---|---|
| Web app | Static Web App `printpal-history-web` (Free) | `.github/workflows/deploy-web.yml`, on a push to `main` that touches `web/` |
| API | App Service `printpal-history-api` on plan `printpal-history-plan-westus3` (F1) | By hand: `API_APP=printpal-history-api deploy/deploy-api.sh` |
| Database | SQL server `printpal-history-b9be2` (West US 3), database `PrintHistory`, free offer, AutoPause at the limit | Migrations by hand, see below |

- **No secrets exist for the database.** The server is Entra-only. The API uses its managed
  identity (`db_datareader`, `db_datawriter`). The server's admin is his own Azure sign-in.
- The one secret is the Static Web Apps deployment token, held as the repository secret
  `AZURE_STATIC_WEB_APPS_API_TOKEN`. Repository variables `API_BASE_URL` and `WEB_BASE_URL`
  hold the two addresses.
- The plan doc expected Container Apps. App Service F1 was used instead because it takes a
  published folder, so no container registry is needed (a private GHCR image would have needed
  a stored token).
- **The API is not deployed by CI.** A change to the API reaches the live site only when
  `deploy/deploy-api.sh` is run. It needs `az`, the .NET SDK and `zip`:
  `nix shell nixpkgs#azure-cli nixpkgs#dotnet-sdk_10 nixpkgs#zip -c env API_APP=printpal-history-api deploy/deploy-api.sh`
- **A new migration** needs an administrator: open the SQL firewall for your address, run
  `migrate` with `Authentication=Active Directory Default` in the connection string, close the
  firewall again. `deploy/setup-azure.sh` shows the exact lines.
- Demo data refreshes itself (`Demo__RefreshWhenStale=true`): when the API starts on a later
  day it rebuilds the demo for today.

## Things that will bite

- **No dotnet, node, az or zip on PATH.** `./run-dotnet.sh` for .NET, `nix shell nixpkgs#nodejs_24 -c ...`
  for Node, `nix shell nixpkgs#azure-cli -c az ...` for Azure.
- **Playwright's own Chromium does not run on the laptop.** Set
  `E2E_BROWSER=$(which google-chrome-stable)` before `npm run e2e` or `npm run screenshots`.
- **The browser tests need a roomy rate limit.** A label page loads 25 previews, so one run is a
  few hundred requests. `compose.yaml` and CI set 5000 a minute; the live API has 1200; the
  code's default is still 240.
- **Azure regions refuse things on a new free account.** Canada Central and West US 2 would not
  create a SQL server on 2026-12-11; West US 3 did. A refused create still reserves the name
  in the resource group for a while.
- **The live site sleeps.** First request after a quiet spell wakes App Service, then the
  database (up to about a minute). Do not add anything that polls the database, or it never
  pauses and the monthly free allowance (100,000 vCore seconds) drains.
- **The site's content security policy** (`web/public/staticwebapp.config.json`) allows the API
  on `*.azurewebsites.net` only, and no inline scripts. That is why `inlineCritical` is off in
  `angular.json`.
- **Commits here use the GitHub noreply address** (set in this repo's git config). Keep it.
- Everything in session 1's list still holds: string enums in JSON, no `InvariantGlobalization`,
  EF will not sort on a projected record, `WebApplicationFactory` reads `UseSetting` only.

## Open

- The importer has only been run against a history file built from PrintPal's schema, never one
  from a real install. The README says so.
- PrintPal itself does not push to this API; the importer is the only bridge.
- The API deploy is a script, not a workflow. Moving it into Actions needs an Entra app with a
  federated credential for this repository.
- The by-carrier count shows document pages as "Unknown", because that is how they are stored.
  The overview says so in a note.
- The ingest limits found in session 1's review are unchanged (none reachable while nobody can
  write): printers saved outside the job's transaction, a retried post without `clientJobId`
  can store twice, printer-name collation, importer grouping, no chunking or back-off in the
  importer, count and page as two queries, `copies` summed as 32-bit.

## Working rules

- Branch per piece of work, PR, merge once CI is green.
- `./run-dotnet.sh format` and `./run-dotnet.sh test` before an API commit; in `web/`,
  `npx prettier --check src e2e`, `npm test` and `npm run e2e` before a web commit.
- A schema change is a new migration, never an edit to an old one.
- Run gitleaks before pushing: `docker run --rm -v "$PWD:/repo" ghcr.io/gitleaks/gitleaks:latest git /repo --redact`.

## Still placeholder

- All data anywhere near this service is demo data, and the app says so on every page.
  There is no real print history in it.

## Asks

- 261211-092214-d8ec#1 (build the print history service): done. Session 1 built the API; session 2
  built the Angular app, deployed both at $0, added browser tests to CI and against the live
  site, and finished the README. Notes sent to PARSAJ-SITE and RESUMES; the plan doc is marked.
