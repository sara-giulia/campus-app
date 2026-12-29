# Load tests (k6 in Docker, API in Development on PostgreSQL)

Critical endpoints: search listings, login and publish a listing. Scripts in `load-tests/`, one scenario per script:

| Script | What one iteration does |
|---|---|
| `search.js` | `GET /api/v1/listings?page=1&pageSize=20`, always the same URL, so it is served from the output cache (30 s) after the first request |
| `search-filtered.js` | `GET /api/v1/listings?search=...` with a category, price range, sort and page that change every time, plus a unique `nocache` value so the output cache never answers: the full search (words + meaning) runs every time |
| `browse-filtered.js` | `GET /api/v1/listings` without a search text: a category, price range, sort and page (1 to 5) that change every time, plus a unique `nocache` value, so every request filters, sorts, counts and pages the listings |
| `login.js` | `POST /api/v1/auth/login` for one test member registered in `setup()` (2FA is off for a new member, so the response has the tokens) |
| `publish-listing.js` | `POST /api/v1/listings` (draft) → `POST /api/v1/listings/{id}/photos` (12 KB JPEG, `frontend/e2e/fixtures/listing-photo.jpg`) → `POST /api/v1/listings/{id}/publish`, for one seller registered and logged in in `setup()` |
| `price-suggestion.js` | unchanged, from the earlier run |

`load-tests/lib/campus.js` has what the scripts share: registering the test member, the login, the seeding of the published listings for search (`ensurePublishedListings`, 200 by default, `-e SEED_LISTINGS=...`; only the missing ones are created) and the summary. Each run prints one short summary and writes `load-tests/results/<scenario>.json` (all k6 metrics). The load requests are tagged `phase:load`, so the setup requests (register, login, seeding) are never counted in the thresholds or in the table.

## Results (7 December 2026)

| Scenario | VUs | Duration | Requests | RPS | p50 | p95 | p99 | Errors | Thresholds |
|---|---|---|---|---|---|---|---|---|---|
| Search, cached page (`search.js`) | 20 | 30 s | 62 282 | 2 076 | 8.8 ms | 15.1 ms | 18.9 ms | 0.00% | 3/3 passed |
| Search with filters, no cache (`search-filtered.js`) | 20 | 30 s | 12 686 | 423 | 42.8 ms | 63.8 ms | 80.5 ms | 0.00% | 3/3 passed |
| Login (`login.js`) | 20 | 30 s | 3 414 | 114 | 172.8 ms | 216.7 ms | 241.2 ms | 0.00% | 3/3 passed |
| Publish listing (`publish-listing.js`), all steps | 10 | 30 s | 5 931 (1 977 published listings) | 198 (66 listings/s) | see below | see below | see below | 0.00% | 5/5 passed |
| ↳ create draft | | | | | 26.2 ms | 42.8 ms | 59.5 ms | | p95 < 300 ms passed |
| ↳ add photo | | | | | 91.4 ms | 115.9 ms | 142.9 ms | | p95 < 800 ms passed |
| ↳ publish | | | | | 27.1 ms | 43.2 ms | 59.7 ms | | p95 < 500 ms passed |

RPS = load requests / 30 s. No threshold failed; the API log of the run has no `fail:` line.

Highest single times: 48.8 ms (cached search), 2 307 ms (filtered search), 312.8 ms (login), 202.9 ms (photo).

### Login before and after the lookup by email (27 December 2026)

`login.js` with 5 007 members in the test database (5 000 of them seeded for this test), 20 VUs, 30 s, same machine and same API settings for both runs. Before: `LoginHandler` loaded every member (`GetAllAsync`). After: it looks up the one member by email in the database (`GetByEmailAsync`).

| Login, 5 007 members | p50 | p95 | p99 | Max | Requests/s | Errors |
|---|---|---|---|---|---|---|
| Before | 295.7 ms | 538.6 ms | 720.1 ms | 1 084.8 ms | 61.4 | 0.00% |
| After | 198.0 ms | 280.8 ms | 344.7 ms | 458.5 ms | 96.8 | 0.00% |
| Change | -33% | -48% | -52% | -58% | +58% | |

One run each. The after run started with 5 008 members, one more than the before run. These numbers are not in `load-tests/results/login.json`, which keeps the run of 7 December.

### Listings search before and after filtering in SQL (28 and 29 December 2026)

`browse-filtered.js` (no search text) and `search-filtered.js` (with a search text), 20 VUs, 30 s, 5 009 members, with 200 and with 5 000 published listings; same machine, API settings and database dumps for both runs.

- Before (28 December): `GetListingsHandler` loaded every listing and every member on each request, then filtered, sorted and paged in memory.
- After (29 December): the filters, the sorting (promoted listings first), the paging and the total count run in PostgreSQL, so a request without a search text reads only the listings of its page. With a search text, the filters run in PostgreSQL, but the ranking (words, then meaning) stays in memory on the listings that pass the filters, and so do the sort, the count and the paging that follow it.

| Scenario | Listings | Run | p50 | p95 | p99 | Max | Requests/s | Errors | Thresholds |
|---|---|---|---|---|---|---|---|---|---|
| `browse-filtered.js` | 200 | Before | 157.0 ms | 237.1 ms | 295.2 ms | 441.0 ms | 120.7 | 0.00% | 3/3 passed |
| | | After | 32.1 ms | 48.0 ms | 59.0 ms | 233.6 ms | 590.2 | 0.00% | 3/3 passed |
| | | Change | -80% | -80% | -80% | -47% | +389% | | |
| `search-filtered.js` | 200 | Before | 167.7 ms | 227.5 ms | 272.3 ms | 484.9 ms | 116.4 | 0.00% | 3/3 passed |
| | | After | 35.6 ms | 49.2 ms | 58.2 ms | 81.2 ms | 538.2 | 0.00% | 3/3 passed |
| | | Change | -79% | -78% | -79% | -83% | +362% | | |
| `browse-filtered.js` | 5 000 | Before | 566.4 ms | 780.0 ms | 909.1 ms | 1 232.7 ms | 34.7 | 0.00% | **1/3 passed** (p95 and rate failed) |
| | | After | 42.2 ms | 61.0 ms | 77.7 ms | 188.8 ms | 452.3 | 0.00% | 3/3 passed |
| | | Change | -93% | -92% | -91% | -85% | +1 203% | | |
| `search-filtered.js` | 5 000 | Before | 559.6 ms | 755.4 ms | 820.4 ms | 898.0 ms | 35.0 | 0.00% | **1/3 passed** (p95 and rate failed) |
| | | After | 123.9 ms | 215.4 ms | 248.1 ms | 383.3 ms | 153.7 | 0.00% | 3/3 passed |
| | | Change | -78% | -71% | -70% | -57% | +339% | | |

With 25 times more listings, the p95 without a search text goes only from 48 ms to 61 ms; with a search text it goes from 49 ms to 215 ms, because the ranking still reads every listing that passes the filters.

One run each. The before numbers with 200 listings are not comparable with the 7 December run above (423 req/s): that database had about 4 members, and the old handler loaded all of them on every request. These numbers are not in `load-tests/results/`, which keeps the runs of 7 December.

### Thresholds and why these values

Every script has the same three kinds of thresholds: error rate `http_req_failed < 1%`, a p95 latency and a minimum `http_reqs` rate. They are budgets for what a student notices, for a campus app (hundreds of users, not thousands at the same second), not limits copied from the measured numbers, so they still pass on a slower laptop or CI runner but catch a real regression (a missing index, an N+1, a rate limit left at 5).

| Scenario | p95 | Minimum rate | Why |
|---|---|---|---|
| Search, cached | < 100 ms | > 500 req/s | Served from memory; anything near 100 ms means the cache stopped working. |
| Search with filters | < 500 ms | > 50 req/s | The page a student types into; under half a second still feels instant. It runs the word search, the meaning search (ONNX embedding of the query, cached per text) and a sort. |
| Browse with filters | < 500 ms | > 50 req/s | Same page and same budget as the search with filters, without the word and meaning search. |
| Login | < 800 ms | > 20 req/s | The password check is PBKDF2 (ASP.NET Core Identity hasher), slow on purpose; a login once in a while may take most of a second. 20 logins/s is far above the real peak (the start of a semester). |
| Publish: create / photo / publish | < 300 / 800 / 500 ms | > 15 req/s (5 listings/s) | Create and publish are a few rows; the photo is decoded, resized, turned to WebP with a thumbnail and saved, so it gets the largest budget. |

The `http_reqs` rate threshold is computed by k6 over the whole run, setup included, so it is a lower bound; the RPS in the table is over the 30 s of load only.

### Conclusions

- Every scenario passed every threshold with a lot of room: the worst p95 is login at 217 ms (budget 800 ms), and nothing returned an error at 20 VUs.
- Login is the slowest endpoint and that is by design: about 114 logins/s with p95 217 ms, almost all of it the PBKDF2 hash. **Fixed (27 December 2026):** in this run `LoginHandler` also loaded every member (`GetAllAsync`) to find one email, which cost nothing with 4 members but grew with the number of members. Members are now looked up by email in the database (`GetByEmailAsync`); with 5 007 members the login p95 went from 539 ms to 281 ms (see the before/after table above).
- Search without the cache does ~423 req/s at p95 64 ms on 200 published listings. **Fixed (28 December 2026):** in this run `GetListingsHandler` filtered, sorted and paged in memory, so the cost grew with the size of the catalog, and 200 listings is a small campus catalog. This work now runs in PostgreSQL, except the ranking of a search text; with 5 000 listings the p95 went from 780 ms to 61 ms without a search text and from 755 ms to 215 ms with one (see the before/after table above). Ranking the text in SQL too (a stored folded title, which needs a migration) is the next step, only if it is needed: at 5 000 listings the search is well inside its 500 ms budget. The single 2.3 s request is most likely the first search, before the embedding model and the connection pool were warm (only one request out of 12 686; p99 is 80 ms).
- The cached home page list does ~2 076 req/s. The earlier run (below) measured 5 204 req/s for the same request, but k6 ran natively then; now it runs in a container and goes through Docker Desktop's network to the host, which most likely explains the difference (the cached response never touches the database), so the two numbers should not be compared.
- Publishing is fast: 66 complete listings/s (create + photo + publish) with 10 sellers at once. The photo step is the most expensive (p95 116 ms, image processing) and still far below its budget.
- Limits of this run: k6 and the API ran on the same machine (16 logical CPUs) and competed for CPU; all logins are for one member and all listings from one seller; the rate limits were raised for the run (in production one IP gets 5 logins per minute, so a real user never sends this load to `/auth/login`). Development logs every SQL command; the API output went to a file, not to a console.

## How to run everything locally

Needs Docker and the .NET SDK. No k6 install: k6 runs from the pinned image `grafana/k6:2.4.0` (`sha256:d41bb79cd8de5a7ad619b53570e3712633e8bff0937010a5c6c57a4747e7a276`). The commands are for Git Bash from the repository root.

1. Start only the database from `docker-compose.yml` (PostgreSQL 17 with pgvector, port 5433):

   ```bash
   docker compose up -d db
   ```

2. Start the API in Release, Development environment, with the limits raised only for this run. The connection string points at a separate database, `campusmarket_loadtest`, on the same PostgreSQL (the API creates it and runs the migrations at start), so the tests never add members and listings to your `campusmarket` dev database. `Storage__PhotosPath` keeps the uploaded test photos out of `src/` (about 40 MB for one publish run). `0.0.0.0` lets the k6 container reach the API.

   ```bash
   ASPNETCORE_ENVIRONMENT=Development \
   ASPNETCORE_URLS=http://0.0.0.0:5112 \
   ConnectionStrings__CampusMarket='Host=localhost;Port=5433;Database=campusmarket_loadtest;Username=campusmarket;Password=campusmarket' \
   RateLimiting__LoginPermitLimit=100000 \
   RateLimiting__RegisterPermitLimit=1000 \
   Storage__PhotosPath="$TEMP/campusmarket-loadtest-photos" \
   dotnet run -c Release --no-launch-profile --project src/CampusMarket.Api > api-loadtest.log 2>&1
   ```

   For the search by meaning, run `ml/scripts/download-search-model.sh` once before (see README); without it the filtered search uses the words only and is faster.

3. In a second terminal, run the scripts one by one (search first: it seeds the 200 published listings):

   ```bash
   for s in search search-filtered browse-filtered login publish-listing; do
     MSYS_NO_PATHCONV=1 docker run --rm -u 0 -v "$(pwd -W):/work" -w /work \
       -e BASE_URL=http://host.docker.internal:5112 \
       grafana/k6:2.4.0 run --quiet load-tests/$s.js
   done
   ```

   On Linux or macOS use `-v "$(pwd):/work"` and drop `MSYS_NO_PATHCONV=1`; on Linux add `--add-host=host.docker.internal:host-gateway`. The repository is mounted so k6 can read the photo in `frontend/e2e` and write `load-tests/results/`. A threshold that fails makes k6 exit with code 99.

   To run only one script, put its name in the loop, for example `for s in browse-filtered; do`. `browse-filtered.js` and `search-filtered.js` need only the 200 seeded listings; for a much larger catalog seed the database with SQL first, because creating thousands of listings in `setup()` takes longer than k6's 60 s setup limit.

   `price-suggestion.js` also needs a token: `-e TOKEN=<token from POST /api/v1/auth/login>`.

4. Stop: Ctrl+C in the API terminal, then `docker compose stop db`. The `campusmarket_loadtest` database stays in the `campusmarket-pg` volume; to remove only it: `docker compose exec db dropdb -U campusmarket campusmarket_loadtest` (while `db` is running). Do not use `docker compose down -v`, which deletes the dev database too.

## Earlier run (SQLite, k6 installed locally) — kept for reference

Not comparable with the numbers above: different database, k6 not in Docker, and the search request was the cached one.

The API was run locally with `dotnet run -c Release --project src/CampusMarket.Api` (Development environment, SQLite), not in Docker; Sara agreed. k6 v2.4.0, scripts in `load-tests/`. The token for the price suggestion comes from `POST /api/v1/auth/login` for a test account and is passed with `-e TOKEN=...`.

| Scenario | Requests/s | Avg time | p95 | Errors |
|---|---|---|---|---|
| Search (`GET /api/v1/listings?page=1&pageSize=20`) | 5204 | 3.76 ms | 9.80 ms | 0.00% |
| Price suggestion (`POST /api/v1/listings/price-suggestion`) | 33391 | 0.53 ms | 1.16 ms | 0.00% |

Conclusions: the price suggestion is faster than search. `SuggestPriceHandler` uses only `IPriceSuggester` and never touches the database, and the model is kept in a `PredictionEnginePool` registered once (`AddCampusMarketMl`), so a prediction takes under a millisecond; every search runs an EF Core query on SQLite (and, in Development, logs it to the console). The highest price suggestion time (790 ms) is most likely the first prediction, before the pool was warm. The local database had few published listings, so search responses were small; with more data, search would be slower, while the price suggestion would stay the same.
