# CampusMarket

[![CI](https://github.com/sara-giulia/campus-app/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/sara-giulia/campus-app/actions/workflows/build.yml)
[![Quality Gate](https://sonarcloud.io/api/project_badges/measure?project=sara-giulia_campus-app&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=sara-giulia_campus-app)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=sara-giulia_campus-app&metric=coverage)](https://sonarcloud.io/component_measures?id=sara-giulia_campus-app&metric=coverage)
[![Mutation score](https://img.shields.io/badge/mutation-100%25-brightgreen)](MUTATION.md)

The CI badge reflects the `Build, test and analyze` workflow on `main`
(`.github/workflows/build.yml`: restore, build, test with coverage, SonarCloud
analysis). The SonarCloud Quality Gate is the one from SonarCloud's "New Code"
settings: every rule's severity threshold is left at `0%` for the gate (we do
not block on code smells or duplications on new code), and the only hard check
is **Coverage on New Code = 100%**, which the `build` job waits for and fails
the PR check against (`sonar.qualitygate.wait`). The Coverage badge shows the
same metric SonarCloud computes from `**/coverage.opencover.xml`, with
`Program.cs`, `Migrations/`, `ml/`, `load-tests/` and `frontend/` excluded (see
`sonar.coverage.exclusions` in `build.yml`). The Mutation badge is a static
`shields.io` shield for the Stryker.NET score (see [MUTATION.md](MUTATION.md)):
week 6 killed 2742 of 2742 mutants over `Domain/` and `Features/**/*Handler.cs`.
There is no Stryker Dashboard upload, so the badge value is maintained in this
README when the score in `MUTATION.md` changes.

A second-hand marketplace for students on campus: textbooks, problem sets, laptops and lab equipment.
Sellers publish listings, buyers reserve them, and an AI module suggests a fair asking price.

## How to run

1. Local development secrets (first clone only). The dev database password, JWT key and seeded admin do not live in `appsettings.Development.json` anymore; set them once in your user-secrets store so secret scanners never see them in git. From the repository root:

   ```
   dotnet user-secrets set "ConnectionStrings:CampusMarket" "Host=localhost;Port=5433;Database=campusmarket;Username=campusmarket;Password=campusmarket" --project src/CampusMarket.Api
   dotnet user-secrets set "Jwt:Key" "campusmarket-development-key-change-me-0123456789" --project src/CampusMarket.Api
   dotnet user-secrets set "Seed:AdminEmail" "admin@campusmarket.ro" --project src/CampusMarket.Api
   dotnet user-secrets set "Seed:AdminPassword" "Admin12345" --project src/CampusMarket.Api
   ```

   None of the values above is a real credential: PostgreSQL only listens on loopback, and the API only seeds the Admin in the Development environment.

2. Start PostgreSQL: `docker compose up -d db` (port **5433** on your machine; the connection string above points at it). Docker must be running. The API creates the tables itself at startup (EF Core migrations), and the data stays in the `campusmarket-pg` volume, so it is not lost when you restart the API or run `docker compose down` (`docker compose down -v` removes it).
3. Start the API: open `CampusMarket.sln` and run the **http** profile, or run `dotnet run --project src/CampusMarket.Api --launch-profile http`. It listens on `http://localhost:5112`. For the search by meaning, run `ml/scripts/download-search-model.sh` once before (Git Bash; ~200 MB, see [Search by meaning](#search-by-meaning)); without it the search works on words only. For the category from a photo, also run `ml/scripts/download-photo-model.sh` (~89 MB, see [Category from a photo](#category-from-a-photo)); without it the form simply shows no suggestion from the photo.
4. In Postman: **Import** (`Ctrl+O`) the file `postman/CampusMarket.postman_collection.json`.
5. Right-click the **CampusMarket** collection → **Run collection** → **Run**. Every request has tests; the `baseUrl` collection variable is `http://localhost:5112` (change it if your port is different).
6. API documentation (Development only): open `http://localhost:5112/scalar` in a browser to see every endpoint. The OpenAPI document is at `http://localhost:5112/openapi/v1.json`.

Tests: `dotnet test` from the repository root. The integration tests start their own PostgreSQL in Docker (Testcontainers, `pgvector/pgvector:pg17`, one container for the whole run, one database per test), so **Docker must be running**; they never use the database on port 5433. The evaluation of the search model in `CampusMarket.ML.Tests` is skipped when the model was not downloaded. The browser tests of the frontend (Playwright): [End-to-end tests](#end-to-end-tests-playwright). Load tests (k6 in Docker) and their results: [LOAD-TESTS.md](LOAD-TESTS.md).

### Web frontend

The web interface is in `frontend/` (React + Vite + TypeScript). It needs Node.js 20 or newer and the API running on `http://localhost:5112`.

```
cd frontend
npm install
npm run dev
```

It opens on `http://localhost:5173`. The API allows only the origins in `Cors:AllowedOrigins` (`appsettings.json`: `http://localhost:5173` and the deployed frontend, `https://campus-app-pucf.onrender.com`); for another address set `Cors__AllowedOrigins__2` in the API's environment. The frontend calls the API on its own origin (Vite forwards `/api` to `http://localhost:5112`), so remove `VITE_API_URL` from an old `frontend/.env.local`. How the frontend is organised (where to add a page, the API client, login): [frontend/README.md](frontend/README.md).

Admin page `/admin/categories` (menu **Categorii**, Admins only): change the display name, the description and the active flag of the 5 base categories. A deactivated category is not offered for new listings.
Admin page `/admin/models` (menu **Modele ML**, Admins only): start a retraining of the category and spam models, follow it, compare the versions and activate one (see [Model retraining](#model-retraining)). It also lists every other ML model of the API, read-only: whether it is loaded, when it was trained and its key test metrics (see [ML model catalog](#ml-model-catalog)).
Listings that are already `Active` in a deactivated category stay visible: they still appear in `GET /api/v1/listings`, can be filtered by that category (`?category=...`), and `GET /api/v1/listings/{id}` still returns them. Deactivating only stops new listings (create, move by edit, publish of a draft).

### With Docker

1. `cp .env.example .env` once in the repository root. The file carries the dev defaults (JWT key, seeded admin, PostgreSQL password); `docker compose` refuses to start without it, so secret scanners do not see the values in the committed YAML.
2. `docker compose up --build` from the repository root. The API listens on `http://localhost:5080` (port 8080 inside the container).
3. Check that it runs: `docker compose ps` shows `healthy`, and `GET http://localhost:5080/health` answers `200 Healthy`.
4. In Postman, set the `baseUrl` collection variable to `http://localhost:5080` and run the collection.

- `docker-compose.yml` sets `ASPNETCORE_ENVIRONMENT=Development`, so the container uses the development JWT key and the seeded Admin from `.env` (the defaults are in `.env.example`; `docker compose` refuses to start if any value is missing). It is a local demo, not a production setup.
- The container runs as the non-root user of the .NET image. The API talks to the `db` service (PostgreSQL 17, `ConnectionStrings__CampusMarket` in `docker-compose.yml`), whose data is in the named volume `campusmarket-pg`; the uploaded photos are in `/app/data/photos` on the volume `campusmarket-data`. Both are kept after `docker compose down`; `docker compose down -v` removes them and starts from an empty database. `docker compose up -d db` starts only the database (port 5433), for running the API on the host.
- The image has a Docker health check on `/health` (every 30 s). `docker compose ps` shows the container as `healthy` once the API answers and can reach the database, and `unhealthy` after three failed checks.
- The image build downloads the search model (`ml/scripts/download-search-model.sh`) and the photo model (`ml/scripts/download-photo-model.sh`), both checked by SHA-256, and fails if one of the trained models (`price-regression.zip`, `category-classification.zip`, `spam-detection.zip`, `similar-listings.zip`, `message-spam.zip`), the search model, the photo model or `photo-category-prompts.json` was not copied to `ml-models/`.
- The `db` service uses `pgvector/pgvector:pg17` (PostgreSQL 17 with the `vector` extension); an existing `campusmarket-pg` volume keeps working.
- CI has a `docker` job that builds the image, starts it with `docker compose up --wait` (it waits for `healthy`) and calls `/health`.

### Deploy

The `.github/workflows/deploy.yml` workflow runs on every push to `main`
(and on `workflow_dispatch`): first it restores, builds and runs the full
test suite; then — only if the tests pass — it builds the Docker image from
the repository's `Dockerfile` and pushes it to GitHub Container Registry as
`ghcr.io/<owner>/campus-app` with two tags, `latest` and the full commit
SHA (so a specific build can be pinned if `latest` has to be rolled back).
Login to GHCR uses the built-in `GITHUB_TOKEN`
(`permissions: packages: write, contents: read`); no secret has to be
added for the publish step.

As a final step, if a `RENDER_DEPLOY_HOOK` repository secret is set, the
workflow `curl`s it to trigger a redeploy of the Render service. The step
is skipped when the secret is not set, so the pipeline works end-to-end
before Render is wired up and remains idempotent afterwards.

#### Render (free web service) setup

1. In Render, create a new **Web Service** and choose
   **Deploy an existing image from a registry**. Use the image URL
   `ghcr.io/<owner>/campus-app:latest` (replace `<owner>` with the GitHub
   user or org that hosts the repository). The image is public, so no
   registry credentials are needed. Pin to a specific commit SHA tag if a
   reproducible build matters more than always running `latest`.
2. Set the **Health Check Path** to `/health`. Render polls it to decide
   whether the instance is up; the API returns `200 Healthy` only when it
   can reach the database.
3. Leave the port setting on its default. Render passes the public port
   through the `PORT` environment variable; the API reads it at startup
   (`Program.cs`) and binds to `http://0.0.0.0:$PORT`.
4. Configure the environment variables below under
   **Environment → Environment Variables**. Only names appear here; the
   values are chosen in Render and never committed to the repository.

   | Name | Required | Purpose |
   |---|---|---|
   | `ASPNETCORE_ENVIRONMENT` | yes | Set to `Production`. Triggers the JWT fail-fast check below. |
   | `Jwt__Key` | yes | Random string of **at least 32 characters** used to sign JWTs. The API refuses to start in Production if it is missing or shorter than 32 characters. |
   | `ForwardedHeaders__KnownNetworks__0` | recommended | CIDR range the Render proxy connects from, for example `10.0.0.0/8` (check the proxy's address once in the Render logs). Only from this range (and loopback) the API trusts the last `X-Forwarded-For` / `X-Forwarded-Proto` entry, so the rate limiter and the logs see the real client IP. Unset: the forwarded headers are ignored and every caller shares the proxy's IP. A malformed range stops the API at startup. See [SECURITY.md](SECURITY.md). |
   | `Seed__AdminEmail` | optional | Email of the first Admin created on startup. Leave unset to skip the admin seed. |
   | `Seed__AdminPassword` | optional | Password of the first Admin. Needed only when `Seed__AdminEmail` is set. |
   | `ConnectionStrings__CampusMarket` | yes | Npgsql connection string of the PostgreSQL database, for example `Host=<host>;Port=5432;Database=campusmarket;Username=<user>;Password=<password>` (we use a free Neon or Supabase database: the free Render PostgreSQL expires). Add `SSL Mode=Require` for a hosted database. It must be in this key/value form: a `postgresql://...` URL, as Neon shows it, does not work, and the API refuses to start in Production without this variable. The API runs the migrations on this database at startup. There is no default in Production. |
   | `Seed__DemoData` | optional | `true` seeds a demo member and a few published listings when the database is empty, so a fresh Render instance has something to browse. Off by default and never on in tests. |
   | `Seed__DemoPassword` | optional | Password for the demo student account created when `Seed__DemoData=true`. Must be at least 8 characters. If missing or shorter, the demo listings are still seeded but the demo member is skipped (a warning is written to the log). The demo member always has the `Student` role. |
   | `Storage__S3__ServiceUrl` | recommended | S3-compatible endpoint. For Supabase Storage: `https://<project>.supabase.co/storage/v1/s3` (one project). When set together with `Storage__S3__AccessKey` and `Storage__S3__SecretKey`, the API saves photos (uploads, thumbnails, WebP, generated illustrations) in the bucket instead of the local disk, so they survive a redeploy. Leave all three unset to use local storage; a warning is logged at startup in Production because Render wipes the container's own filesystem on every deploy. |
   | `Storage__S3__Region` | with `Storage__S3__ServiceUrl` | Any region (path-style requests are forced), for example `eu-central-1`. Used only for request signing. |
   | `Storage__S3__Bucket` | with `Storage__S3__ServiceUrl` | Bucket name. Create a bucket in Supabase Storage first and mark it public, for example `photos`. |
   | `Storage__S3__PublicBaseUrl` | with `Storage__S3__ServiceUrl` | Public base URL of the bucket, used in the 302 answered by `GET /api/v1/photos/{id}`. For Supabase: `https://<project>.supabase.co/storage/v1/object/public/<bucket>`. |
   | `Storage__S3__AccessKey` | with `Storage__S3__ServiceUrl` | S3 access key for the bucket. **Only set as an env var** — never commit it to `appsettings.*`. For Supabase: generate an S3 access key in **Project Settings → Storage → S3 Connection**. |
   | `Storage__S3__SecretKey` | with `Storage__S3__ServiceUrl` | S3 secret key paired with `Storage__S3__AccessKey`. **Only set as an env var**, never committed. |
   | `GOOGLE_CLIENT_ID` (GitHub Actions **variable**, not a Render variable) | for Google sign-in | The OAuth Web client id, the same value as `Google__ClientId` on Render. The frontend reads it at build time (`VITE_GOOGLE_CLIENT_ID`), so `deploy.yml` passes it to the Docker build; setting it only on Render does nothing and the "Continue with Google" button stays hidden. Add it under **Settings → Secrets and variables → Actions → Variables**, then rerun Deploy. |
   | `Ml__Retraining__GitHub__Token` | for retraining | GitHub token that may start the `retrain.yml` workflow: a fine-grained personal access token on this repository with **Actions: Read and write** (nothing else). Without it `POST /api/v1/admin/ml/retraining` answers 503 `Retraining.Disabled`; the app still starts. **Only set as an env var**, never committed or logged (see [Model retraining](#model-retraining)). |
   | `DEEPL_API_KEY` | optional | DeepL API key for the listing translation (see [Listing translation](#listing-translation)). A key ending with `:fx` is a Free key. **Only set as an env var**, never committed. Without it the translation answers 503 `Translation.Unavailable`; the app still starts. |
   | `Push__VapidPublicKey`, `Push__VapidPrivateKey`, `Push__VapidSubject` | optional | VAPID key pair and contact (`mailto:` or https) for [Web Push](#web-push-notifications). **Only set as env vars**, never committed. Without all three, push is off; the app still starts. |
   | `ImageGeneration__Provider` | optional | `Svg` (default), `Cloudflare` or `Ollama`: who draws the picture of a listing without photos (see *Generated images for listings without photos*). |
   | `ImageGeneration__Cloudflare__AccountId` | with `Cloudflare` | Cloudflare account id for Workers AI. **Only set as an env var**. Without it (or the token) the SVG is used and a warning is logged. |
   | `ImageGeneration__Cloudflare__ApiToken` | with `Cloudflare` | Cloudflare API token with the Workers AI permission. **Only set as an env var**, never committed. |
   | `ImageGeneration__DailyLimit` | optional | Calls to the image model per UTC day (default 100); past it the SVG is used. |
   | `RateLimiting__LoginPermitLimit` | no, leave unset | Login attempts per minute per IP for the `login` policy (login, 2FA code check, resend-code, forgot-password). Default **5**, which production keeps; only the e2e tests raise it to 50 (`e2e.yml` and the local e2e command, see [End-to-end tests](#end-to-end-tests-playwright)). |
   | `RateLimiting__PhotoSearchPermitLimit` | no, leave unset | Photo searches per minute per IP for the `photo-search` policy (`POST /listings/search/photo`). Default **5**, which production keeps; no test raises it (the e2e tests do not search by photo). |

5. Set up the deploy hook (optional but recommended). In Render, open
   **Settings → Deploy Hook** on the service, copy the URL, and add it as a
   GitHub repository secret named `RENDER_DEPLOY_HOOK`. Future pushes to
   `main` will then rebuild the image, push it to GHCR, and tell Render to
   pull it.

#### Free-plan limits to know about

- **Sleep after 15 minutes of inactivity.** The first request after a
  sleep wakes the instance; typical cold-start latency is tens of seconds.
  Render's uptime checks keep the service warmer than no traffic at all,
  but there is no hard guarantee it stays up.
- **No persistent disk on the free tier.** The data is in PostgreSQL, a separate server, so it survives a redeploy or a cold start of the web service (it lasts as long as the PostgreSQL instance does; check the retention limit of the plan you use). The container's own filesystem is reset on every redeploy and every cold start, so the photos stored only on disk (`/app/data/photos`) are wiped whenever a new image is pulled or the instance is rebuilt; set the `Storage__S3__*` environment variables above to send them to Supabase Storage (S3-compatible) instead, which survives redeploys without a paid Render disk. `Seed__DemoData=true` only adds the demo data when the database is empty.
- **One instance, no scaling.** Fine for a student demo, not for traffic.

### Database backup

The `.github/workflows/db-backup.yml` workflow backs up the Neon database every night at 01:00 UTC (03:00 in Bucharest in winter, 04:00 in summer) and on demand (**Actions → Database backup → Run workflow**). It runs `pg_dump` 17 (the same major version as our PostgreSQL 17) in custom format (`-Fc`, compressed), checks that `pg_restore --list` can read the dump, encrypts it with `gpg --symmetric` (AES256), deletes the unencrypted dump and uploads only the encrypted `.dump.gpg` file as an artifact. **The dumps are encrypted because the repository is public:** anyone signed in to GitHub can download its artifacts, so a plain dump would give them the whole database. Before the upload the job checks that the file is really encrypted (it is not a valid `pg_dump` file and gpg sees an AES256 passphrase packet). The connection string comes from the `NEON_DATABASE_URL` repository secret (the `postgresql://...` URL from the Neon console) and the passphrase from the `BACKUP_PASSPHRASE` secret; neither is ever printed, and the job fails with a clear error when one of them is missing.

- **The passphrase:** the team keeps `BACKUP_PASSPHRASE` safely outside GitHub (in a shared password manager); GitHub does not show a secret again after it is saved. **Without the passphrase the backups cannot be restored**, so never change the secret without saving the new passphrase first (older backups still need the old one).
- **Where:** **Actions → Database backup → a run → Artifacts**, one artifact `db-backup-<YYYY-MM-DD>-run<N>` per run, containing `campusmarket-<YYYY-MM-DD>.dump.gpg`. Download it and unzip it.
- **How long:** 14 days (`retention-days: 14`), so the last 14 nightly backups are always there; older ones are deleted by GitHub.
- **Decrypt first:** type the passphrase only into your shell, never into a file: `read -rs BACKUP_PASSPHRASE` in Git Bash (it is not echoed and `read` keeps it out of the shell history), paste it, then `export BACKUP_PASSPHRASE`. `gpg -d` below decrypts straight into `pg_restore`, so the plain dump is never written to disk either. Run `unset BACKUP_PASSPHRASE` when you are done.
- **Restore into a local database** (the docker-compose `db`, which already has `pg_restore` 17 and pgvector), into a new empty database so nothing is overwritten:

  ```
  docker compose up -d db
  docker compose exec db createdb -U campusmarket -T template0 campusmarket_restore
  printf '%s' "$BACKUP_PASSPHRASE" | gpg --batch --pinentry-mode loopback --no-symkey-cache --passphrase-fd 0 -d campusmarket-2026-11-26.dump.gpg \
    | docker compose exec -T db pg_restore -U campusmarket --no-owner --no-acl --exit-on-error -d campusmarket_restore
  ```

  To use it, point `ConnectionStrings__CampusMarket` at `Database=campusmarket_restore`.
- **Restore into Neon:** first create an empty target (a new branch or a new database in the Neon console), copy its `postgresql://...` URL, and (like the passphrase) type it only into your shell, never into a file (`read -rs NEON_DATABASE_URL` in Git Bash, then paste it; `export NEON_DATABASE_URL`). Then, with `pg_restore` 17 from Docker:

  ```
  printf '%s' "$BACKUP_PASSPHRASE" | gpg --batch --pinentry-mode loopback --no-symkey-cache --passphrase-fd 0 -d campusmarket-2026-11-26.dump.gpg \
    | docker run --rm -i -e NEON_DATABASE_URL postgres:17 sh -c 'pg_restore --dbname="$NEON_DATABASE_URL" --no-owner --no-acl --exit-on-error'
  ```

  To overwrite an existing database instead, add `--clean --if-exists` (it drops the objects first). Check the data, then change `ConnectionStrings__CampusMarket` in Render to the new branch/database.
- **Second safety net:** Neon also has its own point-in-time restore (the branch's **Restore** option in the console, or a new branch created from an earlier moment): it brings the database back to any moment inside the plan's history window (a few hours to days on the free plan), without a dump. Use it for "undo the last hour"; use the nightly dumps when the problem is older than that window or the Neon project itself is lost.

---

## Table of contents

1. [Team](#1-team)
2. [Project overview](#2-project-overview)
3. [Use cases](#3-use-cases)
4. [Domain model](#4-domain-model)
5. [Key flows](#5-key-flows)
6. [Architecture](#6-architecture)
7. [Work packages](#7-work-packages)
8. [How we work](#8-how-we-work)

Architecture diagrams (Mermaid, in Romanian): [docs/architecture.md](docs/architecture.md)

---

## 1. Team

| # | Name | GitHub |
|---|------|--------|
| 1 | Matasel Sara Giulia | `@sara-giulia` |
| 2 | Ilenei Ancuta-Bianca | `@Anca110` |
| 3 | Coman Carina | `@Carinacoman` |
| 4 | Preutu-Grigore Diana-Smaranda | `@dianapreutu` |

## 2. Project overview

| | |
|---|---|
| **Domain** | Second-hand marketplace for students |
| **Aggregates** | `Member`, `Listing`, `Reservation` |
| **Business slices** | 9 (see [Use cases](#3-use-cases)) |
| **Hard rule** | Two buyers reserve the same listing at the same moment: one succeeds, the other gets **409 Conflict** from the `Version` check |
| **AI module** | `SuggestPrice`: ML.NET regression that suggests an asking price with a range |

### Business rules

- A listing has a title, category, condition (`New`, `Good`, `Worn`), asking price, an optional description (at most 1000 characters), status (`Draft`, `Active`, `Reserved`, `Sold`, `Hidden`, `Expired`) and a `Version` for optimistic concurrency.
- A draft needs only a title: category, condition, price and photos are optional while it is a draft. Publishing requires category, condition and price (photos stay optional: a listing published without photos gets a generated illustration). Every listing that is not a draft has all three, so the search, similar listings, the price suggestion and the other readers of category/condition/price only ever see complete listings and skip drafts. Migration `MakeDraftListingFieldsOptional` makes the three columns nullable. In the frontend, "Salvează ca ciornă" checks only the title and goes to "Anunțurile mele"; "Publică" checks everything. "Anunțurile mele" has two sections, "Ciorne" first (each with Editează and Publică) and "Publicate" (active, reserved, sold, expired and hidden, with their badges), and every row shows a small cover thumbnail, or the category illustration when the listing has no photo.
- A reservation **expires after 48h** (computed with `TimeProvider`).
- A published listing **expires after 30 days** (`Listings:ExpiryDays`) if it is still `Active`; the seller renews it with one click.
- A buyer can hold **at most 3 active reservations**.
- A seller **cannot reserve their own listing**.
- A **sold** listing cannot be reserved.
- The AI price is only a **suggestion**: it is never applied automatically, the seller decides.

### Tech stack

- .NET 11, ASP.NET Core **minimal APIs** (moved from .NET 10 in week 8; the OpenAPI document is now version 3.2, Scalar shows it as before)
- **Vertical slices** with hand-written **CQRS** handlers (commands and queries)
- **Repository + Unit of Work** over **EF Core** with **PostgreSQL** (Npgsql; migrations run at startup)
- `Result<T>` for expected errors (no exceptions for business rule violations)
- A global exception handler that answers with **ProblemDetails** (see [Error format](#error-format))
- `TimeProvider` for anything that depends on the clock
- **xUnit** with hand-written fakes
- **Postman** collections for API tests
- **SonarQube Cloud** for code quality and coverage, with a quality gate of **100% coverage on new code**
- CI: the `build` job (`.github/workflows/build.yml`) fails the PR check when the SonarCloud Quality Gate fails (coverage on new code included), and it is a required check on `main`
- **ML.NET** (`Microsoft.ML`, `Microsoft.ML.FastTree`, `Microsoft.ML.LightGbm`) for the AI module
- **React + Vite + TypeScript** for the web frontend (`frontend/`), with React Router

## 3. Use cases

### Actors

- **Member**: any registered student. A member acts as a **Seller** when they manage their own listings and as a **Buyer** when they reserve someone else's listing.
- **Visitor**: browses listings without acting on them.

```mermaid
flowchart LR
    Visitor((Visitor))
    Seller((Seller))
    Buyer((Buyer))

    subgraph CampusMarket
        UC1[Register as member]
        UC2[Browse and filter listings]
        UC3[View listing details]
        UC4[Create listing draft]
        UC5[Get suggested price]
        UC6[Publish listing]
        UC7[Confirm sale]
        UC8[Reserve listing]
        UC9[Cancel reservation]
        UC10[View my reservations]
    end

    Visitor --> UC1
    Visitor --> UC2
    Visitor --> UC3
    Seller --> UC4
    Seller --> UC5
    Seller --> UC6
    Seller --> UC7
    Buyer --> UC8
    Buyer --> UC9
    Buyer --> UC10
```

### Use cases mapped to slices

| Use case | Slice | Endpoint (planned) | Rules checked |
|---|---|---|---|
| Register as member | `CreateMember` | `POST /api/v1/members` | unique email |
| Create listing draft | `CreateListing` | `POST /api/v1/listings` | only the title is required; `category`, `condition` and `price` may be null on a draft (when sent they must be valid, price > 0) |
| Publish listing | `PublishListing` | `POST /api/v1/listings/{id}/publish` | only the owner or an Admin; only from `Draft`; the draft must have category, condition and price (`Listing.CategoryRequired` / `ConditionRequired` / `PriceRequired`) |
| Renew expired listing | `RenewListing` | `POST /api/v1/listings/{id}/renew` | only the owner; only from `Expired`; the category must be active |
| Browse and filter listings | `GetListings` | `GET /api/v1/listings?category=&minPrice=&maxPrice=&page=&pageSize=` | only `Active` listings; paging |
| View listing details | `GetListingById` | `GET /api/v1/listings/{id}` | 404 if missing; a `Draft` or `Hidden` listing is seen only by its seller or an Admin (404 for everyone else) |
| Reserve listing | `ReserveListing` | `POST /api/v1/listings/{id}/reservations` | not own listing; only `Active` (so not sold); max 3 active; **409 on concurrent reservation** (`Concurrency.Conflict`, see [Error format](#error-format)) |
| Cancel reservation | `CancelReservation` | `DELETE /api/v1/listings/{id}/reservations/{reservationId}` | the buyer, the seller or an Admin; only if active |
| Confirm sale | `ConfirmSale` | `POST /api/v1/listings/{id}/confirm-sale` | only the seller; only if `Reserved` |
| View my reservations | `GetMyReservations` | `GET /api/v1/members/me/reservations` | only your own (the member comes from the token); expired reservations shown as expired |
| View my listings | `GetMyListings` | `GET /api/v1/members/me/listings` | only your own (the member comes from the token); every status, newest first, each with its cover photo |
| Live events | `StreamMyEvents` | `GET /api/v1/members/me/events` | only your own events (the member comes from the token); Server-Sent Events, the connection stays open |
| Member | `GetMyProfile` | `GET /api/v1/members/me` | anyone logged in; only their own profile | 200, 401, 404 |
| Member | `UpdateMyProfile` | `PUT /api/v1/members/me` | anyone logged in; only their own name (the email does not change) | 204, 400 `Member.InvalidName`, 401, 404 |
| Member | `GetPublicProfile` | `GET /api/v1/members/{id}/profile` | everyone; no email and no role in the response, only `Active` listings | 200, 404 `Member.NotFound` |
| Get suggested price | `SuggestPrice` (AI) | `POST /api/v1/listings/price-suggestion` | suggestion only, never applied |
| Get suggested category | `SuggestCategory` (AI) | `POST /api/v1/listings/category-suggestion` | suggestion only, the seller still picks the category |
| Report a listing | `ReportListing` | `POST /api/v1/listings/{id}/reports` | not own listing; only `Active` or `Reserved`; at most once per member |
| See reported listings | `GetReportedListings` | `GET /api/v1/moderation/listings` | Admins only; hidden listings left out |
| Hide a listing | `HideListing` | `POST /api/v1/moderation/listings/{id}/hide` | Admins only; only `Active` or `Reserved` |
| Review the seller | `AddReview` | `POST /api/v1/listings/{id}/reviews` | only the buyer; only after the sale is confirmed; rating 1 to 5; once per sale |
| See a member's reviews | `GetMemberReviews` | `GET /api/v1/members/{id}/reviews` | public; newest first, with the average rating |
| Write to the seller | `StartConversation` | `POST /api/v1/listings/{id}/conversations` | not own listing; a new conversation only on an `Active` or `Reserved` listing; one conversation per buyer and listing |
| Answer in a conversation | `SendMessage` | `POST /api/v1/conversations/{id}/messages` | only the buyer and the seller |
| Read a conversation | `GetConversation` | `GET /api/v1/conversations/{id}` | only the buyer and the seller |
| See my conversations | `GetMyConversations` | `GET /api/v1/members/me/conversations` | as buyer and as seller; the latest message first |
| Count my unread messages | `GetUnreadMessages` | `GET /api/v1/members/me/conversations/unread` | only your own conversations |
| Mark a conversation read | `MarkConversationRead` | `POST /api/v1/conversations/{id}/read` | only the buyer and the seller |
| Offer a price | `MakeOffer` | `POST /api/v1/listings/{id}/offers` | not own listing; only `Active`; amount > 0; at most one `Pending` offer per buyer and listing |
| Answer an offer | `AcceptOffer`, `RejectOffer`, `CounterOffer` | `POST /api/v1/offers/{id}/accept` / `reject` / `counter` | only the side that did not propose it; only `Pending`; accepting reserves the listing at that price |
| Withdraw an offer | `WithdrawOffer` | `POST /api/v1/offers/{id}/withdraw` | only the buyer, only their own `Pending` offer |
| Block a member | `BlockMember`, `UnblockMember` | `POST` / `DELETE /api/v1/members/{id}/block` | not yourself, not an Admin, and an Admin blocks nobody (it suspends instead); idempotent (204); the blocked member can no longer write to you, make offers or reserve your listings. An older block that involves an Admin is ignored |
| See blocked members | `GetMyBlocked` | `GET /api/v1/members/me/blocked` | only your own blocks |
| Add a photo | `UploadPhoto` | `POST /api/v1/listings/{id}/photos` | only the seller; JPEG, PNG or WebP; at most 10 MB and 40 megapixels; at most 5 per listing; saved as WebP without EXIF, with a thumbnail |
| Remove a photo | `DeletePhoto` | `DELETE /api/v1/listings/{id}/photos/{photoId}` | only the seller |
| Reorder the photos | `ReorderPhotos` | `PUT /api/v1/listings/{id}/photos/order` | only the seller; the ids must be exactly the photos of the listing |
| See the photos | `GetListingPhotos`, `GetPhotoFile` | `GET /api/v1/listings/{id}/photos`, `GET /api/v1/photos/{id}`, `GET /api/v1/photos/{id}/thumbnail` | the photo list follows the listing's visibility (a draft or a hidden listing: seller or Admin only); the image itself is public |

All endpoints are versioned under `/api/v1/` (see [Design decisions](#design-decisions)).

### Implemented so far

| Resource | Slice | Endpoint | Who may call it | Responses |
|---|---|---|---|---|
| Listing | `CreateListing` | `POST /api/v1/listings` | anyone logged in; the seller is the user in the token | 201 + `Location`, 400, 401, 409 |
| Listing | `GetListingById` | `GET /api/v1/listings/{id}` | everyone; a `Draft` or `Hidden` listing only for its seller or an Admin | 200, 404 (also a draft or hidden listing that is not yours) |
| Listing | `GetListings` | `GET /api/v1/listings` | everyone | 200, 400 (see [Searching listings](#searching-listings)) |
| Listing | `UpdateListing` | `PUT /api/v1/listings/{id}` | the seller or an Admin | 204, 400 (also `Listing.CategoryRequired`, `Listing.ConditionRequired`), 401, 403 `Listing.NotOwner`, 404 |
| Listing | `DeleteListing` | `DELETE /api/v1/listings/{id}` | the seller or an Admin | 204, 401, 403 `Listing.NotOwner`, 404 |
| Member | `CreateMember` | `POST /api/v1/members` | Admins only (students use `Register`) | 201 + `Location`, 400, 401, 403, 409 |
| Member | `GetMemberById` | `GET /api/v1/members/{id}` | everyone; the `email` only for the member themself or an Admin (left out of the JSON for anyone else) | 200, 404 |
| Member | `GetMembers` | `GET /api/v1/members?q=&page=&pageSize=&sort=` | anyone logged in; see [Searching members](#searching-members) (the `email` and the search by email only for an Admin) | 200 `{ items, count, totalCount, page, pageSize, totalPages }`, 400 `Members.InvalidPage` / `Members.InvalidPageSize` / `Members.QueryTooLong` / `Members.InvalidSort`, 401 |
| Member | `UpdateMember` | `PUT /api/v1/members/{id}` | the member or an Admin | 204, 400, 401, 403 `Member.NotOwner`, 404, 409 |
| Member | `DeleteMember` | `DELETE /api/v1/members/{id}` | the member or an Admin | 204, 401, 403 `Member.NotOwner`, 404 |
| Listing | `PublishListing` | `POST /api/v1/listings/{id}/publish` | the seller or an Admin | 204, 400 `Listing.NotDraft`, 400 `Listing.CategoryRequired` / `Listing.ConditionRequired` / `Listing.PriceRequired` (the first one the draft is missing), 401, 403 `Listing.NotOwner`, 404 |
| Listing | `RenewListing` | `POST /api/v1/listings/{id}/renew` | the seller only (not an Admin) | 204 (back to `Active`, new `expiresAt`), 400 `Listing.NotExpired` / `Listing.CategoryInactive`, 401, 403 `Listing.NotOwner`, 404 `Listing.NotFound` |
| Listing | `SuggestPrice` | `POST /api/v1/listings/price-suggestion` | anyone logged in | 200 `{ suggestedPrice }` (whole lei, ≥ 1), 400 (also `Listing.CategoryRequired`, `Listing.ConditionRequired`), 401 |
| Listing | `SuggestCategory` | `POST /api/v1/listings/category-suggestion` | anyone logged in | 200 `{ category, confidence }` (confidence 0–1; `category` is null when the confidence is below `Ml:Category:MinConfidence`, 0.6, chosen on validation data), 400, 401 |
| Listing | `SuggestPhotoCategory` | `POST /api/v1/listings/category-suggestion/photo` (`multipart/form-data`, field `file`) | anyone logged in | 200 `{ category, confidence }` (from the photo, nothing saved; `category` is null below `Ml:PhotoCategory:MinConfidence`, 0.6), 400 `Photo.Empty`, `Photo.TooLarge`, `Photo.InvalidFormat`, `Photo.TooManyPixels`, 401, 415 (not a form), 503 `PhotoCategory.Unavailable` |
| Listing | `GetSimilarListings` | `GET /api/v1/listings/{id}/similar` | everyone; for a `Draft` or `Hidden` listing only its seller or an Admin | 200 `{ items: [{ id, title, category, condition, price, similarity }] }` (at most 5 Active listings, never the listing itself, most similar first, similarity 0–1), 404 `Listing.NotFound` |
| Listing | `GetListingDuplicates` | `GET /api/v1/listings/{id}/duplicates` | the seller only (not an Admin) | 200 `{ checked, items: [{ id, title, status, price, createdAt, expiresAt, similarity }] }` (at most 3 of the seller's `Active` / `Reserved` / `Expired` listings with similarity ≥ `Ml:Duplicates:Threshold`, most similar first, similarity 0–1 with 2 decimals; `checked: false` and no items when the search model is off), 400 `Listing.NotDraft`, 401, 403 `Listing.NotOwner`, 404 `Listing.NotFound`; see [Duplicate listings](#duplicate-listings) |
| Listing | `GetListingShare` | `GET /api/v1/listings/{id}/share` | anyone (same visibility as the listing) | 200 `{ id, title, price, canonicalUrl, ogUrl, imageUrl, description }`; the Share button copies `ogUrl`; 404 `Listing.NotFound` |
| Listing | `GetListingOg` | `GET` / `HEAD /api/v1/listings/{id}/og` | anyone | 200 HTML with the Open Graph tags read by WhatsApp and Facebook, then a redirect to the listing page. `og:image` is `og-image` when the listing has a real photo, otherwise `/og-default.png` (both 1200×630): WhatsApp shows neither the SVG of a generated image nor, reliably, a WebP; 404 `Listing.NotFound` |
| Listing | `GetListingOgImage` | `GET` / `HEAD /api/v1/listings/{id}/og-image` | anyone | 200 `image/jpeg` 1200×630, the first photo that is not an SVG, cropped to fill the frame, cached for a day; 404 `Listing.NotFound` when there is no such photo |
| Report | `ReportListing` | `POST /api/v1/listings/{id}/reports` | anyone logged in; the reporter is the user in the token | 201, 400, 401, 404, 409 `Report.AlreadyExists` |
| Moderation | `GetReportedListings` | `GET /api/v1/moderation/listings?page=&pageSize=` | Admins only | 200, 400, 401, 403 |
| Moderation | `HideListing` | `POST /api/v1/moderation/listings/{id}/hide` | Admins only | 204, 400 `Listing.AlreadyHidden` / `Listing.CannotHide`, 401, 403, 404 |
| Moderation | `DismissReports` | `POST /api/v1/moderation/listings/{id}/dismiss-reports` | Admins only | 204, 400 `Report.NoPendingReports`, 401, 403, 404 |
| Member report | `ReportMember` | `POST /api/v1/members/{id}/reports` (body `{ "reason": "...", "conversationId": null }`) | anyone logged in; the reporter is the user in the token | 201 `{ id, reportedMemberId, createdAt }`, 400 `MemberReport.Self` / `MemberReport.ReasonEmpty` / `MemberReport.ReasonTooLong` / `MemberReport.ConversationInvalid`, 401, 404 `Member.NotFound`, 409 `MemberReport.AlreadyExists` |
| Moderation | `GetReportedMembers` | `GET /api/v1/moderation/members?page=&pageSize=` | Admins only | 200 `{ items, count, totalCount, page, pageSize }` (members with pending reports, and members suspended now even without one), 400 `Moderation.InvalidPage` / `Moderation.InvalidPageSize`, 401, 403 |
| Moderation | `DismissMemberReports` | `POST /api/v1/moderation/members/{memberId}/dismiss-reports` | Admins only | 204, 400 `Report.NoPendingReports`, 401, 403, 404 `Member.NotFound` |
| Moderation | `SuspendMember` | `POST /api/v1/moderation/members/{memberId}/suspend` (body `{ "reason": "...", "until": "2026-12-31T21:59:59Z" }`, `until` null or missing = permanent) | Admins only | 204, 400 `Suspension.ReasonEmpty` / `Suspension.ReasonTooLong` / `Suspension.UntilInPast` / `Suspension.TooLong`, 401, 403 `Suspension.Self` / `Member.CannotSuspendAdmin`, 404 `Member.NotFound`, 409 `Member.AlreadySuspended` |
| Moderation | `LiftSuspension` | `POST /api/v1/moderation/members/{memberId}/lift-suspension` | Admins only | 204, 401, 403, 404 `Member.NotFound`, 409 `Member.NotSuspended` |
| Review | `AddReview` | `POST /api/v1/listings/{id}/reviews` | the buyer of the sold listing | 201 + `Location`, 400, 401, 403 `Review.NotBuyer`, 404, 409 `Review.AlreadyExists` |
| Review | `GetMemberReviews` | `GET /api/v1/members/{id}/reviews?page=&pageSize=` | everyone | 200, 400, 404 |
| Conversation | `StartConversation` | `POST /api/v1/listings/{listingId}/conversations` | anyone logged in except the seller | 201 + `Location` (first message, or the next one if the conversation exists), 400 `Conversation.OwnListing`, `Conversation.ListingNotAvailable`, `Message.Empty`, `Message.TooLong`, `Message.Spam`, 401, 404 |
| Conversation | `SendMessage` | `POST /api/v1/conversations/{id}/messages` | the buyer or the seller | 201 + `Location`, 400 (also `Message.Spam`), 401, 403 `Conversation.NotParticipant`, 404 `Conversation.NotFound` |
| Conversation | `GetConversation` | `GET /api/v1/conversations/{id}` | the buyer or the seller | 200 (messages and `offers`), 401, 403 `Conversation.NotParticipant`, 404 `Conversation.NotFound` |
| Conversation | `GetMyConversations` | `GET /api/v1/members/me/conversations` | anyone logged in; only their own conversations | 200, 401 |
| Conversation | `GetUnreadMessages` | `GET /api/v1/members/me/conversations/unread` | anyone logged in; only their own conversations | 200 `{ unreadMessages, unreadConversations }`, 401 |
| Conversation | `MarkConversationRead` | `POST /api/v1/conversations/{id}/read` | the buyer or the seller | 204 (also when nothing was unread), 401, 403 `Conversation.NotParticipant`, 404 `Conversation.NotFound` |
| Offer | `MakeOffer` | `POST /api/v1/listings/{id}/offers` (body `{ "amount": 80 }`) | anyone logged in except the seller | 201 `{ conversationId, offer }` + `Location` (the conversation), 400 ValidationProblem `errors.amount` (amount missing, 0 or negative), 400 `Offer.OwnListing` / `Offer.ListingNotActive` / `Offer.AmountTooHigh`, 401, 404 `Listing.NotFound`, 409 `Offer.AlreadyPending` |
| Offer | `AcceptOffer` | `POST /api/v1/offers/{id}/accept` | the side that did not propose the offer | 200 `{ offer, reservation }` (`reservation.agreedPrice`), 400 `Offer.NotPending` / `Offer.ListingNotActive` / `Offer.BuyerReservationLimit`, 401, 403 `Offer.NotRecipient` / `Offer.NotParticipant`, 404 `Offer.NotFound`, 409 `Concurrency.Conflict` |
| Offer | `RejectOffer` | `POST /api/v1/offers/{id}/reject` | the side that did not propose the offer | 200 (the offer), 400 `Offer.NotPending`, 401, 403 `Offer.NotRecipient` / `Offer.NotParticipant`, 404 `Offer.NotFound` |
| Offer | `CounterOffer` | `POST /api/v1/offers/{id}/counter` (body `{ "amount": 90 }`) | the side that did not propose the offer | 200 (the new `Pending` offer), 400 ValidationProblem `errors.amount` (amount missing, 0 or negative), 400 `Offer.NotPending` / `Offer.ListingNotActive` / `Offer.AmountTooHigh`, 401, 403 `Offer.NotRecipient` / `Offer.NotParticipant`, 404 `Offer.NotFound` |
| Offer | `WithdrawOffer` | `POST /api/v1/offers/{id}/withdraw` | the buyer, on their own offer | 200 (the offer), 400 `Offer.NotPending` / `Offer.NotOwnOffer`, 401, 403 `Offer.NotBuyer` / `Offer.NotParticipant`, 404 `Offer.NotFound` |
| Block | `BlockMember` | `POST /api/v1/members/{id}/block` | anyone logged in | 204 (also when already blocked), 400 `Block.Self`, 401, 403 `Block.Admin` / `Block.ByAdmin`, 404 `Member.NotFound` |
| Block | `UnblockMember` | `DELETE /api/v1/members/{id}/block` | anyone logged in | 204 (also when not blocked), 401 |
| Block | `GetMyBlocked` | `GET /api/v1/members/me/blocked` | anyone logged in; only their own blocks | 200 `{ items: [{ memberId, name, blockedAt }] }`, the newest first, 401 |
| Stats | `RecordView` | `POST /api/v1/listings/{id}/views` | public; the member from the token, otherwise the header `X-Visitor-Id` (a random GUID) | 204 (also when not counted), 400 `View.ViewerMissing`, 404 `Listing.NotFound` |
| Stats | `GetListingStats` | `GET /api/v1/listings/{id}/stats?days=30` | the seller or an Admin | 200 `{ listingId, days, from, to, totals, daily }`, 400 `Stats.InvalidDays` (1-365), 401, 403 `Listing.NotOwner`, 404 `Listing.NotFound` |
| Photo | `UploadPhoto` | `POST /api/v1/listings/{listingId}/photos` (`multipart/form-data`, field `file`) | the seller | 201 + `Location`, 400 `Photo.LimitReached`, `Photo.Empty`, `Photo.TooLarge`, `Photo.InvalidFormat`, `Photo.TooManyPixels`, 401, 403 `Photo.NotSeller`, 404, 415 (not a form), 503 `Photo.StorageFailed` |
| Photo | `GetListingPhotos` | `GET /api/v1/listings/{listingId}/photos` | everyone; the photos of a `Draft` or `Hidden` listing only for its seller or an Admin | 200 (sorted by `position`), 404 (also a draft or hidden listing that is not yours) |
| Photo | `GetPhotoFile` | `GET /api/v1/photos/{id}` | everyone | 200 (the image), 404 `Photo.NotFound` |
| Photo | `GetPhotoFile` | `GET /api/v1/photos/{id}/thumbnail` | everyone | 200 (the thumbnail, or the image when the photo has none), 404 `Photo.NotFound` |
| Photo | `DeletePhoto` | `DELETE /api/v1/listings/{listingId}/photos/{photoId}` | the seller | 204, 401, 403 `Photo.NotSeller`, 404 |
| Photo | `ReorderPhotos` | `PUT /api/v1/listings/{listingId}/photos/order` (body `{ "photoIds": [...] }`) | the seller | 200 (the photos in the new order), 400 `Photo.OrderMismatch`, 401, 403 `Photo.NotSeller`, 404 |
| Reservation | `ReserveListing` | `POST /api/v1/listings/{id}/reservations` | anyone logged in; the buyer is the user in the token | 201 + `Location`, 400, 401, 404 |
| Reservation | `CancelReservation` | `DELETE /api/v1/listings/{id}/reservations/{reservationId}` | the buyer, the seller or an Admin | 204, 400 `Reservation.NotActive`, 401, 403 `Reservation.NotAllowed`, 404 |
| Reservation | `ConfirmSale` | `POST /api/v1/listings/{id}/reservations/{reservationId}/confirm` | the seller or an Admin | 204, 400 `Reservation.NotActive` / `Reservation.Expired` / `Listing.Sold`, 401, 403 `Listing.NotOwner`, 404 |
| Reservation | `GetMyReservations` | `GET /api/v1/members/me/reservations` | anyone logged in; only their own reservations | 200 `{ items, count }` (each item has `reviewed` and `agreedPrice`, null without an accepted offer), 401 |
| Listing | `GetMyListings` | `GET /api/v1/members/me/listings` | anyone logged in; only their own listings, in every status, newest first | 200 `{ items, count }` (each item has `expiresAt`, null for a draft never published; `reservedPrice`, what the buyer of the active reservation pays, null without one; `coverPhotoUrl`, the thumbnail URL of the first photo by position (generated images included, the photo URL when there is no thumbnail), null without photos; `category`, `condition` and `price` are null on a draft saved without them). The covers of all the listings come from one query, not one per listing. 401 |
| Member | `StreamMyEvents` | `GET /api/v1/members/me/events` | anyone logged in; only their own events | 200 `text/event-stream` (stays open: `ping`, `notification`, `message`, `read`), 401 |
| Auth | `Register` | `POST /api/v1/auth/register` | everyone, at most 5 registrations per minute per IP | 201 + `Location`, 400, 409, 429 |
| Auth | `Login` | `POST /api/v1/auth/login` | everyone, at most 5 attempts per minute per IP | 200, 401, 429 |
| Auth | `ChangePassword` | `POST /api/v1/auth/change-password` | anyone logged in; only their own password | 204, 400 `Auth.InvalidCredentials` / `Auth.WeakPassword` / `Auth.PasswordsDoNotMatch`, 401, 404 `Member.NotFound` |
| Auth | `Refresh` | `POST /api/v1/auth/refresh` | anyone with a valid refresh token | 200, 401 `Auth.InvalidRefreshToken` |
| Auth | `Logout` | `POST /api/v1/auth/logout` | anyone with a valid refresh token | 204, 401 `Auth.InvalidRefreshToken` |
| Auth | `ForgotPassword` | `POST /api/v1/auth/forgot-password` | everyone, rate-limited like `Login` | 202 with the same body whether the email exists or not, 429 |
| Auth | `ResetPassword` | `POST /api/v1/auth/reset-password` | anyone with a valid reset token | 204, 400 `Auth.WeakPassword` / `Auth.PasswordsDoNotMatch` / `Auth.InvalidResetToken` |
| Favorite | `AddFavorite` | `POST /api/v1/members/me/favorites/{listingId}` | anyone logged in; the member is the user in the token | 201 + `Location`, 400, 401, 404, 409 |
| Favorite | `RemoveFavorite` | `DELETE /api/v1/members/me/favorites/{listingId}` | anyone logged in; only their own favorites | 204, 401, 404 `Favorite.NotFound` |
| Favorite | `GetMyFavorites` | `GET /api/v1/members/me/favorites?page=&pageSize=` | anyone logged in; only their own favorites | 200, 400, 401 |
| Saved search | `CreateSavedSearch` | `POST /api/v1/members/me/saved-searches` | anyone logged in; see [Saved searches](#saved-searches) | 201 + `Location`, 400, 401, 404 `Member.NotFound`, 409 `SavedSearch.AlreadyExists` |
| Saved search | `GetMySavedSearches` | `GET /api/v1/members/me/saved-searches` | anyone logged in; only their own searches | 200 `{ items, count }`, 401 |
| Saved search | `DeleteSavedSearch` | `DELETE /api/v1/members/me/saved-searches/{id}` | anyone logged in; only their own searches | 204, 401, 404 `SavedSearch.NotFound` |
| Weekly digest | `UpdateMyWeeklyDigest` | `PUT /api/v1/members/me/weekly-digest` | anyone logged in; only their own setting; see [Weekly digest](#weekly-digest) | 204, 401, 404 `Member.NotFound` |
| Admin | `GetPriceAccuracy` | `GET /api/v1/admin/ml/price-accuracy` | Admins only | 200 `{ count, mae, mape, perCategory, lastRecords }` (`mae`/`mape` null when `count` is 0), 401, 403 |
| Admin | `GetPriceFeedback` | `GET /api/v1/admin/ml/price-feedback` | Admins only | 200 `text/csv` file `feedback.csv` (header `Title,Description,Category,Condition,Price,IsSpam,TemplateId`, one row per `SaleRecord` whose listing still exists; header only when there are none), 401, 403 |
| Admin | `GetTrainingExamples` | `GET /api/v1/admin/ml/training-examples` | Admins only | 200 `{ count, perLabel: [{ kind, label, count }], latest }` (the 20 newest examples; `count` 0 and empty lists when there are none), 401, 403 |
| Admin | `GetModelVersions` | `GET /api/v1/admin/ml/models/{model}/versions` (`Category` or `Spam`, any case) | Admins only | 200 `{ model, activeVersionId, loadedVersionId, versions }`, newest version first; 401, 403, 404 `ModelVersion.UnknownModel`; see [Model versions](#model-versions) |
| Admin | `ActivateModelVersion` | `POST /api/v1/admin/ml/models/{model}/versions/{versionId}/activate` | Admins only | 204; 400 `ModelVersion.Rejected` / `ModelVersion.Unavailable`, 401, 403, 404 `ModelVersion.NotFound`, 409 `ModelVersion.AlreadyActive`, 500 when the model cannot be loaded (the previous version stays); see [Model versions](#model-versions) |
| Admin | `StartRetraining` | `POST /api/v1/admin/ml/retraining` (no body) | Admins only | 202 `{ runId }` with `Location` to the run; 400 `Retraining.NotEnoughExamples`, 401, 403, 409 `Retraining.AlreadyRunning`, 503 `Retraining.Disabled` / `Retraining.DispatchFailed`; see [Model retraining](#model-retraining) |
| Admin | `GetRetrainingRuns` | `GET /api/v1/admin/ml/retraining/runs?page=&pageSize=` | Admins only | 200 `{ items, totalCount, page, pageSize, totalPages }`, newest first; 400 `Retraining.InvalidPage` / `Retraining.InvalidPageSize`, 401, 403 |
| Admin | `GetRetrainingRun` | `GET /api/v1/admin/ml/retraining/runs/{runId}` | Admins only | 200 the run with its models and, once it succeeded, its versions; 404 `Retraining.RunNotFound`, 401, 403 |
| Admin | `GetMlModels` | `GET /api/v1/admin/ml/models` | Admins only | 200 `{ items: [{ key, file, loaded, retrainable, algorithm, trainedAt, metrics: [{ name, value }] }] }`, the seven models in a fixed order; 401, 403; see [ML model catalog](#ml-model-catalog) |
| Admin | `GetAdminMetrics` | `GET /api/v1/admin/metrics` | Admins only | 200 `{ endpoints: [{ route, requests, errors, averageMs, p95Ms, statusCodes }], mlPredictions: [{ model, count, averageMs }] }`, 401, 403 |
| Admin | `GetAdminDashboard` | `GET /api/v1/admin/dashboard?period=` (`today`, `7d` or `30d`, default `7d`) | Admins only | 200 `{ period, from, to, generatedAt, listings, members, reports, messages, trade, payments, reviews, ml, system }` (database numbers cached 30 s per period); 400 `Dashboard.InvalidPeriod`, 401, 403; see [Admin dashboard](#admin-dashboard) |
| Admin | `GetAuditLog` | `GET /api/v1/admin/audit-log?page=&pageSize=&action=&actorId=&targetType=&targetId=&from=&to=` | Admins only | 200 `{ items, totalCount, page, pageSize, totalPages }`, newest first; 400 `AuditLog.InvalidPage` / `AuditLog.InvalidPageSize` / `AuditLog.InvalidAction` / `AuditLog.InvalidTargetType` / `AuditLog.InvalidRange`, 401, 403; see [Audit log](#audit-log) |
| Category | `GetCategories` | `GET /api/v1/categories` | everyone | 200 `{ items: [{ key, displayName, description, isActive }], count }` (all 5 base categories, active or not) |
| Category | `UpdateCategory` | `PUT /api/v1/categories/{category}` (`{ displayName, description, isActive }`) | Admins only | 204, 400 `Category.IsActiveRequired` / `Category.DisplayNameEmpty` / `Category.DisplayNameTooLong` / `Category.DescriptionTooLong`, 401, 403, 404 `Category.NotFound`, 409 `Category.LastActive` |
| Notification | `GetMyNotifications` | `GET /api/v1/members/me/notifications?unreadOnly=&page=&pageSize=` | anyone logged in; only their own notifications | 200 `{ items, count, totalCount, unreadCount, page, pageSize }`, 400, 401 |
| Notification | `MarkNotificationRead` | `POST /api/v1/members/me/notifications/{id}/read` | anyone logged in; only their own notifications | 204, 401, 404 `Notification.NotFound` |
| Notification | `MarkAllNotificationsRead` | `POST /api/v1/members/me/notifications/read-all` | anyone logged in; only their own notifications | 204, 401 |
| Push | `GetPushPublicKey` | `GET /api/v1/push/public-key` | public | 200 `{ publicKey }`, 503 `Push.NotConfigured` |
| Push | `SubscribePush` | `POST /api/v1/push/subscriptions` | anyone logged in | 204, 400 `Push.InvalidEndpoint` / `Push.InvalidKeys`, 401 |
| Push | `UnsubscribePush` | `DELETE /api/v1/push/subscriptions` | anyone logged in; only their own | 204, 401 |
| Push | `SendTestPush` | `POST /api/v1/push/test` | anyone logged in; only their own browsers | 200 `{ sent, removed }`, 401, 503 `Push.NotConfigured` |
| Health | health check | `GET /health` (outside `/api/v1`) | everyone | 200 `Healthy` (plain text) when the API can reach the database, 503 `Unhealthy` when it cannot |
| Health | live check | `GET /health/live` (outside `/api/v1`) | everyone | 200 `Healthy` (plain text) as long as the app runs; it runs no checks |
| Health | ready check | `GET /health/ready` (outside `/api/v1`) | everyone | 200 `Healthy` (plain text) when the database is reachable and the 5 ML models (`price-regression.zip`, `category-classification.zip`, `spam-detection.zip`, `similar-listings.zip`, `message-spam.zip`) are present, 503 `Unhealthy` otherwise |

`POST /api/v1/listings` and `PUT /api/v1/listings/{id}` also take an optional `suggestedCategory` (text): the category that `POST /api/v1/listings/category-suggestion` showed to the seller, not the one they chose. The frontend sends it only when a suggestion was shown. A missing or unknown value never fails the request; it only feeds the [training labels](#training-labels).

GET endpoints are public (including `GET /api/v1/members/{id}/reviews`), except `GET /api/v1/members/me`, `GET /api/v1/members/me/reservations`, `GET /api/v1/members/me/listings`, `GET /api/v1/members/me/events`, `GET /api/v1/members/me/favorites`, `GET /api/v1/members/me/blocked`, `GET /api/v1/members/me/saved-searches`, `GET /api/v1/members` (member search), `GET /api/v1/moderation/listings`, `GET /api/v1/admin/ml/price-accuracy` and `GET /api/v1/admin/audit-log` (the last four Admins only).

Data exposure (OWASP): `GET /api/v1/members` (member search) needs a token and returns the `email` only to an Admin; a member searches by name only, so an email cannot be guessed letter by letter. `GET /api/v1/members/{id}` stays public but returns the `email` only to the member themself or an Admin; for anyone else the property is left out of the JSON. A `Hidden` listing, like a `Draft`, is visible only to its seller and an Admin: everyone else, logged in or not, gets 404 `Listing.NotFound` (the same answer as for a listing that does not exist) on `GET /api/v1/listings/{id}`, its photos, its share page (`/share`, `/og`, `/og-image`) and its similar listings (`/similar`). POST, PUT and DELETE need the token from `POST /api/v1/auth/login` in the `Authorization: Bearer <token>` header: without it the API answers 401. A logged-in user who is not the owner gets 403; an Admin passes every ownership check except `POST /api/v1/listings/{id}/renew`, which only the seller can call.

### Searching listings

`GET /api/v1/listings` filters, searches and pages the listings. Every parameter is optional. Only `Active` listings are returned: drafts, reserved and sold listings are hidden.

| Parameter | Meaning | Default |
|---|---|---|
| `category` | `Textbook`, `Notes`, `Electronics`, `LabEquipment` or `Other` | all categories |
| `condition` | `New`, `Good` or `Worn` | all conditions |
| `minPrice` | lowest price, inclusive | no limit |
| `maxPrice` | highest price, inclusive | no limit |
| `search` | text in the title (upper and lower case and diacritics ignored), and listings close in meaning (see [Search by meaning](#search-by-meaning)) | no search |
| `sort` | `relevance`, `newest`, `price_asc` or `price_desc` | `relevance` with a search, `newest` without |
| `page` | page number, from 1 | `1` |
| `pageSize` | listings per page, from 1 to 100 | `20` |

Without a search, listings come newest first by default (`createdAt` descending, then `id`). With a search, the default `relevance` gives first the listings whose title contains the text (newest first), then the ones found only by meaning (the closest first); every item has `match`: `Text` or `Meaning` (`null` without a search). `sort=newest`, `price_asc` or `price_desc` order all of them by date or by price, then `id`. The same query always returns the same pages.

Example: `GET /api/v1/listings?category=Textbook&minPrice=10&maxPrice=100&search=oop&page=1&pageSize=20`

```json
{
  "items": [ { "id": "...", "title": "OOP textbook", "category": "Textbook", "price": 40, "...": "..." } ],
  "count": 1,
  "totalCount": 1,
  "page": 1,
  "pageSize": 20
}
```

### Searching members

`GET /api/v1/members` finds members, for the "Membri" page of the frontend (`/members`): a card with the picture, the name and a link to the public profile. It needs a token (401 without one). Every parameter is optional.

| Parameter | Meaning | Default |
|---|---|---|
| `q` | part of the name, upper and lower case ignored; for an Admin also part of the email. `%` and `_` are plain characters. At most 100 characters | every member |
| `sort` | `name`, `name_desc`, `newest` or `oldest` (by the date the account was made) | `name` |
| `page` | page number, from 1 | `1` |
| `pageSize` | members per page, from 1 to 100 | `20` |

A member sees what a public profile shows: `id`, `name`, `avatarUrl` and `memberSince`, never the `email` (the property is left out of the JSON), and the search looks only at the names, so an email cannot be found out by trying parts of it. The suspended members (their profile is 404) and the members the caller blocked are left out. An Admin sees every member, with the `email`, and `q` matches the email too. The filter, the count and the page are done in PostgreSQL (`ILIKE`), and equal names are ordered by `id`, so the pages do not change between requests.

Example: `GET /api/v1/members?q=ana&page=1&pageSize=12`

```json
{
  "items": [ { "id": "...", "name": "Ana Popescu", "avatarUrl": null, "memberSince": "2026-12-08T09:00:00+00:00" } ],
  "count": 1,
  "totalCount": 1,
  "page": 1,
  "pageSize": 12,
  "totalPages": 1
}
```

### Search by meaning

A search also finds listings whose title has other words with the same meaning: `scooter electric` finds `Trotineta electrica pliabila`, `tabletă apple` the iPad, `aparat de măsurat tensiunea` the multimeter. Model card, evaluation and limits: [docs/ml/semantic-search.md](docs/ml/semantic-search.md).

- Model: EmbeddingGemma-300m (pretrained, multilingual, ONNX 4-bit, ~200 MB), run in the API with ONNX Runtime and `Microsoft.ML.Tokenizers`; it turns the title and description of a listing, and the search, into 768 numbers. Not in git: `ml/scripts/download-search-model.sh` downloads it into `ml/models/semantic-search/` (the Dockerfile and the CI run it too).
- The vectors are in PostgreSQL with pgvector (table `ListingEmbeddings`, `vector(768)`, HNSW index, migration `AddListingEmbeddings`, which enables the `vector` extension). `ListingIndexService` makes them in the background at start and one second after a listing is created, published or edited; the search compares the vector of the search with them in one SQL query.
- Found by meaning: cosine similarity at least 0.36, at most 0.15 under the best one, at most 10, after the matches by words; the filters apply to them too. On the demo seed this finds a right listing among the first three for 70% of the searches written with other words, against 4% before. Searches shorter than 3 characters use the words only.
- Settings `SemanticSearch:Enabled` (true), `ModelPath`, `Threads` (1), `MinSimilarity`, `MaxDistanceFromBest`, `MaxResults`. Without the model files the API starts, logs `Search by meaning is off` and searches by words only; an error of the model during a search is logged and the words still answer.
- In the frontend the cards found by meaning have the label "Găsit după sens", and the order "Cele mai relevante" is the default when searching.

### Duplicate listings

Before a draft is published, the frontend asks `GET /api/v1/listings/{id}/duplicates` and, if the seller already has an almost identical listing, shows a warning with it.

- **Only a warning.** `POST /api/v1/listings/{id}/publish` does not look at it: the seller can publish anyway, cancel (the draft stays saved) or, for an `Expired` duplicate, renew the old listing instead (`POST /api/v1/listings/{id}/renew`). A failed check never blocks publishing.
- **Same seller only**, and only the seller can ask (403 `Listing.NotOwner`, also for an Admin); only a draft can be checked (400 `Listing.NotDraft`). Candidates: the seller's `Active`, `Reserved` and `Expired` listings, never the draft itself; other drafts, `Sold` and `Hidden` listings are not compared.
- **Same vectors as the search by meaning** (EmbeddingGemma, title and description): the stored vector of a candidate is used when it is up to date, otherwise it is computed on the spot (at most 10). Duplicate: cosine similarity at least `Ml:Duplicates:Threshold` (0.88), at most 3 items.
- **`checked: false`**, with no items, when the search model is off (no model files, `SemanticSearch:Enabled` false) or fails; the seller then publishes without a warning.
- **Limit:** the threshold was measured on synthetic data (`CampusMarket.ML.Tests/DuplicateListingThresholdTests`). There the closest pair of *different* products is at 0.869, so the margin to 0.88 is only 0.011: a slightly lower threshold or another model would start warning about different items. The threshold must be watched on real reposts after launch.

### Category from a photo

When the seller picks the first photo in the form, the API suggests a category from it, with a confidence and a "Folosește" button ("Din poză: Echipament de laborator (încredere 100%)"). Model card, evaluation and memory on Render: [docs/ml/photo-category.md](docs/ml/photo-category.md).

- `POST /api/v1/listings/category-suggestion/photo` with the image in the form field `file` (the same checks as an upload: at most 10 MB, JPEG/PNG/WebP, at most 40 MP). Nothing is saved; the answer has the shape of the text suggestion, `{ category, confidence }`, and `category` is null under 0.6.
- Model: CLIP ViT-B/32 (OpenAI, MIT), only its image part, ONNX with 8-bit weights (89 MB), run in the API with ONNX Runtime, zero-shot: the photo is compared with 122 short texts of the things sold in each category (`ml/data/photo-prompts.json`), turned into vectors once by `dotnet run --project ml/CampusMarket.ML.Training -- --photo-prompts` (`ml/models/photo-category-prompts.json`). Not in git: `ml/scripts/download-photo-model.sh` downloads it into `ml/models/photo-category/` (the Dockerfile and the CI run it too).
- On 116 free-license photos from Wikimedia Commons (`ml/data/photos/`): 0.98 accuracy on the test part and 0.85 on dev, against 0.27 / 0.25 for always answering the most frequent category.
- On Render (512 MB, 0.1 CPU, measured in a container like it): ~0.4–0.6 s per photo, the API stays at ~400 MiB with the search model loaded too; the model loads on the first photo (~3.6 s).
- Settings `Ml:PhotoCategory:Enabled` (true), `ModelPath`, `Threads` (1), `MinConfidence` (0.6). Without the model file the API starts and the endpoint answers 503 `PhotoCategory.Unavailable`; the form then shows nothing.
- Only a photo picked on this device is sent (in the edit form the photos already on the server are not sent again).

### Listings cache

`GET /api/v1/listings` is cached for 30 seconds per query string. Every successful change of a listing (create, update, delete, publish, reserve, cancel reservation, confirm sale, hide) clears the cache, so the next search sees it at once. The reservation expiry job changes listings without going through an endpoint, so its changes can appear up to 30 seconds later, which is acceptable.

A single listing (`GET /api/v1/listings/{id}`) also returns `description`:

```json
{
  "id": "...",
  "title": "OOP textbook",
  "category": "Textbook",
  "condition": "Good",
  "price": 40,
  "status": "Active",
  "version": 1,
  "createdAt": "...",
  "description": "Looks almost new, no highlights."
}
```

`count` is the number of listings on this page; `totalCount` is the number of listings that match the filters, on all pages.

| Error | When |
|---|---|
| 400 `Listings.InvalidPage` | `page` is less than 1 |
| 400 `Listings.InvalidPageSize` | `pageSize` is outside 1–100 |
| 400 `Listings.InvalidPriceRange` | `minPrice` is greater than `maxPrice` |
| 400 `Listings.InvalidSort` | `sort` is not `relevance`, `newest`, `price_asc` or `price_desc` |
| 400 `Request.Invalid` (ProblemDetails, from ASP.NET Core) | `category` or `condition` is not one of the values above |

Listings (with their reservations) and members are stored in PostgreSQL through EF Core, behind `IListingRepository` / `IMemberRepository` and `IUnitOfWork`. Endpoints depend only on the handlers. Errors from the handlers are returned as `{ "code", "message", "type" }`; everything else as ProblemDetails (see [Error format](#error-format)).

### Authentication

1. `POST /api/v1/auth/register` with `{ "name", "email", "password", "confirmPassword" }`. The password needs at least 8 characters and `confirmPassword` must be exactly the same. Every new account has the role `Student`.
2. `POST /api/v1/auth/login` with `{ "email", "password" }` returns `{ "token", "expiresAt" }` and sets the refresh token in the cookie `campusmarket_refresh` (`HttpOnly`, `SameSite=Strict`, `Path=/api/v1/auth`, `Secure` outside Development). The access token is valid for 15 minutes, the refresh token for 7 days.
3. Send the access token on every protected request: `Authorization: Bearer <token>`.
4. When the access token expires, `POST /api/v1/auth/refresh` (no body; the cookie and the header `X-CampusMarket-Auth: 1`) returns a new `{ "token", "expiresAt" }` and a new cookie, without the password. The old refresh token stops working (rotation).
5. `POST /api/v1/auth/logout` (same cookie and header) cancels the refresh token (204) and removes the cookie. After that it can no longer be used.
6. `POST /api/v1/auth/change-password` with `{ "currentPassword", "newPassword", "confirmNewPassword" }` (logged in) changes your password (204). A wrong current password gives 400 `Auth.InvalidCredentials`; the new password follows the same rules as Register (`Auth.WeakPassword`, `Auth.PasswordsDoNotMatch`).

- Changing the password logs out every session: all the member's refresh tokens are revoked, and the frontend logs the user out and asks for a new login.
- Passwords are stored only as a hash, never returned.
- Refresh tokens are long random strings (64 bytes from `RandomNumberGenerator`). Only their SHA-256 hash is stored, so a copy of the database cannot be used to log in. An unknown, expired, already used or cancelled refresh token gets the same 401 `Auth.InvalidRefreshToken`.
- A wrong email and a wrong password get the same 401 `Auth.InvalidCredentials`, so nobody can find out which emails have an account.
- Per-account lockout (OWASP, broken authentication): 5 wrong passwords on the same account within 15 minutes (counted from the first one) lock it for 15 minutes. While it is locked every login, even with the right password, gets the same 401 `Auth.InvalidCredentials` as a wrong password, before any 2FA code is sent, so the answer tells nothing about the lock. A failure after the 15 minutes of the first one starts a new count; failures while locked are not counted. The lock ends by itself, and a successful login or a password reset clears the failures and the lock. Unknown emails are not tracked (there is no account). Locking writes one `AccountLocked` audit entry (System, the member as target, `lockedUntil=...`, see [Audit log](#audit-log)). The limits are the `Auth:Lockout` options (`MaxFailedAttempts` 5, `FailureWindow` `00:15:00`, `LockoutDuration` `00:15:00`), checked at startup; the state is in `Members.FailedLoginCount`, `FirstFailedLoginAt` and `LockedUntil` (migration `AddAccountLockout`). It works together with the per-IP limit below: changing IP does not unlock an account.
- Login allows 5 attempts per minute from the same IP, then 429. The number is `RateLimiting:LoginPermitLimit` (default 5, which production keeps; only the e2e tests raise it to 50, in `e2e.yml` and in the local e2e command).
- Search by photo (`POST /api/v1/listings/search/photo`) allows 5 searches per minute from the same IP, then 429. The number is `RateLimiting:PhotoSearchPermitLimit` (default 5, which production keeps; no test raises it).
- Roles: `Student` and `Admin`. In the Development environment an Admin account is created at startup from `Seed:AdminEmail` / `Seed:AdminPassword`; the JWT key, those values and the dev connection string live in the developer's user-secrets store (see [How to run](#how-to-run)) or in the `.env` file that `docker compose` reads, so no dev credential sits in the committed source.

### Two-factor sign-in (email code)

Email-code 2FA is required for every Admin and optional for Students (opt-in from the profile page under "Verificare în doi pași"). When it is on, `POST /api/v1/auth/login` with the right password answers **200** with `{ "requiresTwoFactor": true, "challengeId": "<guid>" }` and no tokens. A 6-digit code is emailed through `IEmailSender`; only its SHA-256 hash is stored (`TwoFactorChallenges` table, migration `AddTwoFactor`), valid 10 minutes, at most 5 attempts, single use. The code is generated with `RandomNumberGenerator.GetInt32` and compared with `CryptographicOperations.FixedTimeEquals`.

- `POST /api/v1/auth/login/verify-code { challengeId, code }` → **200** with the normal `{ token, expiresAt }` and the refresh cookie. A wrong code → **400** `Auth.InvalidTwoFactorCode` (attempts counted); expired, already used, too many attempts, or an unknown `challengeId` → **400** `Auth.TwoFactorChallengeExpired` (same answer to all of them so ids never leak).
- `POST /api/v1/auth/login/resend-code { challengeId }` → **204** with a fresh code; the old one stops working. Throttled to one resend per 60 seconds (`Auth.TwoFactorResendTooSoon`).
- Verify-code and resend-code are rate-limited the same as login (5 per minute per IP, the same `RateLimiting:LoginPermitLimit`).
- `PUT /api/v1/members/me/two-factor { enabled, currentPassword }` (logged in) flips the opt-in flag after the current password is checked. The Admin role is always on regardless of the stored flag, and the profile page shows it as always on.
- `GET /api/v1/members/me` returns `twoFactorEnabled` (the stored flag) and `twoFactorRequired` (`role == "Admin" || twoFactorEnabled`), and `weeklyDigestEnabled` (see Weekly digest).
- Codes are never logged. In the Development environment with `LoggingEmailSender` the log line only says `email to {to}: {subject}`, so the plain code only exists in the SMTP transport and in the member's inbox.
- CORS: browsers may call the API only from the origins in `Cors:AllowedOrigins` (the web frontend: `http://localhost:5173` in development, `https://campus-app-pucf.onrender.com` deployed). Any header and method is allowed, `Location` is readable by the frontend, and no cross-origin cookies are allowed (no `Access-Control-Allow-Credentials`): the access token goes in the `Authorization` header, and the refresh cookie is only used same-origin. The CORS headers are also on error answers (401, 404, 500), so the frontend can read the error.

Security headers (OWASP): every response, errors included, has `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: strict-origin-when-cross-origin` and a `Content-Security-Policy`: the strict `default-src 'none'; frame-ancestors 'none'` on the API paths (`/api`, `/health`, `/openapi`, the OG share page included) and a looser one on the frontend pages, which need scripts and styles. `Strict-Transport-Security` is sent only in Production. An endpoint's own header wins (the photos keep their `default-src 'none'`). Behind the Render proxy the client IP comes from `X-Forwarded-For` only when `ForwardedHeaders__KnownNetworks__0` is set (see the Render table). Details and the OWASP Top 10 audit: [SECURITY.md](SECURITY.md).

### Email

Transactional emails (password-reset link, "your password was changed" notice) go through `IEmailSender` (`Common/Email/`). Two implementations are registered: `SmtpEmailSender` (`Infrastructure/Mailing/`, `System.Net.Mail`) when `Email:Host` is set in configuration, and `LoggingEmailSender` otherwise — the fallback only writes `email to {to}: {subject}` to the log and drops the body, so no reset link ever appears in logs or tests.

- **Local dev with Mailpit.** `docker-compose.yml` now ships a `mailpit` service (image `axllent/mailpit`). The web UI is at **`http://localhost:8025`** (every email the API sends appears there, no credentials). The API container points at it via `Email__Host=mailpit`, `Email__Port=1025`, `Email__UseSsl=false`.
- **Environment variables (names only; values set in your own environment, never committed):**

  | Name | Meaning |
  |---|---|
  | `Email__Host` | SMTP host. Leave unset to keep the logger-only fallback. |
  | `Email__Port` | SMTP port (default 587). |
  | `Email__From` | From address (default `noreply@campusmarket.local`). |
  | `Email__UseSsl` | `true`/`false` (default `true`). |
  | `Email__Username` | SMTP auth username. **Only** read from the environment, never from appsettings. |
  | `Email__Password` | SMTP auth password. Same rule as `Email__Username`. |
  | `Frontend__BaseUrl` | Base URL of the frontend, embedded in the reset link as `{BaseUrl}/reset-password?token=...` (default `http://localhost:5173`). |

- **Password reset flow.** `POST /api/v1/auth/forgot-password { email }` always answers **202** with the same body whether the email exists or not (no user enumeration); rate-limited by the same `login` policy. If a member is found, a 32-byte URL-safe-Base64 token is saved as its SHA-256 hash in `PasswordResetTokens` (migration `InitialPostgres`), valid 30 minutes, and the reset link is emailed. `POST /api/v1/auth/reset-password { token, newPassword, confirmNewPassword }` → **204**; same password rules as `Register` (`Auth.WeakPassword`, `Auth.PasswordsDoNotMatch`); unknown / expired / already-used token → **400** `Auth.InvalidResetToken`. On success the token is marked used, every active refresh token of the member is revoked, and a "your password was changed" email is sent (the password itself never appears in the body).

### Error codes

| Code | HTTP | When |
|---|---|---|
| `Auth.WeakPassword` | 400 | the password has fewer than 8 characters |
| `Auth.InvalidCredentials` | 401 | wrong email or password, or an account locked after too many wrong passwords (same answer for all) |
| `Auth.PasswordsDoNotMatch` | 400 | `confirmPassword` is not the same as `password` |
| `Auth.InvalidRefreshToken` | 401 | the refresh token is unknown, expired, already used by a refresh, or cancelled by logout |
| `Auth.InvalidResetToken` | 400 | the password-reset token is unknown, expired or already used (same answer for all three, no enumeration) |
| `Member.EmailTaken` | 409 | another member already uses the email |
| `Member.NotFound` | 404 | no member with that id, also when the buyer of a reservation does not exist |
| `Member.NotOwner` | 403 | you change or delete a profile that is not yours |
| `Listing.NotFound` | 404 | no listing with that id |
| `Listing.NotOwner` | 403 | you change, delete, publish or renew a listing that is not yours |
| `Listing.NotDraft` | 400 | you publish a listing that is not a draft |
| `Listing.NotExpired` | 400 | you renew a listing that is not `Expired` |
| `Listing.NotActive` | 400 | you reserve a listing that is not `Active` (draft, reserved or sold) |
| `Reservation.OwnListing` | 400 | the seller reserves their own listing |
| `Reservation.LimitReached` | 400 | the buyer already has 3 active reservations |
| `Reservation.NotFound` | 404 | the listing has no reservation with that id |
| `Reservation.NotAllowed` | 403 | you cancel a reservation and you are not the buyer, the seller or an Admin |
| `Reservation.NotActive` | 400 | you cancel or confirm a reservation that is not active |
| `Reservation.Expired` | 400 | you confirm a reservation past its 48-hour expiry |
| `Listing.Sold` | 400 | you change a listing that has already been sold |
| `Money.TooHigh` | 400 | the price is above 100000 lei |
| `Listings.InvalidPage`, `Listings.InvalidPageSize`, `Listings.InvalidPriceRange` | 400 | wrong search parameters (see above) |
| `Listings.InvalidSort` | 400 | sort is not relevance, newest, price_asc or price_desc |
| `Favorite.OwnListing` | 400 | the seller adds their own listing to favorites |
| `Favorite.ListingNotAvailable` | 400 | the listing is still a draft, or it was hidden by an Admin |
| `Favorite.AlreadyExists` | 409 | the listing is already in your favorites |
| `Favorite.NotFound` | 404 | you remove a listing that is not in your favorites |
| `Favorites.InvalidPage`, `Favorites.InvalidPageSize` | 400 | wrong paging parameters for `GET /api/v1/members/me/favorites` (same rules as the listing search) |
| `Report.OwnListing` | 400 | the seller reports their own listing |
| `Report.ListingNotAvailable` | 400 | the listing is a draft, sold or hidden |
| `Report.ReasonEmpty`, `Report.ReasonTooLong` | 400 | the reason is empty or longer than 500 characters |
| `Report.AlreadyExists` | 409 | you have already reported this listing |
| `Report.NoPendingReports` | 400 | an Admin dismisses the reports of a listing that has no pending report |
| `Listing.AlreadyHidden` | 400 | an Admin hides a listing that is already hidden |
| `Listing.CannotHide` | 400 | an Admin hides a draft or a sold listing |
| `Members.InvalidPage`, `Members.InvalidPageSize`, `Members.InvalidSort` | 400 | wrong paging or sort parameters for `GET /api/v1/members` |
| `Members.QueryTooLong` | 400 | `q` of `GET /api/v1/members` has more than 100 characters (after trimming) |
| `SavedSearch.NoCriteria` | 400 | a saved search without any criterion (keyword, category, condition, minPrice or maxPrice) |
| `SavedSearch.KeywordTooLong` | 400 | the keyword of a saved search has more than 100 characters (after trimming) |
| `SavedSearch.InvalidPrice`, `SavedSearch.InvalidPriceRange` | 400 | a negative price, or `minPrice` greater than `maxPrice`, in a saved search |
| `SavedSearch.LimitReached` | 400 | the member already has 20 saved searches |
| `SavedSearch.AlreadyExists` | 409 | the member already saved a search with the same criteria |
| `SavedSearch.NotFound` | 404 | the saved search does not exist or belongs to another member |
| `Moderation.InvalidPage`, `Moderation.InvalidPageSize` | 400 | wrong paging parameters for `GET /api/v1/moderation/listings` |
| `Review.SaleNotCompleted` | 400 | the listing is not sold yet |
| `Review.NotBuyer` | 403 | you review a sale and you are not its buyer (also the seller) |
| `Review.InvalidRating` | 400 | the rating is not between 1 and 5 |
| `Review.CommentTooLong` | 400 | the comment is longer than 500 characters |
| `Review.AlreadyExists` | 409 | the sale has already been reviewed |
| `Reviews.InvalidPage`, `Reviews.InvalidPageSize` | 400 | wrong paging parameters for `GET /api/v1/members/{id}/reviews` |
| `Category.NotFound` | 404 | `PUT /api/v1/categories/{category}` with a key that is not one of the 5 base categories |
| `Category.IsActiveRequired` | 400 | the body of `PUT /api/v1/categories/{category}` has no `isActive` |
| `Category.DisplayNameEmpty` | 400 | the display name of a category is missing, empty or only spaces |
| `Category.DisplayNameTooLong` | 400 | the display name of a category is longer than 100 characters |
| `Category.DescriptionTooLong` | 400 | the description of a category is longer than 500 characters |
| `Category.LastActive` | 409 | an Admin deactivates the last active category (at least one must stay active) |
| `Listing.CategoryRequired`, `Listing.ConditionRequired`, `Listing.PriceRequired` | 400 | you publish a draft that is missing its category, condition or price; or you clear one of them on a listing that is not a draft; `category`/`condition` missing on a price suggestion. A draft may be created and updated without them |
| `Photo.TooManyPixels` | 400 | the image has more than 40 megapixels (read from its header, before it is decoded) |
| `PhotoCategory.Unavailable` | 503 | the photo model is not loaded (`Ml:PhotoCategory:Enabled` false or its file missing); the form shows no suggestion from the photo |
| `Photo.StorageFailed` | 503 | the photo file could not be written to the storage; nothing was saved, try again |
| `Photo.OrderMismatch` | 400 | the list of `PUT .../photos/order` is not exactly the photos of the listing (missing, unknown or repeated id) |
| `Listing.CategoryInactive` | 400 | you create a listing in a deactivated category, move a listing into one, or publish a draft that is in one |
| `Offer.NotFound` | 404 | no offer with that id |
| `Offer.OwnListing` | 400 | the seller makes an offer on their own listing |
| `Offer.ListingNotActive` | 400 | the listing is not `Active` when the offer is made, countered or accepted |
| `Offer.AmountTooHigh` | 400 | the amount is above 100000 lei (a missing, 0 or negative amount is refused earlier, with a ValidationProblem `errors.amount`) |
| `Offer.AlreadyPending` | 409 | the buyer already has a `Pending` offer (theirs or the seller's counter-offer) on this listing |
| `Offer.NotPending` | 400 | the offer was already accepted, rejected, countered or withdrawn |
| `Offer.NotParticipant` | 403 | you act on an offer and you are neither its buyer nor its seller |
| `Offer.NotRecipient` | 403 | you accept, reject or counter your own offer (only the other side can) |
| `Offer.NotBuyer` | 403 | the seller withdraws an offer (only the buyer can) |
| `Offer.NotOwnOffer` | 400 | the buyer withdraws the seller's counter-offer (reject it instead) |
| `Offer.BuyerReservationLimit` | 400 | accepting would give the buyer more than 3 active reservations |
| `Block.Self` | 400 | you block yourself |
| `Block.Admin` | 403 | you block an Admin |
| `Block.ByAdmin` | 403 | an Admin blocks a member (Admins suspend accounts instead) |
| `View.ViewerMissing` | 400 | a view is sent without a token and without a valid `X-Visitor-Id` |
| `Stats.InvalidDays` | 400 | `days` is not between 1 and 365 |
| `Member.Blocked` | 403 | you make an offer or a counter-offer, start or continue a conversation, or reserve a listing, and the other member has blocked you |
| `MemberReport.ReporterEmpty` | 400 | a member report without a reporter (never from the endpoint, the reporter is the user in the token) |
| `MemberReport.Self` | 400 | you report yourself |
| `MemberReport.ReasonEmpty`, `MemberReport.ReasonTooLong` | 400 | the reason of a member report is empty or longer than 500 characters |
| `MemberReport.ConversationInvalid` | 400 | the `conversationId` of a member report does not exist or is not between you and the reported member |
| `MemberReport.AlreadyExists` | 409 | you already have a pending report about this member |
| `Suspension.Self` | 403 | an Admin suspends themselves |
| `Suspension.ReasonEmpty`, `Suspension.ReasonTooLong` | 400 | the reason of a suspension is empty or longer than 500 characters |
| `Suspension.UntilInPast` | 400 | `until` is not in the future |
| `Suspension.TooLong` | 400 | `until` is more than 365 days away (leave it empty for a permanent suspension) |
| `Member.CannotSuspendAdmin` | 403 | an Admin suspends another Admin |
| `Member.AlreadySuspended` | 409 | the member is already suspended; lift the suspension first |
| `Member.NotSuspended` | 409 | you lift the suspension of a member who is not suspended (also when a temporary suspension already ended) |
| `Auth.AccountSuspended` | 403 / 401 | the account is suspended: 403 at login (only with the right password), 401 at refresh and on every request with an old access token |
| `Conversation.MemberSuspended` | 409 | you write in a conversation with a suspended member |
| `AuditLog.InvalidPage`, `AuditLog.InvalidPageSize` | 400 | wrong paging parameters for `GET /api/v1/admin/audit-log` (`page` ≥ 1, `pageSize` 1–100) |
| `AuditLog.InvalidAction`, `AuditLog.InvalidTargetType` | 400 | `action` or `targetType` is not one of the names listed in [Audit log](#audit-log) (case does not matter; numbers are refused) |
| `AuditLog.InvalidRange` | 400 | `from` is after `to` |
| `ModelVersion.UnknownModel` | 404 | the model in `/admin/ml/models/{model}/versions` is not `Category` or `Spam` (numbers are refused) |
| `ModelVersion.NotFound` | 404 | no version with that id for that model (also a version of the other model, or an unknown model name) |
| `ModelVersion.Rejected` | 400 | the version was rejected by the quality gate, so it cannot be activated |
| `ModelVersion.Unavailable` | 400 | a built-in version whose model file is no longer shipped with the API (another file was deployed) |
| `ModelVersion.AlreadyActive` | 409 | the version is already the active one |
| `Retraining.NotEnoughExamples` | 400 | no model has enough new feedback to be retrained; the message lists what each model is missing |
| `Retraining.AlreadyRunning` | 409 | a retraining run is already `Queued` or `Running` (also when two Admins start one at the same moment) |
| `Retraining.Disabled` | 503 | retraining is switched off, the training data is not on the server (in-process) or the GitHub settings are missing |
| `Retraining.DispatchFailed` | 503 | the run was saved but could not be handed to the worker (GitHub refused or could not be reached, or the in-process queue is full); the run is `Failed` |
| `Retraining.RunNotFound` | 404 | no retraining run with that id |
| `Retraining.InvalidPage`, `Retraining.InvalidPageSize` | 400 | wrong paging parameters for `GET /api/v1/admin/ml/retraining/runs` (`page` ≥ 1, `pageSize` 1–100) |
| `Dashboard.InvalidPeriod` | 400 | `period` of `GET /api/v1/admin/dashboard` is not `today`, `7d` or `30d` (case matters) |

Validation errors of the data itself (empty title, price 0, invalid email, short name) are 400 with codes such as `Listing.TitleEmpty`, `Listing.DescriptionTooLong` (more than 1000 characters) or `Member.InvalidName`.

### Error format

Every error body has a `code`. There are two shapes, depending on who answers:

| Who answers | Shape | Examples |
|---|---|---|
| a handler (a business rule, `Result` failure) | `{ "code", "message", "type" }` | all the codes in the table above |
| ASP.NET itself, or an exception nobody caught | ProblemDetails (`Content-Type: application/problem+json`) with `type`, `title`, `status`, `detail`, `instance`, `traceId` and `code` | see below |

| Code | HTTP | When |
|---|---|---|
| `Auth.Unauthorized` | 401 | no token, or the token is invalid or expired |
| `Auth.Forbidden` | 403 | the `Admin` policy refuses the user (`POST /api/v1/members` as a student) |
| `Route.NotFound` | 404 | no endpoint at that URL |
| `Request.MethodNotAllowed` | 405 | the URL exists, but not with that HTTP method |
| `Request.Invalid` | 400 | the request cannot be read (bad JSON, unknown enum value such as `"category": "Banana"`) |
| `Request.TooManyRequests` | 429 | a per-IP rate limit was exceeded: login, Google sign-in, 2FA code check and resend, forgot password (5/min), register (5/min), search by photo (5/min), translation (30/min) |
| `Concurrency.Conflict` | 409 | someone else saved the same listing at the same moment (`DbUpdateConcurrencyException`, see [Key flows](#5-key-flows)) |
| `Server.Error` | 500 | any other exception; the details go only to the log, never to the client |

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Conflict",
  "status": 409,
  "detail": "The data was changed by another request at the same time. Load it again and retry.",
  "instance": "/api/v1/listings/42/reservations",
  "code": "Concurrency.Conflict",
  "traceId": "00-6f1c...-01"
}
```

The code is in `Infrastructure/ErrorHandling/`: `GlobalExceptionHandler` turns exceptions into ProblemDetails, and `AddCampusMarketErrorHandling` adds `code`, `instance` and `traceId` to every ProblemDetails. In `Program.cs`, `UseExceptionHandler` and `UseStatusCodePages` come before authentication, authorization and rate limiting, so the empty 401/403/429 answers get a body too.

**Correlation id.** Every response has an `X-Correlation-Id` header. The client may send one: it is accepted only if it has at most 64 characters, all letters, digits, `-` or `_`; otherwise it is ignored and a new Guid is generated. The final value is returned in the response header, is the `traceId` of every ProblemDetails error body (`traceId` equals the header), and is in the logging scope (`CorrelationId`) of every log line of the request. In Production the console writes JSON (one object per line, scopes included); in Development the logs stay readable. Request bodies, tokens and passwords are never logged. The code is in `Infrastructure/Logging/` (`CorrelationIdMiddleware`, `LoggingExtensions`), the middleware runs before the exception handler, and the header is written in `OnStarting` so the 500 answers have it too.

### Example scenario: reserving a listing

1. Ana publishes "Calculus textbook, Good condition, 40 RON".
2. Mihai sees it in the listing search and reserves it. The listing becomes `Reserved`.
3. Mihai has 48 hours to pick it up. If nothing happens, the reservation expires and the listing becomes `Active` again.
4. When they meet, Ana confirms the sale. The listing becomes `Sold` and can no longer be reserved.

### Reservation expiry

A background job sweeps the database periodically and expires every active reservation whose 48 h window is over: the reservation's status becomes `Expired` and the listing goes back to `Active`, so another buyer can reserve it. The sweep is a system job, not a user action; it has no HTTP endpoint.

Two settings under `ReservationExpiry` in `appsettings.json` control the job:

| Setting | Default | Meaning |
|---|---|---|
| `Enabled` | `true` | Register the background service. Integration tests set it to `false` so the job never runs during the other tests. |
| `Interval` | `00:05:00` | How often the sweep runs (any `TimeSpan`). |

### Listing expiry

A published listing stays in the search for `Listings:ExpiryDays` days (default 30). `PublishListing` and `RenewListing` set `Listing.ExpiresAt` to now + that many days. `ListingExpiryService` (a background service built like `ReservationExpiryService`: `TimeProvider`, `PeriodicTimer`, a scope per run, source-generated logs) runs `ExpireListingsHandler`, which moves every `Active` listing whose `ExpiresAt` has passed to `Expired`. `Reserved`, `Sold`, `Draft` and `Hidden` listings never expire; a reserved listing that goes back to `Active` after its `ExpiresAt` (reservation cancelled or expired) expires on the next run.

For each expired listing the seller gets a `ListingExpired` notification ("Your listing <title> expired", saved in the same commit) and, after the commit, an email with a link to `{Frontend:BaseUrl}/my/listings`. A failed email is logged and does not undo the expiry. The run also clears the listings cache.

An `Expired` listing is treated like a `Hidden` one: it is not in the search, the similar listings, the seller's public profile, the favorites lists or the moderation list, and it cannot be reserved, reported, saved to favorites or start a conversation. The seller still sees it in My listings, marked "Expirat", with a "Reînnoiește" button (`POST /api/v1/listings/{id}/renew`); an active listing shows "Expiră în X zile". Renewing checks the category like publishing does (`Listing.CategoryInactive`).

| Setting | Default | Meaning |
|---|---|---|
| `Listings:ExpiryDays` | `30` | How long a published or renewed listing stays `Active` (at least 1, checked at start). |
| `ListingExpiry:Enabled` | `true` | Register the background service. Integration tests set it to `false`. |
| `ListingExpiry:Interval` | `01:00:00` | How often the sweep runs. |

Migration `AddListingExpiry` (on top of `AddPhotoPosition`) adds the nullable `ExpiresAt` column and gives every existing `Active` and `Reserved` listing `ExpiresAt` = migration time + 30 days, so nothing expires right after the deploy.

### Favorites

A member saves listings to find them again later. The member is always the user in the token, so nobody can see or change someone else's favorites.

- `POST /api/v1/members/me/favorites/{listingId}` saves a listing: 201 with `{ id, listingId, createdAt }`. A listing is saved at most once (409 `Favorite.AlreadyExists`), the seller cannot save their own listing (400 `Favorite.OwnListing`) and a draft cannot be saved (400 `Favorite.ListingNotAvailable`). Active, reserved and sold listings can be saved.
- `DELETE /api/v1/members/me/favorites/{listingId}` removes it: 204, or 404 `Favorite.NotFound`.
- `GET /api/v1/members/me/favorites?page=1&pageSize=20` lists them, newest first, with the same paging rules as the listing search (`page` from 1, `pageSize` from 1 to 100, default 20):

```json
{
  "items": [ { "listingId": "...", "title": "Calculus textbook", "category": "Textbook", "condition": "Good", "price": 40, "status": "Active", "favoritedAt": "2026-11-06T09:15:34+00:00" } ],
  "count": 1,
  "totalCount": 1,
  "page": 1,
  "pageSize": 20
}
```

Favorites are stored in their own table (`Favorites`, migration `InitialPostgres`), with a unique index on member + listing and foreign keys to `Members` and `Listings`: when a listing or a member is deleted, their favorites are deleted too.

A listing hidden by an Admin cannot be saved (400 `Favorite.ListingNotAvailable`) and is left out of the list while it is hidden.

### Saved searches

A member saves a search and gets a notification when a new listing matches it. On `/listings` the "Salvează căutarea" button saves the filters in the address (the sort and the pickup point are not criteria); the profile page lists the saved searches, each with a link that opens it again and a delete button.

- `POST /api/v1/members/me/saved-searches` with `{ "keyword": "casio", "category": "Electronics", "condition": null, "minPrice": null, "maxPrice": 100 }` saves one: 201 with `{ id, keyword, category, condition, minPrice, maxPrice, createdAt }`. Every criterion is optional, but at least one is needed (400 `SavedSearch.NoCriteria`). The keyword is trimmed, at most 100 characters. The same criteria twice is 409 `SavedSearch.AlreadyExists` (the keyword compared without case); a member keeps at most 20 searches (400 `SavedSearch.LimitReached`).
- `GET /api/v1/members/me/saved-searches` lists them, newest first: `{ items, count }` (no paging, there are at most 20).
- `DELETE /api/v1/members/me/saved-searches/{id}` deletes one: 204, or 404 `SavedSearch.NotFound` (also for someone else's search).

A listing matches like in the listing search: Active, the keyword in the title (case and diacritics ignored, no search by meaning), the category, the condition and the price between `minPrice` and `maxPrice` (inclusive). The member's own listings, the listings of a suspended seller and of a member they blocked are left out.

The background job `SavedSearchAlertService` (every 5 minutes, `SavedSearchAlerts:Interval`; `SavedSearchAlerts:Enabled` is false in the tests) runs `CheckSavedSearches`: for each search it finds the matching listings that are not in `SavedSearchMatches` yet, records them and writes a `SavedSearchMatch` notification ("New listing for your saved search: <title>", with the listing id). A listing found by two searches of the same member gives one notification. The notification is sent live (SSE) like the others, and the member also gets one Web Push per run when they turned push on. The listings that already match when the search is saved are recorded then, without a notification, so only the listings that appear later are announced, and each one only once (also after it expires and is renewed). The searches of a suspended member are skipped while the suspension lasts.

Tables `SavedSearches` and `SavedSearchMatches` (migration `AddSavedSearches`): a unique index on search + listing, and cascade foreign keys, so deleting a member, a search or a listing removes the rows that depend on it.

### Weekly digest

A member can get a weekly email with what happened around them. It is off by default; the "Rezumat săptămânal pe email" card in the profile turns it on or off.

- `PUT /api/v1/members/me/weekly-digest` with `{ "enabled": true }` turns it on, `false` turns it off: 204 (also when nothing changes), or 404 `Member.NotFound`. No password is asked: the email only goes to the member's own address. `GET /api/v1/members/me` returns `weeklyDigestEnabled`.

Turning it on starts the first week (`Members.DigestPeriodStart`). The background job `WeeklyDigestService` (every hour, `WeeklyDigest:Interval`; `WeeklyDigest:Enabled` is false in the tests) runs `SendWeeklyDigests`: every member whose week is over gets one email with what happened since the week started:

- **Favorites with a changed price:** each favorite keeps the price the member last saw (`Favorites.KnownPrice`, set when it is saved, then in each digest), and the digest lists the favorites whose price is different now ("1000 lei -> 850 lei"). Only listings still on sale (Active, the seller not suspended and not blocked by the member).
- **New listings from saved searches:** the listings announced with a `SavedSearchMatch` notification during the week (see Saved searches) that are still on sale.
- **Lost offers:** the member's own offers that were turned down during the week (rejected by the seller, or closed because the listing was reserved for someone else, a block or a suspension). An offer the member withdrew, or a counter-offer they rejected themselves, is not "lost".

The email has a plain-text part and an HTML part with the same content (`WeeklyDigestEmail`, in Romanian like the push notifications), sent through `IEmailSender.SendHtmlAsync` (SMTP, Brevo or the log, as the other emails); every name and title is HTML-encoded and each section shows at most 10 items. After the digest the next week starts; a week with nothing to tell sends no email. A suspended member gets no digest while the suspension lasts, and the next one covers that time too. Locally the emails appear in Mailpit (`http://localhost:8025`).

Columns `Members.WeeklyDigestEnabled`, `Members.DigestPeriodStart` and `Favorites.KnownPrice` (migration `AddWeeklyDigest`, which sets `KnownPrice` of the existing favorites to the listing's price now).

### Spam in messages

Every chat message is checked by its own spam model (`message-spam.zip`, trained on chat messages, not on listings; model card [docs/ml/message-spam.md](docs/ml/message-spam.md)) and by a few fixed rules (`MessageSpamRules.cs`), after the usual checks (empty, too long, not a participant, blocked member):

- **Normal**: sent as before, `isSuspicious: false`.
- **Suspicious**: the model gives at least `Ml:MessageSpam:Threshold` (0.6), or a rule matches (a link, card data or a CVV, a code from an SMS or from the bank, money asked in advance, easy money, crypto, loans, gift cards). The message is sent with `isSuspicious: true`; the app shows it with a warning ("do not pay in advance, do not share your card, do not open unknown links"). A phone number, a WhatsApp or an e-mail address is **not** a sign here: two students who meet on campus share them all the time.
- **Blocked**: the model gives at least `Ml:MessageSpam:BlockThreshold` (0.95). Nothing is saved and the sender gets 400 `Message.Spam`. At 0.95 no normal message was blocked in cross-validation nor among the hand-written test messages.

Both thresholds are chosen when the model is trained (`settings` in `ml/models/message-spam.json`) and validated at start (between 0 and 1, block not under the warning). `isSuspicious` is in the answer of both send endpoints and in every message of `GET /api/v1/conversations/{id}`; `GET /api/v1/members/me/conversations` has `lastMessageIsSuspicious`. Stored in `Messages.IsSuspicious` and `Messages.SpamProbability` (null for the messages sent before the check); migration `AddMessageSpamCheck`.

### Moderation

Members report listings, the spam model reports suspicious ones on its own, and Admins decide.

- `POST /api/v1/listings/{id}/reports` with `{ "reason": "..." }` (1–500 characters): 201 with `{ id, listingId, createdAt }`. Any logged-in member can report an `Active` or `Reserved` listing of someone else, once (409 `Report.AlreadyExists`).
- When a listing is published, the spam model (see [Machine learning](#machine-learning)) checks its title, description and price. A listing that looks like spam (probability at least `Ml:Spam:Threshold`, 0.35, chosen on validation data) is still published, but gets an **automatic report** (no reporter, with the spam probability).
- `GET /api/v1/moderation/listings?page=1&pageSize=20` (Admins only) lists the reported listings that are not hidden, one row per listing, the most reported first:

```json
{
  "items": [ { "listingId": "...", "title": "BANI RAPIZI, SUNA ACUM!!!", "sellerId": "...", "status": "Active", "reportCount": 2, "flaggedAsSpam": true, "spamProbability": 0.97, "lastReportedAt": "2026-11-06T17:44:04+00:00", "reasons": [ "Asks for money on WhatsApp.", "Flagged automatically as spam." ] } ],
  "count": 1,
  "totalCount": 1,
  "page": 1,
  "pageSize": 20
}
```

- `POST /api/v1/moderation/listings/{id}/hide` (Admins only): 204. The listing becomes `Hidden`: it leaves the search, the moderation list and the favorites lists, and it cannot be reserved, reported or saved. Its own page, photos, share page and similar listings answer 404 to everyone except its seller and an Admin. A reserved listing loses its active reservation. Only `Active` and `Reserved` listings can be hidden.
- `POST /api/v1/moderation/listings/{id}/dismiss-reports` (Admins only): 204. The pending reports of the listing are dismissed and it leaves the moderation list; the listing itself does not change. 400 `Report.NoPendingReports` when it has none, 404 for an unknown listing.

Reports are stored in their own table (`Reports`, migration `InitialPostgres`), with a unique index on listing + reporter and foreign keys to `Listings` and `Members` (cascade delete).

### Training labels

The decisions of the sellers and the Admins are kept as labelled examples (`TrainingExamples` table, migration `AddTrainingExamples`), so the category and spam models can later be retrained on real data. Hiding a listing that has pending reports records a **spam** example; dismissing its reports records a **not spam** example (one spam example per listing, a later decision relabels it). When the seller saves a listing with a `suggestedCategory` different from the category they chose, a **category** example is recorded with the chosen category (one per listing, a later edit relabels it; an edit by an Admin does not count). An example keeps only the listing id, its title and description, the label, the source and the member id of who decided: no names, emails or other personal data. `GET /api/v1/admin/ml/training-examples` (Admins only) shows the counts per label and the latest examples.

### Model versions

The category and spam models now have versions, kept in the database, so an Admin can switch to another version or go back to an earlier one without a deploy.

- **v0 at startup.** When the API starts (after the migrations, before it accepts requests), the model files shipped with it (`ml-models/category-classification.zip`, `spam-detection.zip`) are registered as **v0**, `BuiltIn` and active, identified by their SHA-256. A later deploy with a different file adds a new `BuiltIn` version (v1, v2…); it becomes active only when the active version was `BuiltIn` too, so a version chosen by an Admin is kept. Restarting with the same file adds nothing.
- **Stored in the database.** `ModelVersions` has one row per version: model, number (unique per model), status (`BuiltIn`, `Accepted`, `Rejected`), who and when created it, the algorithm, the thresholds, the metrics (JSON), the quality-gate reasons of a rejected version, the row counts, the SHA-256 of the dataset and of the model, and the last activation. At most one version per model is active (partial unique index). The `.zip` of an `Accepted` version is in `ModelArtifacts` (`bytea`, its own table so reading the history never loads it); a `BuiltIn` version is the shipped file; a `Rejected` version has no file. `RetrainingRuns` (at most one `Queued` or `Running` run at a time) and `TrainingExamples.Price` are added by the same migration, `AddModelVersions`, for the retraining.
- **Manual activation and rollback.** Only an Admin activates a version; a rollback is the same call on an older version. The previous version is deactivated and the new one activated in one transaction, with an audit entry `ModelVersionActivated` (`v1 -> v2`, see [Audit log](#audit-log)). `Rejected` versions and `BuiltIn` versions whose file is no longer shipped cannot be activated.
- **Hot reload, no restart.** After the commit the model is loaded from its artifact (or the shipped file), checked with one prediction and swapped in memory: the next category suggestions and spam checks use it, while requests already running finish on the old one. If it cannot be loaded (a broken artifact), the previous version is made active again in the database, with a second audit entry, the API keeps the previous model and the Admin gets a 500. Only one API instance is assumed (Render free plan).
- **Thresholds from the active version.** A trained version carries the thresholds chosen on its validation data (`minConfidence` for the category model, `threshold` for spam); while it is active they replace `Ml:Category:MinConfidence` and `Ml:Spam:Threshold`. A `BuiltIn` version has none, so `appsettings.json` applies (see [Decision thresholds](#decision-thresholds-chosen-on-validation)).
- `GET /api/v1/admin/ml/models/{model}/versions` (`Category` or `Spam`, any case; Admins only): 200 `{ model, activeVersionId, loadedVersionId, versions: [{ id, version, status, isActive, available, runId, createdAt, createdBy, algorithm, settings, metrics, gateReasons, trainRowCount, feedbackRowCount, datasetSha256, modelSha256, activatedAt, activatedBy }] }`, newest version first. `activeVersionId` is the version marked active in the database, `loadedVersionId` the one the API predicts with (the two differ only for a moment during an activation, or when the startup load failed); `available` is false for a `BuiltIn` version whose file is no longer shipped. Only member ids, no names or emails. 401, 403, 404 `ModelVersion.UnknownModel`.
- `POST /api/v1/admin/ml/models/{model}/versions/{versionId}/activate` (Admins only, no body): 204. 404 `ModelVersion.NotFound` (also a version of the other model), 400 `ModelVersion.Rejected`, 400 `ModelVersion.Unavailable`, 409 `ModelVersion.AlreadyActive`, all without changing anything; 500 when the model cannot be loaded (the previous version stays active), 401, 403.
- `/health/ready` is unhealthy while the category or spam model has no version loaded (`No active version loaded: Category, Spam`).
- New `Accepted` and `Rejected` versions come from the retraining, below.

### Model retraining

An Admin retrains the category and spam models on the dataset plus the decisions of the moderators and sellers ([Training labels](#training-labels)). The run produces new **versions**: it never changes the model the API uses. An Admin compares them on `/admin/models` and activates one with the existing endpoint ([Model versions](#model-versions)).

- **What is retrained, and from what.** Both models are trained again with exactly the code of the training program (`ml/CampusMarket.ML.Pipelines`: the same split, pipelines and threshold selection), on `listings.csv` split as always, plus the `TrainingExamples` of that model added to the **train part only**, `FeedbackWeight` times (5). The feedback is split by a stable hash of the listing id: `FeedbackHoldoutPercent` (20%) is kept out of training and only measured. Spam examples are labelled by the Admin's decision (`spam` / `not spam`), category examples by the category the seller chose. An example without a price (its listing was deleted) gets the median price of `listings.csv`.
- **Minimums, and skipped models.** A model is trained only when it has `MinNewExamples` (20) examples added or relabelled since its last retraining; Spam also needs `MinSpamPerLabel` (5) of each label, Category `MinCategoryExamples` (10) in total. A model that does not qualify is **skipped**: the run records the reason and creates no version for it. When neither qualifies, `POST` answers 400 `Retraining.NotEnoughExamples` with what each model is missing.
- **The data check.** Before anything is fitted, the worker checks the data of each model it would train: Category needs at least 2 categories in its train part and one listing that is not spam in the validation part; Spam needs at least one `spam` and one `not spam` row in both. A model that fails is skipped with the reason (for example `Category: 1 categories in the training data, at least 2 needed.`), because a fit on a single category never ends. When no model is left, the run is `Failed` with `No model can be retrained any more: …`.
- **The quality gate.** The active version and the candidate are measured in the same run, with the same code, each at its own threshold: on the validation part of `listings.csv` (V) and on `external.csv` (E, real listings written by people). The candidate is `Accepted` only when every rule holds, otherwise `Rejected` with one reason per failed rule (`E.microAccuracy 0.598 < 0.608 (the active version)`):
  - Category: V micro accuracy at most 0.005 below the active version and at least 0.80; V macro-F1 at most 0.01 below; the suggestions shown (confidence ≥ its minimum confidence) right at least 90% of the time on V; E micro accuracy at most 0.01 below.
  - Spam: V AUC at most 0.005 below and at least 0.95; V F1 at its threshold at most 0.01 below and at least 0.84; on E no more good listings flagged than the active version, at most one more spam missed, F1 at most 0.02 below.
  The tolerances are settings (`Ml:Retraining:Gate`). The feedback holdout and the test part are measured and stored in the version's metrics, but do not decide.
- **Nothing is activated automatically.** The run saves, in one commit, one version per trained model (an `Accepted` version with its `.zip` in `ModelArtifacts`, a `Rejected` one with its reasons and no file), their audit entries and the end of the run. The Admin activates an `Accepted` version on `/admin/models`; a later retraining compares against whatever version is active then.
- **Two executors** (`Ml:Retraining:Executor`):
  - `InProcess` (local development and the tests, `appsettings.Development.json`): a background service of the API trains the run on its own low-priority thread. The data comes from `ml-data/` next to the API (`listings.csv` and `external.csv`, copied by the `.csproj` and by the Dockerfile). A run left open when the API stops or restarts becomes `Interrupted` at the next start.
  - `GitHubActions` (production, `appsettings.json`): the API saves the run as `Queued` and starts `.github/workflows/retrain.yml` through the GitHub REST API (`workflow_dispatch` with the run id; the Render free plan has too little memory and CPU to train). The workflow runs `ml/CampusMarket.ML.Retrainer` (`--run <runId>`), which uses the same `RetrainingRunner` on the production database: it moves the run to `Running`, reports the stage and progress, trains, applies the gate and saves the versions. If the job fails or is cancelled, a last step (`--fail <runId>`) marks the run `Failed`.
- **Settings and secrets** (production):
  - On Render: `Ml__Retraining__GitHub__Token` (see the environment table: a fine-grained token with **Actions: Read and write** on this repository). Owner, repository, workflow and branch are in `appsettings.json` (`Ml:Retraining:GitHub`). Without a complete configuration the start answers 503 `Retraining.Disabled`.
  - In the GitHub repository: the `NEON_DATABASE_URL` secret (the `postgresql://...` URL from the Neon console, also used by the database backup). The retrainer converts it to an Npgsql connection string and never prints it. **It must have write access**: the workflow updates `RetrainingRuns` and writes `ModelVersions`, `ModelArtifacts` and `AuditEntries`.
  - Other settings (`Ml:Retraining`, validated at start): `Enabled`, `Executor`, `DataPath`, `FeedbackWeight` (1–100), `FeedbackHoldoutPercent` (0–90), the three minimums, `QueuedTimeoutMinutes` (15) and `RunningTimeoutMinutes` (90).
- **One run at a time.** At most one run is `Queued` or `Running` (a partial unique index, `IX_RetrainingRuns_OneOpen`): a second start gets 409 `Retraining.AlreadyRunning`, also when two Admins press the button at the same moment. A run is `Queued` → `Running` (stages `Loading`, `TrainingCategory`, `EvaluatingCategory`, `TrainingSpam`, `EvaluatingSpam`, `Saving`, with a progress from 0 to 100) → `Succeeded` (even when the gate rejected every version), `Failed` (with the error) or `Interrupted`.
- **The watchdog.** Once a minute (and at startup) the API fails a run still `Queued` after `QueuedTimeoutMinutes` (the worker never picked it up) and, with `GitHubActions`, a run still `Running` after `RunningTimeoutMinutes` (the workflow died without reporting). A stale `Queued` run is also failed when an Admin starts a new one, so a lost dispatch never blocks retraining.
- **Audit.** `ModelRetrainingStarted` (the Admin, target the run, with the counts of examples per model, `skipped` after a model that does not qualify, and the executor), then `ModelVersionAccepted` / `ModelVersionRejected` (System, target the version, with the run, the reasons and the key metrics of both versions).
- `POST /api/v1/admin/ml/retraining` (Admins only, no body): 202 `{ runId }` with `Location` `/api/v1/admin/ml/retraining/runs/{runId}`. 503 `Retraining.Disabled` (nothing saved), 409 `Retraining.AlreadyRunning`, 400 `Retraining.NotEnoughExamples`, 503 `Retraining.DispatchFailed` (the run is saved and then `Failed` with the reason), 401, 403.
- `GET /api/v1/admin/ml/retraining/runs?page=1&pageSize=20` (Admins only): `{ items: [{ id, status, stage, progress, requestedBy, requestedAt, startedAt, finishedAt, error, exampleCounts, models }], totalCount, page, pageSize, totalPages }`, newest first. `exampleCounts` holds, per model, the examples (total, new, in train, in the holdout, per label) and whether the run trained it; `models` says which models were trained and why the others were skipped. Only member ids. 400 `Retraining.InvalidPage` / `Retraining.InvalidPageSize`, 401, 403.
- `GET /api/v1/admin/ml/retraining/runs/{runId}` (Admins only): the same item plus `versions` (`id, model, version, status, isActive, settings, gateReasons`) once the run `Succeeded`. 404 `Retraining.RunNotFound`, 401, 403.
- **Admin page** `/admin/models` (menu **Modele ML**, RO/EN): the **Reantrenează** button (disabled while a run is open, with the reasons when the API refuses), the current run polled every 3 seconds while it is `Queued` or `Running` (stage, progress, models trained or skipped, then the versions it produced and the gate result), the recent runs, and each model's versions with their metrics, the gate reasons and the **Activează** button (also for a rollback).

### ML model catalog

`GET /api/v1/admin/ml/models` (Admins only; 401 without a token, 403 for a member) lists every ML model of the API, read-only, always in this order: `Category`, `Spam`, `MessageSpam`, `PriceRegression`, `SimilarListings`, `PhotoCategory`, `SemanticSearch`. Each item: `{ key, file, loaded, retrainable, algorithm, trainedAt, metrics: [{ name, value }] }`. Nothing is written and the database is not read.

- `loaded`: for `Category` and `Spam`, whether an active version is loaded (see [Model versions](#model-versions)); for the other three `.zip` models, whether the file is in `ml-models/`; for the two ONNX models (CLIP and EmbeddingGemma), whether the real model was registered at startup (switched on and its files present), without loading it.
- `retrainable` is true only for `Category` and `Spam`.
- `algorithm`, `trainedAt` and `metrics` (a few key test metrics, e.g. `macroF1` for the category model, `auc` for spam, `mae` for the price) come from the training metadata `.json` written next to each `.zip` in `ml/models/`. The `.csproj` now copies every `ml/models/*.json` to `ml-models/` (before, only `photo-category-prompts.json`). A missing or unreadable file gives `null`/empty fields and never an error (an unreadable one is logged as a warning); the ONNX models have no metadata.
- For `Category` and `Spam`, `trainedAt` and `metrics` describe the **shipped** model (v0, the file in `ml-models/`), not a retrained version an Admin may have activated; the active version's own metrics are in `GET /api/v1/admin/ml/models/{model}/versions`.
- On `/admin/models` (RO/EN) the section with the other models shows the same: loaded or not, the training date and the key metrics.

### Seller reviews

After a sale is confirmed, the buyer rates the seller once.

- `POST /api/v1/listings/{id}/reviews` with `{ "rating": 5, "comment": "..." }`: 201 with `{ id, listingId, sellerId, rating, comment, createdAt }` and `Location` to the seller's reviews. Only the buyer of the confirmed sale can do it (403 `Review.NotBuyer` for anyone else, the seller included), only when the listing is `Sold` (400 `Review.SaleNotCompleted`), with a rating from 1 to 5 and an optional comment of at most 500 characters. One review per sale (409 `Review.AlreadyExists`).
- `GET /api/v1/members/{id}/reviews?page=1&pageSize=20` is public and shows the member's reviews as a seller, newest first, with the average of all their ratings (two decimals, `null` when there are none):

```json
{
  "memberId": "...",
  "averageRating": 4.5,
  "reviewCount": 2,
  "items": [ { "id": "...", "listingId": "...", "reviewerId": "...", "rating": 4, "comment": null, "createdAt": "2026-11-06T18:57:06+00:00" } ],
  "count": 1,
  "page": 1,
  "pageSize": 20
}
```

Reviews are stored in their own table (`Reviews`, migration `InitialPostgres`), with a unique index on the listing (one sale, one review) and foreign keys to `Listings` and to `Members` for the seller and the reviewer (cascade delete).

When a review is saved, the seller gets a `ReviewReceived` notification ("<buyer> rated <title> <rating>/5", same commit). `GET /api/v1/members/me/reservations` marks each item with `reviewed` (`true` once the buyer has reviewed that listing), so the buyer's page shows "Lasă o recenzie" only on completed purchases not yet reviewed. The public profile (`GET /api/v1/members/{id}/profile`) carries `averageRating` and `reviewCount`.

### Messages between buyer and seller

A buyer writes to the seller about a listing; only the two of them can read or write in that conversation (anyone else, an Admin too, gets 403 `Conversation.NotParticipant`).

- `POST /api/v1/listings/{id}/conversations` with `{ "text": "Mai e disponibil?" }`: 201 with the message `{ conversationId, id, number, senderId, text, sentAt, isSuspicious }` and `Location` to the conversation. The first message starts the conversation; if the buyer already has one about this listing, the message is added to it, so the "write to the seller" button always works the same way. A new conversation needs an `Active` or `Reserved` listing (400 `Conversation.ListingNotAvailable`); the seller cannot write about their own listing (400 `Conversation.OwnListing`). An existing conversation keeps working after the sale.
- `POST /api/v1/conversations/{id}/messages` with `{ "text": "..." }`: the buyer or the seller answers, 201 with the same body.
- `GET /api/v1/conversations/{id}`: the listing title, the two members' names and every message, in the order they were sent, and `unreadCount` for the reader.
- `GET /api/v1/members/me/conversations`: the member's conversations as buyer and as seller, the one with the latest message first, each with the other member's name, the last message, the number of messages and `unreadCount`.

A message is 1 to 1000 characters after trimming (400 `Message.Empty`, `Message.TooLong`). Every message is checked by the spam model of the messages (see [Spam in messages](#spam-in-messages)). Each message has a `number` (1, 2, 3…) so the order is the same even when two messages have the same time. Stored in `Conversations` (unique index on listing + buyer, foreign keys to `Listings` and to `Members` for the seller and the buyer) and `Messages` (foreign key to the conversation), all with cascade delete; migration `InitialPostgres`.

#### Unread messages

Each conversation keeps, for the buyer and for the seller, the `number` of the last message they have seen (`Conversations.BuyerLastReadNumber`, `SellerLastReadNumber`; migration `AddConversationReadState`, which marks the older conversations read on both sides). The messages of the other side after it are unread; writing a message also counts as having read the conversation.

- `GET /api/v1/members/me/conversations/unread`: `{ unreadMessages, unreadConversations }`, for the red badge on "Mesaje" (separate from the notifications badge).
- `POST /api/v1/conversations/{id}/read`: the reader has seen everything, 204. Reading with `GET /conversations/{id}` does not mark anything; the conversation page calls this when `unreadCount` is above 0, on open and on every new message while it is open.
- Live: a new message already sends `message` to the other member, so the badge and the list reload at once; marking read sends `read` to the reader (only when something was unread), so the badge in their other tabs goes down too.

In the frontend the unread conversations are bold in "Mesaje", with the number of unread messages.

### Price offers

Inside a conversation, the buyer proposes a price and the seller accepts it, refuses it or answers with another amount; the two sides can go back and forth until one accepts.

- `POST /api/v1/listings/{id}/offers` with `{ "amount": 80 }` (the buyer): only on an `Active` listing, not your own, amount > 0 and at most 100000. A buyer has at most one `Pending` offer per listing (409 `Offer.AlreadyPending`). If the buyer has no conversation about the listing yet, the offer starts one with the message "Am făcut o ofertă de 80 lei.". 201 with `{ conversationId, offer }` and `Location` to the conversation.
- `POST /api/v1/offers/{id}/counter` with `{ "amount": 90 }`: the side that did not propose the offer answers with another amount. The offer becomes `Countered` and a new `Pending` offer goes the other way (`parentOfferId` = the answered offer). 200 with the new offer.
- `POST /api/v1/offers/{id}/reject`: the side that did not propose it refuses it (`Rejected`).
- `POST /api/v1/offers/{id}/withdraw`: the buyer takes back their own `Pending` offer (`Withdrawn`); a seller's counter-offer is rejected, not withdrawn.
- `POST /api/v1/offers/{id}/accept`: the side that did not propose it accepts. The listing must still be `Active`; it is reserved for the buyer through the normal reservation rules (`Listing.Reserve`: 48 hours, at most 3 active reservations per buyer, 409 `Concurrency.Conflict` when two requests reserve it at the same time), with the amount saved as the reservation's `agreedPrice`. Every other `Pending` offer on the listing (other buyers) becomes `Rejected`. 200 with `{ offer, reservation }`.
- `GET /api/v1/conversations/{id}` returns the conversation's offers (`offers`: `id, listingId, buyerId, sellerId, proposedById, amount, status, parentOfferId, createdAt, respondedAt`, the oldest first) next to its messages.

Statuses: `Pending`, `Accepted`, `Rejected`, `Countered`, `Withdrawn`. The agreed price is shown in `GET /api/v1/members/me/reservations` (`agreedPrice`), in `GET /api/v1/members/me/listings` (`reservedPrice`), and a confirmed sale records it as the sold price (`SaleRecords`, the price feedback loop).

Notifications, in the same unit of work: `OfferReceived` to the seller ("<buyer> offered <amount> lei for <title>"), `OfferCountered` to the other side ("<member> countered with <amount> lei for <title>"), `OfferAccepted` to both sides ("<member> accepted your offer of <amount> lei for <title>" / "You accepted the offer of <amount> lei for <title>"), `OfferRejected` to the side that proposed it ("<member> rejected your offer of <amount> lei for <title>") and to each buyer whose offer was closed by another accepted offer ("The offer of <amount> lei for <title> was closed: the listing was reserved by another buyer"). Withdrawing sends none.

Stored in `Offers` (foreign keys to `Listings` and to `Members` for the buyer and the seller with cascade delete, `ParentOfferId` to the answered offer, indexes on listing + buyer and listing + status) and `Reservations.AgreedPrice` (null for a reservation at the listing's price); migration `AddOffers`, on top of `AddListingExpiry`. In the frontend (`frontend/src/features/offers/`) the conversation page shows the offers as cards, with "Fă o ofertă" for the buyer, "Acceptă" / "Refuză" / "Contraofertă" for the side that has to answer and "Retrage" for the buyer's own offer.

### Blocking members

- `POST /api/v1/members/{id}/block` (204): the caller blocks the member. Yourself: 400 `Block.Self`; unknown member: 404 `Member.NotFound`. Blocking twice is fine (204, nothing changes). `DELETE /api/v1/members/{id}/block` (204) removes the block, also when there was none. `GET /api/v1/members/me/blocked` lists the caller's blocks (`memberId, name, blockedAt`), the newest first.
- A block works one way. When the **seller** (or any recipient) blocked a member, that member gets 403 `Member.Blocked` when they: make an offer on the blocker's listing, counter the blocker's offer, start a conversation about the blocker's listing, write in an existing conversation with the blocker, or reserve the blocker's listing. The blocker is not restricted.
- The blocker no longer sees the blocked member's listings in `GET /api/v1/listings` (the search results are output-cached for anonymous requests only; a request with a token is never cached, so the blocker always gets a fresh, filtered answer, and the cache is evicted on block and unblock so anonymous visitors see the change too), in `GET /api/v1/listings/{id}/similar` and in `GET /api/v1/members/me/favorites` (the favorites stay saved and come back after unblocking). The listing page `GET /api/v1/listings/{id}` and the public profile stay open.
- When the block is created, every `Pending` offer between the two members (on any listing, whoever is the buyer) becomes `Rejected`, without a notification so the block stays private. Existing messages and reservations stay.
- Stored in `MemberBlocks` (`BlockerId`, `BlockedId`, `CreatedAt`; unique index on the pair, foreign keys to `Members` with cascade delete); migration `AddMemberBlocks`, on top of `AddOffers`. In the frontend (`frontend/src/features/blocks/`) the button "Blochează" / "Deblochează" is on the public profile and in the conversation, and the profile page has the list "Utilizatori blocați" with "Deblochează".

### Member reports and suspension

Members report other members (`POST /api/v1/members/{id}/reports`, optionally with the conversation it is about); Admins see them in `GET /api/v1/moderation/members`, the most reported first, with the pending reports of each member, and either dismiss them or suspend the member. A member suspended now stays in that list (`isSuspended: true`, `suspendedUntil`) even without pending reports, so the suspension can be lifted from there.

- A suspension is temporary (`until`, at most 365 days away) or permanent (`until` empty), always with a reason (1–500 characters). Admins cannot be suspended (403 `Member.CannotSuspendAdmin`), and an Admin cannot suspend themselves (403 `Suspension.Self`).
- A suspended member cannot log in (403 `Auth.AccountSuspended`, only with the right password), refresh (401, every refresh token is revoked) or call any endpoint that needs a token (401 `Auth.AccountSuspended`, also for access tokens issued before the suspension); open live-event connections are closed.
- Their listings are not changed, but every public query leaves them out by the owner (search, similar listings, listing page, photos, public profile and favorites answer as if they did not exist; Admins still see them). They come back by themselves when the suspension ends or is lifted.
- In the same commit their active reservations (as seller or buyer) are cancelled and their `Pending` offers are rejected; the other side is notified that the member is no longer available. These stay cancelled after the suspension. The pending reports about the member are confirmed.
- The member gets a bilingual email (Romanian, then English) with the reason and the end date in Romania time, or "permanent"; lifting the suspension sends a "reactivated" email.
- Which members are suspended is cached for 30 seconds (one entry for the whole app, cleared on every suspend and lift), so a temporary suspension that ends by itself is noticed within 30 seconds.
- Stored on `Members` (`SuspendedAt`, `SuspendedUntil`, `SuspensionReason`, `SuspendedById`) and in `MemberReports`; migration `AddMemberReportsAndSuspension`.

### Audit log

Every admin, security and payment action leaves one line in the audit log: who did it, what, on what and when. The handler adds the line before its single commit, so the action and its line are saved together or not at all; a failed action (400, 403, 404, 409) records nothing.

| Area | Action | Who (role) | Target |
|---|---|---|---|
| Moderation | `ListingHidden`, `ListingReportsDismissed` | the Admin (Admin) | the listing |
| Moderation | `MemberReportsDismissed`, `MemberSuspended`, `MemberSuspensionLifted` | the Admin (Admin) | the member |
| Catalogue | `CategoryUpdated` | the Admin (Admin) | the category key (`Textbook`) |
| Catalogue | `PickupPointCreated`, `PickupPointUpdated` | the Admin (Admin) | the pickup point |
| Security | `MemberDeleted` | the Admin (Admin) or the member themself (Member) | the member |
| Security | `PasswordChanged`, `PasswordReset`, `TwoFactorEnabled`, `TwoFactorDisabled`, `GoogleAccountCreated` | the member (Member) | the member |
| Security | `AccountLocked` | the login lockout (System, no actor id) | the member |
| Payments | `PromotionCheckoutStarted` | the seller (Member) | the payment |
| Payments | `PaymentSucceeded`, `PaymentFailed`, `PaymentSucceededPromotionNotApplied` | the Stripe webhook (System, no actor id) | the payment |
| ML models | `ModelVersionActivated` | the Admin (Admin) | the model version |
| ML models | `ModelRetrainingStarted` | the Admin (Admin) | the retraining run |
| ML models | `ModelVersionAccepted`, `ModelVersionRejected` | the retraining (System, no actor id) | the model version |

The role is the authority the action needed, not the account's role: an Admin who changes their own password is a Member action. `details` is a short text for people: what changed (`displayName: 'Manuale' -> 'Manuale de curs'`), how many reports or sessions were affected, the end and reason of a suspension, the listing and amount of a payment. Turning 2FA on when it is already on, signing in with Google to an existing account and a replayed Stripe event record nothing.

- **Never stored:** passwords, hashes, reset or 2FA codes, access or refresh tokens, emails, the Stripe session id, the webhook payload or its signature, card data (it never reaches the API), and the free text of a category description (only "description changed").
- **Kept forever and never changed:** there is no endpoint and no repository method that changes or deletes a line, and the unit of work refuses to save a changed or deleted line. The table has no foreign keys, so a line stays when its actor or its target is deleted.
- `GET /api/v1/admin/audit-log` (Admins only; 401 without a token, 403 for a member) returns one page, newest first (then by id): `{ items: [{ id, occurredAt, actorId, actorName, actorRole, action, targetType, targetId, details }], totalCount, page, pageSize, totalPages }`. `actorName` is the actor's current name, null for the System and for a deleted member.
- Filters, all optional and combinable: `action` and `targetType` (names from the table above and `Listing`, `Member`, `Category`, `PickupPoint`, `Payment`, `ModelVersion`, `RetrainingRun`; any case), `actorId`, `targetId` (trimmed), `from` and `to` (ISO 8601, both inclusive; `from` after `to` is 400 `AuditLog.InvalidRange`). Paging: `page` from 1, `pageSize` 1–100, default 20. Example: `GET /api/v1/admin/audit-log?action=MemberSuspended&from=2026-11-01T00:00:00Z&page=1&pageSize=50`.
- Stored in `AuditEntries` (indexes on `OccurredAt` descending, actor + time, target + time and action + time); migration `AddAuditLog`.

### Admin dashboard

The Admin page `/admin` (menu **Panou admin** / **Admin dashboard**, RO/EN, Admins only) shows the key numbers of the site on one screen, each card with links to the admin page that acts on it: listings (per status, new in the period, promoted now), members (total, registered in the period, suspended now, administrators), pending listing and member reports, messages (sent and suspicious in the period, new conversations), sales, reservations and offers, payments for promotions (per status and the money collected per currency), reviews (count and average rating), the active ML model versions and the last retraining run, and the system (overall health, each health check, requests and 5xx errors). Only counts and sums: no names or emails.

- **Periods, in UTC:** `today` (from 00:00 UTC today), `7d` (the default: the last 7 calendar days, today included) and `30d`. "New" numbers count what was created from the start of the period until now; statuses, suspensions, pending items and promotions are counted as they are now. Payments count the ones created in the period; "collected" is the money of the payments that succeeded in the period.
- **Cached for 30 seconds:** the database numbers of a period are counted at most every 30 s (one cache entry per period, in memory: a single API instance); `generatedAt` says when they were counted. The ML versions, the health checks and the request numbers are read on every call.
- **System numbers are since the last restart** of the API (from the in-memory metrics, see [Observability](#observability)), not per period; `errorRate` = 5xx errors / requests, 0 when there was none.
- `GET /api/v1/admin/dashboard?period=7d` (Admins only): 200 `{ period, from, to, generatedAt, listings, members, reports, messages, trade, payments, reviews, ml, system }`. A missing or empty `period` is `7d`; any other value than `today`, `7d`, `30d` (case matters) is 400 `Dashboard.InvalidPeriod`. 401 without a token, 403 for a member. Read-only.

### Listing statistics

- `POST /api/v1/listings/{id}/views` (204, public): the frontend calls it when the listing page opens (`GET /api/v1/listings/{id}` can be output-cached, so it cannot count). The viewer is the member id when there is a token, otherwise the random GUID in the `X-Visitor-Id` header (made by the browser and kept in `localStorage` under `campusmarket.visitorId`; no personal data). Neither: 400 `View.ViewerMissing`. A viewer counts **once per listing and day (UTC)**. Not counted (still 204): the seller's own views, `Draft` and `Hidden` listings, a repeat the same day. Unknown listing: 404.
- `GET /api/v1/listings/{id}/stats?days=30` (the seller or an Admin, otherwise 403 `Listing.NotOwner`; `days` 1-365, default 30): `{ listingId, days, from, to, totals: { views, favorites, messages, offers }, daily: [{ date, views, favorites, messages, offers }] }`. `daily` has one entry per day of the period (UTC, the oldest first, today last, zeros included). Views are the unique views above; favorites, messages (all messages of the listing's conversations, both sides) and offers (counter-offers included) come from their existing `CreatedAt` / `SentAt` columns.
- Stored in `ListingViews` (`ListingId`, `ViewerKey` = `m:<member id>` or `v:<visitor id>`, `Day`, `CreatedAt`; unique index on listing + viewer + day, foreign key to `Listings` with cascade delete); migration `AddListingViews`, on top of `AddListingEmbeddings`. The insert is `ON CONFLICT DO NOTHING`, so two simultaneous requests cannot duplicate or fail. In the frontend, "Anunțurile mele" has a "Statistici" button per listing: the four totals and a plain SVG bar chart per day (7, 30 or 90 days), in `frontend/src/features/listings/ListingStats.tsx`.

### Listing photos

The seller adds up to 5 photos to a listing (any status, a draft too), each a JPEG, PNG or WebP of at most 10 MB.

- `POST /api/v1/listings/{id}/photos`, `multipart/form-data` with the image in the `file` field: 201 with `{ id, listingId, url, thumbnailUrl, contentType, sizeBytes, createdAt, isGenerated, position }` and `Location` to the image. The format is read from the first bytes of the file, not from its name or the type the browser sends, so a renamed GIF is refused (400 `Photo.InvalidFormat`). Only one byte more than 10 MB is ever read into memory. A file that starts like an image but cannot be decoded is refused with `Photo.InvalidFormat` too.
- `GET /api/v1/listings/{id}/photos`: the photos sorted by `position`; the first one (`position` 0) is the cover. `url` is what an `<img src>` uses. The photos of a `Draft` are returned only to its seller or an Admin; for anyone else the answer is 404, like `GET /api/v1/listings/{id}`.
- A new photo goes at the end (`position` = last + 1). `PUT /api/v1/listings/{id}/photos/order` (the seller only) takes `{ "photoIds": [...] }` with every photo id of the listing exactly once, in the new order, and returns the photos in that order (400 `Photo.OrderMismatch` otherwise). Deleting a photo leaves a gap in the positions; the order stays correct.
- Every upload is processed before it is saved (see *Photo processing* below), so `contentType` is always `image/webp` and `sizeBytes` is the size of the saved image.
- If the file cannot be written to the storage, the upload answers 503 `Photo.StorageFailed` and saves nothing.
- `GET /api/v1/photos/{id}` (public, also for the photos of a draft: the ids are random GUIDs that cannot be guessed, so the link is the secret; it is not checked against the listing's status): the image, with `Cache-Control: public, max-age=86400` (a photo never changes; a new one gets a new id), `Content-Security-Policy: default-src 'none'` and `X-Content-Type-Options: nosniff` (a generated image is an SVG, which must not run anything when opened directly).
- `GET /api/v1/photos/{id}/thumbnail` (public, the same headers): the thumbnail, used by the cards, the gallery strip and the edit form (`thumbnailUrl`). A generated image or a photo from before the thumbnails has none: the URL then sends the image itself and `thumbnailUrl` is the same as `url`.
- `DELETE /api/v1/listings/{id}/photos/{photoId}` (the seller): 204, to make room for another photo; both files go.

The files are stored under one key per listing: `<listingId>/<photoId>.webp` and `<photoId>.thumb.webp`. `IPhotoStorage` (in `Common/Storage/`) is implemented twice: `LocalPhotoStorage` (in `Infrastructure/Storage/`) writes them to the local disk under `Storage:PhotosPath` (`photos` next to the API by default, `/app/data/photos` in Docker on the `campusmarket-data` volume), and `S3PhotoStorage` (same folder, uses `AWSSDK.S3`) writes them to an S3-compatible bucket (Supabase Storage on Render). The switch is configuration-only: when `Storage:S3:ServiceUrl` is set together with the `Storage__S3__AccessKey` and `Storage__S3__SecretKey` environment variables, the API picks `S3PhotoStorage`; otherwise it falls back to `LocalPhotoStorage`. The handlers (upload, delete, photo file, generate image, delete listing) depend on `IPhotoStorage` and do not change. The database (`Photos` table, migrations `InitialPostgres`, `AddPhotoPosition` and `AddPhotoThumbnails`) keeps only the file names, type, size and position. Deleting a listing removes its photo rows (cascade) and its files (one `DELETE` per key on disk, one `ListObjectsV2` + `DeleteObjects` in the bucket). With `S3PhotoStorage` the bucket is public (Supabase) and `GET /api/v1/photos/{id}` answers `302` to `Storage:S3:PublicBaseUrl/<listingId>/<fileName>` instead of streaming the bytes through the API, so the frontend `<img src>` keeps working unchanged with one extra hop.

### Photo processing

`UploadPhotoHandler` passes every upload through `IPhotoProcessor` (`Common/Images/`) before anything is saved; `SkiaPhotoProcessor` (`Infrastructure/Images/`) does it with [SkiaSharp](https://github.com/mono/SkiaSharp) 3.119.4, MIT license, plus `SkiaSharp.NativeAssets.Linux.NoDependencies` for the Debian image (no extra `apt-get`).

- The image is turned upright by its EXIF orientation (a phone photo taken in portrait is stored sideways with a flag), made at most 1600 px on its longer side and encoded as WebP (quality 80). The thumbnail for the lists is at most 400 px (quality 75). Neither is ever made larger.
- The encoder writes only the pixels, so all the EXIF data of the upload (GPS location, phone model, date) is dropped and never stored.
- The size in pixels is read from the header first: more than 40 megapixels → 400 `Photo.TooManyPixels`, so a small file that claims a huge image cannot use the server's memory. A JPEG is decoded straight at a smaller scale (n/8), which keeps the memory low for a phone photo.
- Why SkiaSharp: MIT, maintained by Microsoft / the .NET Foundation, decodes JPEG/PNG/WebP and encodes WebP, reads the EXIF orientation. ImageSharp was not used because its Six Labors Split License is free only for open source or small companies and version 4 checks a license key; Magick.NET (Apache 2.0) is much heavier. SkiaSharp 4.x is not used yet: on Windows it crashes the process (`AccessViolation` in `sk_codec_new_from_data`) on a JPEG with a corrupt header, where 3.119.4 returns no codec on Windows and Linux.
- `IPhotoStorage` is async and takes the content type, with keys `<listingId>/<fileName>`, so a bucket (S3/R2) can implement it without any change in the handlers.

### Generated images for listings without photos

A listing that is published without any photo gets a picture made by the app, so its card and its page are not empty. The picture is a photo with `isGenerated: true` and it goes away as soon as the seller adds a real photo (it does not count towards the 5-photo limit). The page labels an AI illustration "Ilustrație generată AI" / "AI-generated illustration" at the top of the picture (with a hint that it is not a photo of the item). The SVG is only a stand-in (`Photo.IsPlaceholder`): the frontend shows the category illustration instead, it is never a cover (`GetCoversAsync`), and when a model is set the SVG is replaced by the model's image (the service queues every Active listing at start, so the demo seed and older listings get a real picture too, within the daily limit).

- Publishing does not wait: `PublishListingHandler` puts the listing id in a queue (`IImageGenerationQueue`) after the commit and the endpoint answers 204; `ImageGenerationService` (a background service) makes the images one by one through `GenerateListingImageHandler`. At start the service also goes through the `Active` listings, so the demo seed on Render gets its pictures after every deploy.
- **Never for spam.** A listing the spam model flagged at publish (a pending automatic report, `Report.IsOpenSpamFlag`) is not queued, is skipped by the start-up pass, and is refused again by the handler (`Photo.ListingFlaggedAsSpam`), so no external API is called for it. When an Admin dismisses the report, the next start of the service gives it a picture; a confirmed report hides the listing.
- `GenerateListingImageHandler` checks again that the listing is `Active`, has no photo and is not flagged, because all three can change while it waits.
- **Provider**, chosen with `ImageGeneration:Provider` (`IImageGenerator`):
  - `Svg` (default): an 800×600 SVG with the colour and icon of the category, the title (at most 3 lines, whole words) and the category name. Only the seller's own words; every text is XML-escaped. It is also the fallback of the two others.
  - `Cloudflare` (meant for Render): FLUX.1 [schnell] on Cloudflare Workers AI, free tier (10,000 neurons a day, no card). Why this API: [docs/ml/ai-illustration.md](docs/ml/ai-illustration.md).
  - `Ollama`: a local image model through Ollama's OpenAI-compatible `POST /v1/images/generations` (`ImageGeneration:Ollama:BaseUrl`, `Model` `x/z-image-turbo`, `TimeoutSeconds`). Image generation in Ollama is experimental (it ran only on macOS when we checked).
  - With `Cloudflare` or `Ollama`, **any error or timeout** (no network, an error status, the free allowance used up, an answer that is not an image, an image that cannot be decoded) gives the SVG, with a warning in the log. `Cloudflare` without its two keys starts normally, uses the SVG and logs a warning once.
- **The prompt** is English and asks for no text in the picture: `simple flat cartoon illustration of <subject>, plain light background, soft colors, centered, no text, no letters, no logos, no watermark`. With `Cloudflare` the subject comes from a small LLM on the same account (`@cf/meta/llama-3.1-8b-instruct`, `ImageGeneration:Cloudflare:UseTextModel`), which gets only the title and the first 300 characters of the description after emails, links, phone numbers and @handles are taken out. Its answer is used only when it is a short English noun phrase (letters only, at most 10 words, not a refusal). Otherwise, and for `Ollama`, the subject comes from a word list (`Domain/Photos/IllustrationPrompt`): about 120 things students sell, with their Romanian forms, plus colours, kinds and the subject of a book ("Vând pisică" → "a cat", "Bicicleta MTB rosie" → "a red mountain bike", "Notite curs chimie" → "handwritten chemistry notes"). Only known words are kept, so a name, a brand or a phone number never reaches the picture; with no known word the category gives the subject.
- **The image** of a model (PNG/JPEG/WebP) goes through `IPhotoProcessor` like an upload (at most 1600 px WebP + 400 px WebP thumbnail, no metadata) and both files are saved through `IPhotoStorage`, so they go to Supabase Storage when `Storage__S3__*` is set. The SVG has no thumbnail.
- **Daily limit:** at most `ImageGeneration:DailyLimit` (100) calls to the image model per UTC day, the day Cloudflare's free allowance resets (`DailyImageLimit`, with `TimeProvider`). Every call counts, also one that fails, and a deleted illustration does not give its place back. After a restart the count starts again from the model images saved since 00:00 UTC. Past the limit the API is not called and the listing gets the SVG at once: it does not wait for the next day, so its page is never empty, and nothing has to be scheduled. `0` never calls the model; the `Svg` provider has no limit. 100 pictures cost about 5,800 of the 10,000 free neurons, which leaves room for the LLM and for retries.
- `ImageGeneration:Enabled` (true) turns the whole thing off; the integration tests turn it off except in their own tests.
- No migration: an AI illustration uses the existing `IsGenerated` and `ThumbnailFileName` columns of `Photos`.

**Turning it on (Render):** create a free Cloudflare account, copy the Account ID (Workers AI page), create an API token with the *Workers AI* permission (template "Workers AI"), and set these environment variables:

| Variable | Value |
|---|---|
| `ImageGeneration__Provider` | `Cloudflare` (`Svg` or `Ollama` to change provider) |
| `ImageGeneration__Cloudflare__AccountId` | the Account ID. **Only as an env var**, never in `appsettings.*`. |
| `ImageGeneration__Cloudflare__ApiToken` | the API token. **Only as an env var**, never committed. |
| `ImageGeneration__DailyLimit` | optional, default `100` |
| `ImageGeneration__Cloudflare__UseTextModel` | optional, `false` to use only the word list for the prompt |

`ml/scripts/measure-image-api.sh` draws the 10 demo pictures of the model card with the same keys, to check them.

### Listing translation

The UI is Romanian/English; the listings are translated too, with [DeepL](https://www.deepl.com/pro-api). On the Romanian site the listing page has a **"Tradu în engleză"** button (it shows the translation, **"Vezi originalul"** goes back); on the English site the listing is shown in English by default with a **"Show original"** button, and the cards use the English title.

- **Setting `DEEPL_API_KEY`.** The key is read from configuration, so it is an environment variable: on **Render**, add `DEEPL_API_KEY` under *Environment → Environment Variables*; **locally**, set it in your own environment before `dotnet run` (PowerShell: `$env:DEEPL_API_KEY = "<key>"`; or the Rider run configuration). **Never put it in git** (not in `appsettings*.json`, not in `docker-compose.yml`, not in the Postman collection). A key ending with `:fx` is a Free key and uses `api-free.deepl.com`; any other key uses `api.deepl.com`.
- **Without a key.** In Development and in the tests a `FakeTranslator` is used (no network; the text only gets a `[EN] ` prefix and the original counts as Romanian). In Production there is no translation: `GET /listings/{id}/translation` answers **503** `Translation.Unavailable`, and the app starts normally.
- **Free tier limit.** DeepL API Free allows **500,000 characters per month**. When it is used up (or DeepL is down) DeepL answers an error, which the API turns into the same 503; the frontend then keeps the original text. Only titles and descriptions are sent (at most ~1,100 characters per listing), and each text is sent once, because of the cache below.
- **Cache.** The table `ListingTranslations` (migration `AddListingTranslations`) has one row per `(ListingId, TargetLanguage)` (unique) with the translated title and description, the `SourceLanguage` DeepL detected, a `SourceHash` (SHA-256 of the original title and description) and `CreatedAt`. When the seller edits the listing the hash no longer matches, so the translation is stale and is made again; it is deleted with the listing.
- `GET /api/v1/listings/{id}/translation?lang=en` (public, only for listings the caller may see, like `GET /listings/{id}`): a fresh cached translation is returned as it is; otherwise the text is translated, stored and returned. If the original is already in the target language the original comes back (`isOriginal: true`) and DeepL is not asked again. `lang` is `en` or `ro`; another value is **400** `Translation.UnsupportedLanguage`.
- **In the background.** After publish and after an update the listing id is put in a queue (`ITranslationQueue`) and `TranslationService` translates it to English, so the English lists are ready; the request does not wait and a failure is only logged. `Translation:BackgroundEnabled` (true) turns it off; the integration tests turn it off.
- **DeepL errors.** Quota used up (**456**), too many requests (**429**), any **5xx**, a wrong key or a timeout become a **503**: `Translation.QuotaExceeded` for 456 and `Translation.Unavailable` for the others. Only the status code is logged, never the key or the text, and nothing is stored, so the next request tries again. After a 456 the background translation pauses for an hour (the waiting listings are skipped) and the startup backfill stops its current run (on `Translation.QuotaExceeded`, checked by code); both are retried by the next edit, request or start.
- **Rate limit.** `GET /listings/{id}/translation` is limited per client IP address with the app's rate limiter (policy `translation`): 30 requests per minute, then **429**. `RateLimiting:TranslationPermitLimit` changes it; the integration tests raise it.
- **Backfill at startup.** The listings that existed before the translation (or were edited while DeepL was down) are covered by `TranslationBackfillService`: once, right after the app starts, it translates the `Active` listings that have no fresh English translation, newest first, in batches of `Translation:BackfillBatchSize` (10) with `Translation:BackfillPauseSeconds` (5) between batches. It does nothing without a real translator (Production without `DEEPL_API_KEY`), stops when DeepL stops answering (for example the free quota is used; the rest is done at the next start), logs how many listings it translated, and a failure is only logged. It is turned off with `Translation:BackgroundEnabled=false`, like the other background translation (the integration tests do that).
- **Lists.** `GET /api/v1/listings?lang=en` returns the cached English title (only a fresh one) when it exists, otherwise the original; it never calls DeepL.

### Web Push notifications

A member can turn on notifications for a browser from the profile page (the permission is asked only on that click). The browser's subscription is stored in `PushSubscriptions` (migration `AddPushSubscriptions`, one row per endpoint). A new chat message sends a push to the other member; the text is Romanian and does not include the message. A push failure never fails the message, and a subscription the push service answers 404/410 for is deleted. Logging out unsubscribes the browser.

- **Keys.** Generate a VAPID pair once with `npx web-push generate-vapid-keys` and set `Push__VapidPublicKey`, `Push__VapidPrivateKey` and `Push__VapidSubject` in your environment. Never put them in git.
- **Local testing.** The service worker is registered only in production builds, so use `npm run build` and `npm run preview`, not `npm run dev`.

### Notifications

Members are told when something relevant happens to a listing of theirs. Several kinds of event write a notification, in the same unit of work as the action: `ReservationCreated` (the seller is told when the listing is reserved: "<buyer> reserved <title>"), `ListingSold` (the buyer is told when the sale is confirmed: "<title> was sold to you"), `ReservationExpired` (the buyer is told when the 48-hour reservation window elapses: "your reservation for <title> expired") and `ListingExpired` (the seller is told when the listing expires after 30 days: "Your listing <title> expired", with an email too; see Listing expiry) and `ReviewReceived` (the seller is told when the buyer reviews the sale: "<buyer> rated <title> <rating>/5"; see Seller reviews), and `OfferReceived`, `OfferCountered`, `OfferAccepted`, `OfferRejected` (see Price offers), and `SavedSearchMatch` (a new listing matches a saved search of the member; see Saved searches). `GET /api/v1/members/me/notifications` returns the member's notifications newest first, with `unreadCount` across all of them regardless of paging or `unreadOnly`. `POST /api/v1/members/me/notifications/{id}/read` marks one as read (idempotent: calling it again keeps the first `readAt`); `POST /api/v1/members/me/notifications/read-all` marks every unread one of the current member as read. A notification that does not exist or belongs to another member is a `404` either way, so an id lookup cannot reveal whose notification it is. Notifications are stored in their own table (`Notifications`, migration `InitialPostgres`), with an index on `(MemberId, CreatedAt)` and a cascade foreign key to `Members`.

### Live events (Server-Sent Events)

New messages and notifications reach the open pages at once, without the page asking again every few seconds. `GET /api/v1/members/me/events` (logged in) answers `text/event-stream` and keeps the connection open; the server writes one event per change:

```
event: message
data: {"type":"message","conversationId":"096ed240-..."}

event: notification
data: {"type":"notification","conversationId":null}
```

- `message`: a new message in one of your conversations, written by the other member (the sender gets nothing). `notification`: a new notification for you (any of the kinds in [Notifications](#notifications): reservations, sales, expiries, reviews, price offers). `read`: you marked a conversation read, maybe in another tab (see [Unread messages](#unread-messages)). `ping`: right after the connection opens, then every `LiveEvents:HeartbeatSeconds` (25), so a proxy (Render) does not close an idle connection.
- An event only says that something new is there; the page then loads it through the normal endpoints, so the stream never carries message texts.
- Events are published by `EfUnitOfWork` **after** a successful save (new `Notification` and `Message` rows, a conversation marked read), so no handler had to change and a member is never told about something that was not saved. `ILiveEvents` (`Common/Events/`) is implemented by `InMemoryLiveEvents` (`Infrastructure/Events/`): one channel per open connection, so two tabs both get the event. It works because the API runs as one instance; with several instances the events would need a shared broker (Redis, Postgres `LISTEN/NOTIFY`).
- The frontend (`frontend/src/features/live/`) reads the stream with `fetch`, not `EventSource`, because `EventSource` cannot send the `Authorization` header and a token in the URL would end up in logs. It reconnects after 2 s, then up to 30 s. The notifications badge, the unread messages badge and the messages pages reload on an event; the conversation page asks every 5 s only while the stream is not connected. The server keeps no events for a closed connection, so when the stream opens again after a break the frontend sends its own `reconnected` event and these pages load again, catching up with what was sent meanwhile.

Why SSE and not WebSocket or SignalR: the data only goes from the server to the browser (the browser already sends with normal requests), SSE is plain HTTP (same authentication, CORS and proxies as the rest of the API, no extra package), and the format is a few text lines. ASP.NET Core has it built in (`TypedResults.ServerSentEvents`). The full check of whether SignalR is needed (what is live, what is still polled, when to revisit) is in [ADR 0001](docs/adr/0001-live-notifications-sse-not-signalr.md).


## 4. Domain model

```mermaid
classDiagram
    class Member {
        Guid Id
        string Name
        string Email
    }

    class Listing {
        Guid Id
        Guid SellerId
        string Title
        Category Category
        Condition Condition
        decimal AskingPrice
        ListingStatus Status
        int Version
        DateTimeOffset CreatedAt
        DateTimeOffset? ExpiresAt
        Publish(expiresAt) Result
        Expire(now) bool
        Renew(expiresAt) Result
        Reserve(buyerId, now) Result
        ConfirmSale(sellerId) Result
    }

    class Reservation {
        Guid Id
        Guid ListingId
        Guid BuyerId
        DateTimeOffset CreatedAt
        DateTimeOffset ExpiresAt
        ReservationStatus Status
        Cancel(buyerId) Result
        IsExpired(now) bool
    }

    class ListingStatus {
        <<enumeration>>
        Draft
        Active
        Reserved
        Sold
        Hidden
        Expired
    }

    class Condition {
        <<enumeration>>
        New
        Good
        Worn
    }

    class ReservationStatus {
        <<enumeration>>
        Active
        Cancelled
        Expired
        Completed
    }

    Member "1" --> "0..*" Listing : sells
    Member "1" --> "0..*" Reservation : holds
    Listing "1" --> "0..*" Reservation : has
    Listing ..> ListingStatus
    Listing ..> Condition
    Reservation ..> ReservationStatus
```

**Relationships:** a `Member` sells many `Listing`s (**one-to-many**, through `Listing.SellerId`). Members and listings are also connected **many-to-many** through the join entity `Reservation` (`MemberId` + `ListingId`): a member can reserve many listings, and a listing can have many reservations over time. A `Listing` owns its reservations and exposes them only as `IReadOnlyList<Reservation>`. `Favorite` is a second join entity between members and listings (`MemberId` + `ListingId`, at most one per pair). `Report` links a listing to the member who reported it (`ReporterId` is empty for the automatic reports of the spam model). `Review` links a sold listing to its seller and its buyer, with the rating.

**Value objects:** `Money` (amount > 0) and `Email` (normalized to lower case, one `@` with text before and after) are immutable records that can only be created through a factory returning `Result<T>`.

### Listing lifecycle

```mermaid
stateDiagram-v2
    [*] --> Draft : CreateListing
    Draft --> Active : PublishListing
    Active --> Reserved : ReserveListing
    Reserved --> Active : CancelReservation / reservation expired (48h)
    Reserved --> Sold : ConfirmSale
    Active --> Hidden : HideListing (Admin)
    Reserved --> Hidden : HideListing (Admin)
    Active --> Expired : ListingExpiryService (ExpiresAt passed)
    Expired --> Active : RenewListing (seller)
    Sold --> [*]
```

Any other transition returns an error through `Result<T>` (for example "a sold listing cannot be reserved").

## 5. Key flows

### Hard rule: two buyers reserve the same listing at the same moment

Optimistic concurrency: `Listing.Version` is a concurrency token in EF Core. Both requests read version 5; the first save changes it to 6; the second save finds that the row no longer has version 5, EF Core throws `DbUpdateConcurrencyException`, and the global exception handler (`Infrastructure/ErrorHandling/GlobalExceptionHandler.cs`) turns it into **409 Conflict** with the code `Concurrency.Conflict`.

```mermaid
sequenceDiagram
    actor A as Buyer A
    actor B as Buyer B
    participant API as ReserveListing handler
    participant DB as PostgreSQL

    A->>API: POST /api/v1/listings/42/reservations
    B->>API: POST /api/v1/listings/42/reservations
    API->>DB: load listing 42 (Version = 5)
    API->>DB: load listing 42 (Version = 5)
    Note over API: both pass the business rules
    API->>DB: UPDATE ... WHERE Id = 42 AND Version = 5
    DB-->>API: 1 row updated (Version = 6)
    API-->>A: 201 Created
    API->>DB: UPDATE ... WHERE Id = 42 AND Version = 5
    DB-->>API: 0 rows updated
    API-->>B: 409 Conflict
```

Two requests rarely meet at exactly the same moment in a test, so the integration test (`ErrorHandling/ErrorHandlingTests.cs`) makes the conflict happen on purpose: a test unit of work changes the row's `Version` right before the save, EF Core throws a real `DbUpdateConcurrencyException`, and the test checks the 409 and that only the other change was saved.


## 6. Architecture

### Planned folder structure

```
CampusMarket.sln
├── src/
│   ├── CampusMarket.Api/
│   │   ├── Features/                 # one folder per slice
│   │   │   ├── Members/CreateMember/
│   │   │   ├── Listings/CreateListing/
│   │   │   ├── Listings/PublishListing/
│   │   │   ├── Listings/GetListings/
│   │   │   ├── Listings/GetListingById/
│   │   │   ├── Reservations/ReserveListing/
│   │   │   ├── Reservations/CancelReservation/
│   │   │   ├── Listings/ConfirmSale/
│   │   │   ├── Reservations/GetMyReservations/
│   │   │   └── Pricing/SuggestPrice/
│   │   ├── Domain/                   # Member, Listing, Reservation, enums
│   │   ├── Infrastructure/           # DbContext, repositories, UnitOfWork
│   │   ├── Common/                   # Result<T>, Error, endpoint helpers
│   │   └── Program.cs
│   └── CampusMarket.Train/           # console tool: train + evaluate the price model
├── tests/
│   ├── CampusMarket.UnitTests/
│   └── CampusMarket.IntegrationTests/
├── data/
│   └── synthetic-sales.csv           # SYNTHETIC training data
├── postman/
│   └── CampusMarket.postman_collection.json
└── README.md
```

Each slice folder contains the request/response records, the handler and the endpoint mapping for that one use case.

### Design decisions

| Decision | Why |
|---|---|
| Vertical slices | Each use case lives in one folder, so team members rarely edit the same files. |
| Repository + Unit of Work | Handlers do not depend on EF Core directly and can be tested with fakes. |
| `Result<T>` | Business rule violations are expected outcomes, not exceptions. The endpoint maps them to HTTP codes. |
| `TimeProvider` | The 48h expiry can be tested by moving a fake clock forward. |
| `Version` concurrency token | Solves the hard rule without locks. |
| API versioning (`/api/v1/`) | All endpoints live in one versioned route group. If a contract ever has to change in a breaking way, we add `/api/v2/` next to it instead of breaking existing clients and Postman tests. |


## 7. Work packages

The project is divided into five work packages.

| Package | Slices and tasks | Tests |
|---|---|---|
| **Shared infrastructure** | Solution setup, `Result<T>`, DbContext, repositories, Unit of Work, `TimeProvider` registration, `/api/v1` route group, error → HTTP mapping | Unit tests for `Result<T>` |
| **Member** | `CreateMember` | Handler tests |
| **Listing** | `CreateListing`, `PublishListing`, `GetListings` (filters + paging), `GetListingById` | Domain rules for `Listing`, query tests |
| **Reservation** | `ReserveListing`, `CancelReservation`, `ConfirmSale`, `GetMyReservations`, 48h expiry, max 3 reservations, concurrency 409 | Rules + fake clock tests, parallel reservation integration test |
| **AI module** | Synthetic CSV generator, `CampusMarket.Train` (train + evaluate + baseline), `IPriceSuggester`, ML.NET and Fake implementations, `SuggestPrice` endpoint | Fake suggester tests, endpoint test |

However the work is split, every slice comes with its tests, its Postman requests and a README update, and every pull request is reviewed by another member.

**Order matters:** the shared infrastructure blocks everything else, so it is done first. The AI module does not depend on the database, so it can be worked on in parallel.



## 8. How we work

### Git workflow

- `main` is always working.
- Each task gets its own branch: `feature/reserve-listing`, `fix/listing-paging`.
- Work is merged through a **pull request** reviewed by at least one other member.
- Small commits with clear messages: `Add 48h expiry to Reservation`.

### Definition of done for a slice

- [ ] Endpoint works and returns the right HTTP codes
- [ ] Business rules return `Result` errors, not exceptions
- [ ] Unit tests for the rules
- [ ] Request(s) added to the Postman collection
- [ ] SonarQube Cloud quality gate passed, with **100% coverage on new code**
- [ ] Reviewed and merged into `main`

### Communication

- Weekly team meeting (after the lab) to check progress and plan the next week.
- Tasks tracked as GitHub Issues, one per slice, assigned to whoever picks it up.
- A team chat group for day-to-day questions.

### Code conventions

The naming and code conventions for C# and TypeScript/React, with the documented exceptions, are in [CONTRIBUTING.md](CONTRIBUTING.md).

## Testing

- **Run the unit tests:** `dotnet test tests/CampusMarket.UnitTests`
- **Run the integration tests:** `dotnet test tests/CampusMarket.IntegrationTests` (Docker must be running: the tests start a PostgreSQL container with Testcontainers)
- **Generate the coverage report** (run from the repository root, install the tool once with `dotnet tool install -g dotnet-reportgenerator-globaltool`):

  ```
  dotnet test tests/CampusMarket.UnitTests --collect:"XPlat Code Coverage" --settings coverlet.runsettings --results-directory ./TestResults
  ```

  ```
  reportgenerator -reports:"TestResults/**/coverage.opencover.xml" -targetdir:coverage-report -reporttypes:Html -filefilters:"+*Domain*;+*Features*Handler.cs;+*Infrastructure*Observability*MetricsRegistry.cs"
  ```

- **Open the report:** open `coverage-report/index.html` in a browser
- **Coverage exclusions:** see the list below, each one with its reason
- **Run the end-to-end tests:** `npm run e2e` in `frontend/`, with the API, PostgreSQL and Mailpit running (see below)

### End-to-end tests (Playwright)

`frontend/e2e/` drives Chromium through the real pages against the real API on PostgreSQL; the 2FA codes are read from Mailpit. They cover: register (success screen → `/login`), login (Student without 2FA, wrong password), two-factor login of the seeded Admin (code from Mailpit → admin page), publishing a listing with a photo (it appears on its page), search by keyword, and the full user journey: messaging (a buyer finds a listing and writes, the seller replies, both see the conversation live), reservation and sale (the buyer reserves, the seller confirms the sale through the API, the buyer sees it completed and the listing sold), review (after a completed purchase the buyer rates the seller, the review appears on the seller's profile), report listing (a member reports someone else's listing and sees the thank-you notice) and moderation (the Admin hides a reported listing, it leaves the queue and the "Anunț ascuns" entry appears in the audit log). A setup project registers one Student and logs in once; the other tests reuse that saved login, and a test that needs a second member (buyer, seller, Admin) opens it in a second browser context. The tests are generated with the `e2e-testing` skill (`.claude/skills/e2e-testing/SKILL.md`).

Run locally (Git Bash, from the repository root):

```
docker compose up -d db mailpit
bash ml/scripts/download-photo-model.sh     # once: the API does not build without the photo model
```

```
cd src/CampusMarket.Api
Email__Host=localhost Email__Port=1025 Email__UseSsl=false RateLimiting__RegisterPermitLimit=50 \
  RateLimiting__LoginPermitLimit=50 SemanticSearch__Enabled=false Ml__PhotoCategory__Enabled=false \
  dotnet run --launch-profile http
```

```
cd frontend
npm ci
npx playwright install chromium             # once
npm run e2e                                 # starts `npm run dev` when nothing answers on 5173; npm run e2e:ui for the UI mode
```

- **Login rate limit:** the `login` policy (login, 2FA code check, resend-code and forgot-password together, per minute per IP) is `RateLimiting:LoginPermitLimit`: **5** by default, which production keeps (no key in any `appsettings*.json`), and **50** in `e2e.yml` and in the local e2e command above. One full run uses 12 (written file by file at the top of `frontend/e2e/login.spec.ts`), so consecutive local runs need no pause.
- **Admin-mailbox tests:** `two-factor.spec.ts` and `moderation.spec.ts` both read the seeded Admin's 2FA emails in Mailpit, so they run one after the other, never in parallel: `playwright.config.ts` puts them in the projects `admin-mailbox-1` and `admin-mailbox-2` (the second depends on the first), while the other tests run in parallel in `chromium`.
- **Report:** `npx playwright show-report` (`frontend/playwright-report/`); traces of failed tests in `frontend/test-results/`. Both are git-ignored.
- **CI:** `.github/workflows/e2e.yml` runs on every pull request and on pushes to `main`: PostgreSQL (`pgvector/pgvector:pg17`) and Mailpit as services, the photo model download (cached), the API in Development, the production build of the frontend with `vite preview` on 5173, then `npx playwright test` (Chromium only). On failure it uploads the report, the traces and the API log as the artifact `playwright-report`.

### Mutation testing

Stryker.NET checks that the unit tests really verify the code: it changes `Domain/` and the handlers on purpose and checks that a test fails each time. **Current mutation score: 100%** (326 mutants killed, 0 survived; 82.13% in week 4).

```
dotnet tool install -g dotnet-stryker
cd tests/CampusMarket.UnitTests
dotnet stryker
```

Details and the two equivalent mutants: [MUTATION.md](MUTATION.md). Report: `mutation-report/mutation-report.html`.

### Coverage exclusions

The coverage report covers only `Domain/` and the handlers (`*Handler.cs`), and the target is 100% for them. Everything else is outside the target:

- `Program.cs`: starts the web host, no logic to test (also excluded in the CI).
- `CampusMarketSetup.cs`: only registers services and routes.
- `Common/CQRS/`: marker interfaces and reflection-based handler registration, checked by the integration tests.
- `Infrastructure/`: EF Core DbContext, configurations, repositories and unit of work, no domain logic, covered by the integration tests.
  Exception: `Infrastructure/Observability/MetricsRegistry.cs` is part of the unit target (see *"Feature: Observability (Sara)"*): it holds real logic (counters, error rule, average, p95, ring reservoir) and no I/O, so it can be tested exactly with a fake `TimeProvider`.
- `Features/` except `*Handler.cs`: endpoints, requests, responses, commands and queries are HTTP mapping or plain data, covered by the integration tests.
- `ml/**`: dev tools for the AI module (synthetic dataset generator), not app code shipped by the API.
- `load-tests/**`: k6 scripts, not application code, no unit tests.
- `frontend/**`: the web frontend (TypeScript), outside the .NET coverage (also excluded in the CI).

SonarCloud measures more than this report: the whole API, merged from all the test projects, is at 100%. It leaves out only `Program.cs`, `ml/**`, `load-tests/**`, `frontend/**` and the EF Core migrations (`**/Migrations/**`), which are generated and whose `Down()` methods never run, because the app only applies migrations.

---

## Observability

The API ships with two in-memory, thread-safe aggregators that answer "is the API healthy and how fast is it?" without any external dependency. Both are also published on a named `Meter` (`CampusMarket`, `System.Diagnostics.Metrics`) so a later OpenTelemetry exporter can read the same counters without touching the call sites (`Infrastructure/Observability/CampusMarketMeters.cs`).

**What is measured:**

- **HTTP requests**, per **route template** (`GET /api/v1/listings/{id}` is one bucket, not one per id) and status code: the number of requests, the number of errors (status `>= 500`), and the response time (**average** and **p95**, since start). `/health`, `/health/live`, `/health/ready` and `/api/v1/admin/metrics` itself are excluded on purpose — they are polled constantly and would drown out the real traffic. Recorded by `MetricsMiddleware`, which times every request and reads the final status after `UseExceptionHandler`, so a thrown exception is still counted as a 500.
- **ML predictions**, per model (`price`, `category`, `spam`, `message-spam`): the number of predictions and the average duration. One line in each ML service (`PriceSuggester`, `CategorySuggester`, `SpamDetector`, `MessageSpamDetector`) wraps the `pool.Predict(...)` call in `MetricsRegistry.MeasurePrediction(...)`.

**Endpoint:** `GET /api/v1/admin/metrics` (Admin policy, 401 without a token, 403 with a non-admin one). Returns a point-in-time snapshot of the two aggregators as JSON:

```json
{
  "endpoints": [
    {
      "route": "GET /api/v1/listings",
      "requests": 42,
      "errors": 0,
      "averageMs": 7.84,
      "p95Ms": 18.12,
      "statusCodes": { "200": 42 }
    }
  ],
  "mlPredictions": [
    { "model": "price",    "count": 5, "averageMs": 11.3 },
    { "model": "category", "count": 5, "averageMs":  9.2 },
    { "model": "spam",     "count": 5, "averageMs":  6.7 }
  ]
}
```

A Postman request `Metrics (Admin, 200)` under the **Admin** folder calls it with the `adminToken` variable.

---

## Machine learning

The AI module (price, category and spam) is trained offline and served by the API.

Index of all ML models, metrics and limits: [ML.md](ML.md).

```
ml/
├── CampusMarket.ML.DatasetGenerator/   # writes the synthetic CSV
├── CampusMarket.ML.Training/           # loads the CSV and trains the models
├── data/
│   ├── catalog/                        # dataset v2 catalog, one JSON per category
│   │   ├── textbook.json
│   │   ├── notes.json
│   │   ├── electronics.json
│   │   ├── labequipment.json
│   │   └── other.json
│   └── listings.csv                    # synthetic dataset, generated
└── models/
    └── *.zip                           # trained models, committed
```

Flow: **catalog → dataset → training → models → API**. The catalog is the
source of truth for item types, prices and natural Romanian titles and
descriptions; the generator reads it and layers on realistic noise; the
training project reads the CSV, runs a 70 / 15 / 15 train / validation / test
split and writes the trained models into `ml/models/`. The `.csproj` of the
API copies every `ml/models/*.zip` to its output under `ml-models/`, so the
API runs without training.

The split is **group-aware by `TemplateId`** (`DatasetSplit`, seed `2026`): both
`TrainTestSplit` cuts pass `samplingKeyColumnName = TemplateId`, so every row
of an item type lands in exactly one of train / validation / test and the
quality tests therefore evaluate on item types the model has never seen. Pure
spam rows are grouped by their spam pattern (one `TemplateId` per spam
description body, e.g. `spam-00` … `spam-11`), so the test set holds spam
patterns the model has never seen. On top of that, `PriceTrainer` runs a
**5-fold grouped cross-validation** on train + validation (test held out,
same non-spam filter as the price evaluation) and reports R², MAE and RMSE as
mean ± std — a tighter check of how well the model generalizes than a single
hold-out split.

### Baselines

After training, the program prints a side-by-side table comparing each model
against trivial baselines on the same test part (`DatasetSplit`, grouped by
`TemplateId`). The model must beat the baselines on every metric; if it does
not, it is not learning anything the baselines miss.

Baselines (`ml/CampusMarket.ML.Training/Evaluation/Baselines.cs`):

- **Price** (non-spam rows): predicts the mean price of the same
  `Category × Condition` from the train part, falling back to the category
  mean and then the global mean.
- **Category** (non-spam rows):
  - (a) always the most frequent class of the train part;
  - (b) a short Romanian keyword rule
    (`carte`/`manual`/`curs` → Textbook, `notite`/`rezumat` → Notes,
    `laptop`/`telefon`/`casti` → Electronics,
    `microscop`/`halat`/`pipeta` → LabEquipment, else Other).
- **Spam** (all rows): the description or title contains a phone number, a
  link, `whatsapp`/`telegram`, three or more exclamation marks, or the price
  is `<= 5` lei.

Last run (seed `2026`, 15% grouped test part):

Price (non-spam, test):

| Metric | Model (LightGbm on log1p(Price) with the Text features, picked by MAE on validation) | Baseline (mean by Category × Condition) |
|---|---|---|
| R² | **0.480** | 0.274 |
| MAE | **267.44** lei | 345.44 lei |
| RMSE | **589.85** lei | 697.05 lei |
| MAPE | **76.4%** | 179.6% |

Details of the 12-candidate selection, the per-category MAE and the
5-fold grouped CV are in [docs/ml/price.md](docs/ml/price.md).

Category (non-spam, test):

| Metric | Model (SDCA max entropy) | Most frequent class | Keyword rule |
|---|---|---|---|
| Micro accuracy | **0.853** | 0.281 | 0.519 |
| Macro accuracy | **0.858** | 0.200 | 0.484 |

Spam (all rows, test):

| Metric | Model (SDCA logistic) | Rule baseline |
|---|---|---|
| Accuracy | **1.000** | 0.987 |
| Precision | **1.000** | 0.667 |
| Recall | 1.000 | 1.000 |
| F1 score | **1.000** | 0.800 |

### External evaluation

`ml/data/external.csv` is an out-of-catalog sanity check: an AI was asked
to draft 125 second-hand student listings without access to our catalog or
`listings.csv`, then the team rewrote the first 30 rows after real
listings we have seen (titles and phrasing we did not generate) and kept
the rest as review-light drafts. Columns match `listings.csv` exactly
(`Title,Description,Category,Condition,Price,IsSpam,TemplateId`, all with
`TemplateId = external`), and the file carries no personal data — no
names, phone numbers, email addresses or links to real sellers. 122 rows
load as data (the last 3 lines are blank), of which 102 are non-spam and
20 are spam, roughly balanced across the five categories (Electronics 27,
LabEquipment 23, Notes 24, Other 25, Textbook 23). After training, the
program loads the saved `.zip` models — the same files the API serves —
and scores them on these rows next to the baselines from `Baselines.cs`.

Last run (seed `2026`):

| Task | Metric | Test (model) | Test (baseline) | External (model) | External (baseline) |
|---|---|---|---|---|---|
| Price (non-spam) | R² | **0.480** | 0.274 | **0.312** | 0.232 |
| Price (non-spam) | MAE (lei) | **267.44** | 345.44 | **159.74** | 200.77 |
| Price (non-spam) | MAPE | **76.4%** | 176.5% | **68.7%** | 132.7% |
| Category (non-spam) | Micro accuracy | **0.853** | 0.281 | **0.618** | 0.196 |
| Category (non-spam) | Macro accuracy | **0.856** | 0.200 | **0.616** | 0.200 |
| Spam (all) | Accuracy | **1.000** | 0.987 | 0.918 | 0.910 |
| Spam (all) | Precision | **1.000** | 0.667 | 1.000 | 0.765 |
| Spam (all) | Recall | 1.000 | 1.000 | 0.500 | 0.650 |
| Spam (all) | F1 score | **1.000** | 0.800 | 0.667 | 0.703 |

The category model still beats its baseline on external by a wide margin
(0.618 vs 0.196 micro), and the price model keeps the lower MAE
(174.27 lei vs 200.77 lei) and MAPE (79.3% vs 132.7%). On R² the two are
close (0.239 vs 0.232): the rewritten external rows carry a long
Electronics tail — HDD extern 20TB, Macbook Air M1, Samsung Galaxy Tab
S9 FE+ — where the model systematically under-shoots the most expensive
items, while the Category × Condition mean recovers variance from
out-of-catalog mixes it had not seen on the test part. Spam is the
honest miss: the test part is saturated because synthetic spam signals
the generator plants (links, phone numbers, `!!!`, 1-leu prices) are the
same the rule baseline catches, so both reach 1.000. The external set
has ten subtle spam rows with normal titles, normal prices and no scam
keywords (`"Laptop gaming i7 ieftin"`, `"Notite drept civil"`, `"Bilet
festival Untold"`), which neither the model nor the rule catch — recall
drops to 0.500 for the model and 0.650 for the rule. That gap is a
dataset-v2 limit and a task for the next iteration of the spam
generator, not a regression in the committed model.

### Dataset v2

- **Seed:** `const int Seed = 2026` in both the generator and the trainer, so
  every run produces identical bytes.
- **Catalog:** 5 JSON files in `ml/data/catalog/` (over 300 item types total,
  covering textbooks per subject and year, notes, laptops, phones, headphones,
  PC parts, small appliances, dorm furniture, clothes, shoes, bikes, scooters,
  lab equipment, musical instruments, sports gear, games, kitchen items,
  decorations, tickets and more). Every item has **8+ natural titles** and
  **8+ descriptions** in Romanian, a realistic price range in lei and typical
  conditions. Items are mapped to one of the five `Category` values
  (`Textbook`, `Notes`, `Electronics`, `LabEquipment`, `Other`).
- **Variation at generate time:** the seeded `Random` strips diacritics in
  about 55% of rows, introduces an occasional swap-letter typo, abbreviates
  words the student way (`vand`, `neg.`, `pt`, `stare f buna`, `sem`, `ed.`,
  `vol.`), randomizes capitalization or shouts the whole title in ALL CAPS,
  sometimes attaches an emoji, drops the description in ~12% of rows,
  stretches it to a long paragraph in ~8%, and perturbs the price ±20%.
- **Label noise:** on purpose, about **3% of non-spam rows carry the wrong
  category** (a seller who picked the wrong dropdown).
- **Spam:** 10% of rows. About one third of the spam is **disguised** — a
  normal-looking title in a legitimate category, with the scam/contact hint
  only in the description — and the rest is loud ALL-CAPS spam with absurd
  prices (1 leu or 50000–100000 lei). About 6% of normal listings contain a
  single spam-adjacent word (`urgent`, `promotie`, `rapid`, …) without being
  spam, so the classifier has to look at the whole context.
- **CSV columns:** `Title,Description,Category,Condition,Price,IsSpam,TemplateId`.
  `TemplateId` is the item-type id from the catalog (`tb-analiza-mate-y1`,
  `elec-laptop-thinkpad`, …) or the spam pattern (`spam-00` … `spam-23`) for every spam row, loud or disguised; it is
  the **last** column so the existing `ListingRow` column indexes 0–5 do not
  shift.

### Regenerate the dataset and retrain

From the repository root:

```
dotnet run --project ml/CampusMarket.ML.DatasetGenerator
dotnet run --project ml/CampusMarket.ML.Training
```

The first command rewrites `ml/data/listings.csv` (seed `2026`) and prints the
row count, the number of item types per category, the rows per `Category` and
`Condition`, the spam percentage, the min / avg / max price per `Category`,
and 10 sample rows. Two runs produce identical bytes; compare the printed
SHA256 hashes to check. The second command trains the four models with
seed `2026` and writes them to `ml/models/`. The `PredictionEnginePool`
registrations live in `src/CampusMarket.Api/Infrastructure/ML/`.

### Reproducibility

Everything in the pipeline is pinned so two runs produce the same bytes:

- **Seed `2026`** lives in `DatasetSplit.Seed` and in the generator (same
  constant in both). The `MLContext` is built with this seed.
- Every ML.NET trainer passes **`NumberOfThreads = 1`** in its Options object
  (`PriceTrainer`, `CategoryTrainer`, `SpamTrainer`). SDCA, FastTree and
  LightGBM only produce identical metrics across runs when they do not
  parallelize over threads.
- Beside each saved model, the trainer writes a **`<model-file>.json`
  sidecar** (`ModelMetadata.cs`): the model name, the chosen algorithm and
  target, UTC timestamp (ISO 8601), seed, split (70/15/15 grouped by
  `TemplateId`), SHA-256 of `ml/data/listings.csv`, row counts per part, the
  test metrics as numbers, and the git commit from `GITHUB_SHA` if set. Keys
  are sorted alphabetically and metrics are written with six decimals, so a
  `git diff` of two runs only highlights real changes.
- CI (`.github/workflows/ml.yml`, runs on `ml/**` or
  `tests/CampusMarket.ML.Tests/**` changes): sets up .NET 11, restores, then
  (1) regenerates `ml/data/listings.csv` with the generator and fails if
  `git diff --exit-code` reports a byte change; (2) trains the models;
  (3) runs `ml/scripts/check_metrics.py` on the new sidecars against the
  committed ones and fails if any R², accuracy or F1 dropped by more than
  0.02 absolute, or MAE grew by more than 5% relative; (4) runs
  `dotnet test tests/CampusMarket.ML.Tests` against the fresh models; and
  (5) uploads `ml/models/*.{zip,json}` as a build artifact. CI never
  commits, pushes or needs secrets.

Reproduce locally in three commands from the repository root:

```
dotnet run --project ml/CampusMarket.ML.DatasetGenerator
dotnet run --project ml/CampusMarket.ML.Training
dotnet test tests/CampusMarket.ML.Tests
```

Running the first two twice in a row produces identical bytes in
`ml/data/listings.csv` and identical `testMetrics` in every
`ml/models/*.json` (only the `trainedAt` timestamp changes).

### Price suggestion model (B3)

- Trainer: `PriceTrainer` in `ml/CampusMarket.ML.Training`, regression on the
  non-spam rows only. Features: `Category` and `Condition` one-hot encoded,
  `Title` and `Description` through `FeaturizeText` (the **Current** feature
  set), plus, in the **Text** feature set, four explicit features read from
  title + description by `PriceTextFeatures` (`OneHot(Brand)`, `StorageGb`,
  `CpuTier`, `IsNewOrSealed`; one file shared by the API and the trainer).
- **Model selection (price v2):** twelve candidates — two feature sets
  (Current, Text) × three algorithms (`FastTree`, `LightGbm`, `Sdca`) × two
  targets (`Price`, `log1p(Price)`) — are trained on the train part and
  scored on the **validation** part only; the winner is picked by MAE in lei,
  tie-broken by R². Each feature set's best candidate is retrained on
  train + validation and evaluated **once** on the test part; the better one
  is the saved model. The current winner is **LightGbm on `log1p(Price)` with
  the Text features** (validation MAE 171.06 lei against 179.48 for the best
  Current candidate, FastTree on `log1p(Price)`). The gain is modest: test
  MAE 267.44 against 268.53 lei, test R² 0.480 against 0.451, and the 5-fold
  CV R² is the same (0.449); it is clearer on validation and on the external
  set (MAE 159.74 against 174.27 lei). Dampening the
  heavy-tailed price distribution with `log1p` still wins on MAE and MAPE even
  when raw-target Sdca has a higher R². When the target is log-based, the
  saved pipeline appends an `Expression` transform that maps `Score` back
  to lei, so the API's `PriceSuggester` reads `Score` directly and does not
  need to know which target won.
- Test metrics on the 15% grouped hold-out (seed 2026, non-spam, unseen
  `TemplateId`s):

  | Metric | Value |
  |---|---|
  | R²   | **0.480** |
  | MAE  | 267.44 lei |
  | RMSE | 589.85 lei |
  | MAPE | 76.4% |

  5-fold grouped CV on train + validation: R² 0.449 ± 0.091,
  MAE 163.43 ± 45.00 lei, RMSE 383.61 ± 111.62 lei. The twelve-candidate table,
  the MAE per category and the "when not to trust the suggestion" notes are
  in [docs/ml/price.md](docs/ml/price.md).
- The saved model (`ml/models/price-regression.zip`) is loaded by the API through
  `PredictionEnginePool<PriceInput, PricePrediction>`; the `SuggestPrice` slice
  depends on `IPriceSuggester` (in `Common/Pricing/`) and never sees `Microsoft.ML`.
- Quality gate: the `CampusMarket.ML.Tests` project reloads the committed model
  on the shared grouped split and fails if R² on the test part drops below
  **0.40** (winner's test R² − 0.05, rounded down to two decimals — see
  `MinRSquared` and [docs/ml/price.md](docs/ml/price.md)), or if, for the
  same title, `Condition = New` is not priced higher than `Condition = Worn`.

#### Price feedback loop

Training metrics measure the model against a synthetic test split; the real
check is against sales people actually made. Every time a seller confirms a
sale (`POST /api/v1/listings/{id}/reservations/{reservationId}/confirm`),
`ConfirmSaleHandler` asks the same `IPriceSuggester` the `SuggestPrice`
slice uses what it would have suggested for that listing (title,
description, category, condition), and writes a `SaleRecord` in the same
`CommitAsync` as the sale: `ListingId`, `Category`, `Condition`, the
suggested price, the actual sold price (`Listing.Price.Amount`) and
`SoldAt`. If the suggester throws or returns nothing, the sale still goes
through — a warning is logged and no `SaleRecord` is written, so the
feedback loop never blocks the sale. Records live in the `SaleRecords`
table (migration `InitialPostgres`), with no FK to `Listings` on purpose so
analytics survives listing deletion.

`GET /api/v1/admin/ml/price-accuracy` (Admins only) reads the table and
returns `count`, overall MAE in lei and MAPE in %, the same metrics broken
down per `Category`, and the 10 newest records (`listingId`, `category`,
`condition`, `suggestedPrice`, `soldPrice`, `soldAt`). On an empty table
the response is `{ count: 0, mae: null, mape: null, perCategory: [],
lastRecords: [] }`. The query handler uses `AsNoTracking` reads through
`ISaleRecordRepository` and no `IUnitOfWork`.
`GET /api/v1/admin/ml/price-feedback` (Admins only) exports the same records as `feedback.csv` in the dataset format (`TemplateId = feedback`, label = sold price), for evaluating the saved price model on real sales (`ml/data/feedback.csv`, evaluation only).

### Category suggestion model (B4)

Model card (what it does, data, metrics, error analysis, limits): [docs/ml/category.md](docs/ml/category.md).

- Trainer: `CategoryTrainer` in `ml/CampusMarket.ML.Training`, multiclass
  classification with SDCA maximum entropy on the non-spam rows only. Features:
  `Title` and `Description` through `FeaturizeText`, concatenated. Label: `Category`.
- Metrics on the 15% hold-out (seed 2026, non-spam rows):

  | Metric | Value |
  |---|---|
  | Micro accuracy | **0.853** |
  | Macro accuracy | 0.856 |
  | Macro-F1 | 0.864 |
  | Log loss | 0.473 |

  The accuracy is no longer saturated: dataset v2 adds label noise, overlapping
  vocabulary across categories and seller-style noise, so the model has to work
  for every point.
- The saved model (`ml/models/category-classification.zip`) is loaded by the API
  through `PredictionEnginePool<CategoryInput, CategoryPrediction>`; the
  `SuggestCategory` slice depends on `ICategorySuggester` (in `Common/Categories/`).
  The confidence is the highest class probability, rounded to two decimals.
- There is no category for items like clothes, so the model always picks the
  closest of the five; it is only a suggestion and the seller can change it.
- Quality gate: the `CampusMarket.ML.Tests` project reloads the committed model
  on the same test part as training (`DatasetSplit`, grouped by `TemplateId`) and
  fails if the micro accuracy drops below 0.8, the macro-F1 below 0.8 or the
  calibration error (ECE) goes above 0.1, or if three listings written by hand
  (not in the CSV) get the wrong category.

### Similar listings model

Model card (what it does, how it is evaluated, metrics, limits): [docs/ml/similar.md](docs/ml/similar.md).

- Trainer: `SimilarTrainer` in `ml/CampusMarket.ML.Training`: every listing becomes a
  text vector (`FeaturizeText` on the title and the description, concatenated, unit
  length), and two listings are as similar as the cosine of their vectors. Non-spam
  rows only.
- Evaluation (`Evaluation/SimilarityEvaluation.cs`): precision@5, the share of the 5
  closest listings that have the same category, leaving out the listings of the same
  `TemplateId` (variations of the same item). Title only 0.597 and title + description
  0.672 on validation; the second is kept. Test: **0.668**, against 0.202 for 5
  listings picked at random.
- The saved model (`ml/models/similar-listings.zip`) is loaded by the API through
  `PredictionEnginePool<SimilarInput, SimilarVector>`; `GetSimilarListings` depends on
  `ISimilarListingsFinder` (in `Common/Similarity/`), which returns the similarity of
  every Active listing to the target; the handler keeps the five highest.
- Quality gate: `CampusMarket.ML.Tests` fails if precision@5 drops below 0.6 or is less
  than 0.3 above the random pick, or if three pairs written by hand are in the wrong
  order.

### Search by meaning model

Model card: [docs/ml/semantic-search.md](docs/ml/semantic-search.md). Pretrained (EmbeddingGemma-300m, not trained on our data), chosen among five multilingual models on the demo seed, then evaluated by `SemanticSearchEvaluationTests` on the demo seed (31 searches) and on 966 listings of `ml/data/listings.csv` (50 searches labelled by item type): Hit@3 0.70 / 0.73 and MRR@10 0.67 / 0.70, against 0.04 for the search by words alone. The test fails under Hit@3 0.62 / 0.68.

### Category from a photo model

Model card: [docs/ml/photo-category.md](docs/ml/photo-category.md). Pretrained (CLIP ViT-B/32, image part, 8-bit), zero-shot, chosen among seven variants of CLIP and SigLIP by accuracy, memory and speed, then evaluated by `PhotoCategoryEvaluationTests` on 116 photos with a free license (60 dev, 56 test, split by item): accuracy 0.85 dev / 0.98 test against 0.25 / 0.27 for the most frequent category. The minimum confidence (0.60) is chosen on dev; on test 98% of the photos get a suggestion and 98% of those are right. The test fails under 0.85 on test or 0.80 on dev.

### AI illustration (image API)

Model card: [docs/ml/ai-illustration.md](docs/ml/ai-illustration.md). Not trained: FLUX.1 [schnell] on Cloudflare Workers AI, chosen against the anonymous Pollinations API and Hugging Face Inference Providers by quality on 10 demo listings, time, free limits, image license and whether a card is needed. The English prompt comes from a small LLM, or from a word list when it fails, checked by unit tests on real Romanian titles.

### Spam detection model (B5)

Model card (what it does, data, metrics, error analysis, limits): [docs/ml/spam.md](docs/ml/spam.md).

- In the API, `SpamDetector` also applies a few clear rules (`Infrastructure/ML/SpamRules.cs`): a link, a Romanian phone number, an `@handle`, asking to talk on WhatsApp / Telegram, money bait (`bani usor`, `castiga`, `profit garantat`) or pay-in-advance phrases, or `!!!` make a listing spam even when the model misses it (the model was trained on generated data and misses short real-world spam). The text is compared without diacritics; email addresses are ignored. Such a listing is reported with probability 0.9 and shows in the Admin's reported listings, like the ones the model catches.

- Trainer: `SpamTrainer` in `ml/CampusMarket.ML.Training`, binary classification
  with SDCA logistic regression on all rows. Features: `Title` and `Description`
  through `FeaturizeText`, and `Price` split into bins (spam often has absurd prices,
  1 leu or tens of thousands). Label: `IsSpam`.
- Metrics on the 15% hold-out (seed 2026, all rows):

  | Metric | Value |
  |---|---|
  | Accuracy | **1.000** |
  | AUC | 1.000 |
  | F1 score | 1.000 |

  Dataset v2 keeps spam distinctive enough (link-in-bio, WhatsApp, "castiga
  500 lei") that the classifier still separates it cleanly from normal listings,
  even with a third of spam disguised and a few normal listings carrying a
  single spam-adjacent word.
- The saved model (`ml/models/spam-detection.zip`) is loaded by the API through
  `PredictionEnginePool<SpamInput, SpamPrediction>`; `PublishListing` depends on
  `ISpamDetector` (in `Common/Moderation/`) and adds an automatic report when the
  model says spam (see [Moderation](#moderation)).
- Quality gate: the `CampusMarket.ML.Tests` project reloads the committed model
  on the same test part as training (`DatasetSplit`) and fails if the AUC drops
  below 0.95, the F1 score below 0.9 or the PR-AUC below 0.95, or if four listings
  written by hand (two spam, two normal) are classified wrongly.

### Decision thresholds (chosen on validation)

The two classifiers need a decision threshold in the API: the minimum confidence under
which no category is suggested, and the probability from which a listing counts as spam.
Both are chosen by the training program on the **validation** part (never on test) by
`ml/CampusMarket.ML.Pipelines/ThresholdSelection.cs`, printed as a table, saved under `"settings"` in the
model's `.json` file, and configured in `src/CampusMarket.Api/appsettings.json`:

```json
"Ml": {
  "Category": { "MinConfidence": 0.6 },
  "Spam": { "Threshold": 0.35 }
}
```

- **`Ml:Category:MinConfidence` = 0.60:** the smallest threshold (0.30 to 0.95, step 0.05)
  at which the suggestions still shown are right at least 90% of the time. On validation,
  0.55 gives 89.2% and 0.60 gives 90.3% with 85.1% of the listings getting a suggestion;
  0.70, the value used before, would hide 8 more points of suggestions for 2 points of
  accuracy. On test, at 0.60: 85.6% of the listings get a suggestion, right 91.1% of the time.
- **`Ml:Spam:Threshold` = 0.35:** the threshold with the best F1, the balance between spam
  let through and good listings flagged. On validation every threshold from 0.25 to 0.50
  has the best F1, 0.959 (below 0.25 good listings start to be flagged, above 0.50 more spam
  is missed), so the middle of that range is kept, as far as possible from both edges. On
  test, at 0.35: precision 1.000, recall 0.747, F1 0.855.
- **`Ml:Duplicates:Threshold` = 0.88** (`DuplicateListingOptions`, between 0 and 1, the API
  refuses to start otherwise; environment variable `Ml__Duplicates__Threshold`): the cosine
  similarity from which a listing of the same seller counts as a duplicate of the draft (see
  [Duplicate listings](#duplicate-listings)). Not trained: measured with the search model on
  synthetic reposts; the closest pair of different products is at 0.869.
- `SuggestCategoryHandler` and `SpamDetector` read them through `IActiveModels`: the
  thresholds of the active [model version](#model-versions) when it has its own, otherwise
  these settings (`CategorySuggestionOptions`, `SpamDetectionOptions`, always the case for the
  `BuiltIn` versions); the API refuses to start with a value outside 0–1. After retraining, copy the two "API setting" lines printed by the
  training program to `appsettings.json`: a test in `CampusMarket.ML.Tests` fails when
  the settings and the models' `.json` files disagree.

### Explainability (which words matter)

Both classifiers are linear, so every feature has a weight: the bigger it is, the more the
feature pushes the prediction towards a class. `Evaluation/FeatureWeights.cs` reads the
weights from the trained models (`MaximumEntropyModelParameters` for the category, one row
per class; `LinearBinaryModelParameters` for spam) and the feature names from the
`FeaturizeText` slot names, and the training program prints the 10 strongest **words** (and
pairs of words) for each category and for both sides of the spam model. The groups of three
letters that `FeaturizeText` also produces are left out: they are not readable. Every text
vector is normalised, so the weights of different words can be compared. Last run
(T = title, D = description):

| Category | Strongest words |
|---|---|
| Electronics | canon, sony, 1tb, mouse, asus, laser, wacom, casio, bac, watch (all T) |
| LabEquipment | breadboard, buc, medicina, kit, letcon, sursa, stetoscop, sonda, balanta, pipeta (all T) |
| Notes | fise, notite, rezumat, fsie, fsie securitate, scrise, si, mana, bd, scrise de (all T) |
| Other | ski, haltere, abonament, philips, microunde, sah, raft, copii (T), toate (D), set (T) |
| Textbook | - (T), carte, editia, manual (T), contine (D), vol., culegere (T), cu rezumat, ✨, explicatii (D) |

| Towards spam | Weight | Towards a normal listing | Weight |
|---|---|---|---|
| pe (D) | 7.65 | cu (D) | -3.33 |
| telegram (D) | 2.82 | fara (D) | -2.28 |
| link / link in (D) | 2.80 | perfect (D) | -1.44 |
| suna (D) | 2.79 | include (D) | -0.90 |
| pe telegram (D) | 2.56 | vine (D) | -0.89 |
| doar (D) | 2.08 | perfect pentru (D) | -0.87 |
| livrare (D) | 1.75 | zgarieturi (D) | -0.65 |
| scrie-mi (D) | 1.57 | vand (D) | -0.58 |

The price bins have a weight of -0.55 (one feature for the whole price).

What the tables show:
- Most words are the expected ones: brands for electronics, lab instruments, "fise / notite /
  rezumat" for notes, "carte / editia / manual" for textbooks. The category model decides
  almost only from the **title**.
- Some are **artefacts of the generated data**, not meaning: "-" is the strongest Textbook
  word because 32% of the generated textbook titles are "Title - Author" ("Retele de
  calculatoare - Andrew Tanenbaum") against under 1% in the other categories; an emoji ("✨")
  and "si" also make the lists, and typos like "fsie" got their own weight. A real listing written differently can
  miss these cues, which is part of why the external set scores lower than the test part.
- Spam is recognised from **moving the talk elsewhere and urgency**: "pe telegram", "link
  in", "suna", "scrie-mi", "doar", "livrare". The strongest single word is the plain "pe",
  because it is part of "pe telegram / pe WhatsApp". Normal listings describe the object
  ("cu", "fara zgarieturi", "perfect pentru", "include"). Spam with a normal description and
  no contact request, like the subtle rows of the external set, has none of these words,
  which explains the recall of 0.5 there.

### Classification report (category and spam)

`ml/CampusMarket.ML.Pipelines/ClassificationReport.cs` evaluates the two
classifiers on the test part and the training program prints it after each model.
It works only on (true label, predicted label, probability) rows, so it can be
reused on any data set:

- **Category:** confusion matrix (rows = true, columns = predicted), precision,
  recall and F1 per class, and **macro-F1**: the plain mean of the five F1 values,
  so a small category (Notes) counts as much as a big one (Other).
- **Spam:** TP / FP / TN / FN at the model's threshold (0.5), precision, recall,
  F1 and **PR-AUC** (average precision). Spam is 10% of the data set and only
  18 of the 711 test rows, so accuracy would look good even for a model that never
  says spam; PR-AUC does not.
- **Calibration:** the probabilities are cut into 10 equal bins and, for each bin,
  the mean predicted probability is compared with how often it was really true
  (for the category: how often the chosen class was right; for spam: how many
  rows were really spam). **ECE** is the gap between the two, weighted by the
  number of rows in each bin: 0 means "when it says 90%, it is right 90% of the
  time".

`macroF1` and `ece` (category) and `prAuc` and `ece` (spam) are also written in the
`testMetrics` of the models' `.json` files. Last run (seed 2026, test part):

| true \ predicted | Electronics | LabEquipment | Notes | Other | Textbook |
|---|---|---|---|---|---|
| Electronics | **132** | 1 | 0 | 20 | 2 |
| LabEquipment | 3 | **98** | 2 | 27 | 1 |
| Notes | 0 | 0 | **58** | 1 | 5 |
| Other | 19 | 8 | 1 | **167** | 0 |
| Textbook | 3 | 2 | 1 | 6 | **136** |

| Class | Support | Precision | Recall | F1 |
|---|---|---|---|---|
| Electronics | 155 | 0.841 | 0.852 | 0.846 |
| LabEquipment | 131 | 0.899 | 0.748 | 0.817 |
| Notes | 64 | 0.935 | 0.906 | 0.921 |
| Other | 195 | 0.756 | 0.856 | 0.803 |
| Textbook | 148 | 0.944 | 0.919 | 0.932 |
| **Macro-F1** | | | | **0.864** |

Most mistakes go to and from `Other`: lab equipment and electronics described in
general words end up there (27 and 20 rows), which is also why `LabEquipment` has
the lowest recall. The category model is well calibrated (ECE **0.036**): in the
0.9–1.0 bin (380 rows) it says 0.968 on average and is right 95.5% of the time;
below 0.6 it is right only about half of the time, which is where a minimum
confidence makes sense.

Spam on the test part: TP 18, FP 0, TN 693, FN 0, precision, recall, F1 and PR-AUC
all **1.000**, ECE **0.007**. The test part is saturated because the generated
spam is easy to spot; the external set (above) is where spam is missed.

---