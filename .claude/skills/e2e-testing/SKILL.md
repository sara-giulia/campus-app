---
name: e2e-testing
description: Generates Playwright end-to-end tests for the CampusMarket web frontend, in frontend/e2e, that drive Chromium through the real pages against the real API on PostgreSQL, with Mailpit receiving the emails (2FA codes). Use when adding or changing an e2e test or a user flow of the frontend (register, login, two-factor, publishing a listing, search), or when a flow has no e2e test yet.
---

# E2E testing skill for CampusMarket

> **Status: v2.** Checked against `frontend/playwright.config.ts`, `frontend/e2e/support/`, `.github/workflows/e2e.yml` and `src/CampusMarket.Api/CampusMarket.Api.csproj` (branch `feature/playwright-e2e`).

## Goal
Generate Playwright tests that check what a user sees and does in the browser, from the first click to the result on the page, against the real API and the real database. The infrastructure (config, helpers, CI) already exists: a run of this skill adds tests, never changes production code.

## Project facts (read the real files, do not guess)
- Playwright `@playwright/test` **1.65.1** (pinned in `frontend/package.json`), **Chromium only**. Config: `frontend/playwright.config.ts`, `testDir: ./e2e`. Scripts: `npm run e2e`, `npm run e2e:ui` (from `frontend/`).
- Addresses come from `frontend/e2e/support/env.ts`: `BASE_URL` (`E2E_BASE_URL`, default `http://localhost:5173`), `API_URL` (`E2E_API_URL`, default `http://localhost:5112`), `MAILPIT_URL` (`E2E_MAILPIT_URL`, default `http://localhost:8025`), `STUDENT_STORAGE_STATE` (`playwright/.auth/student.json`, git-ignored). Never write an address in a test; import it from `env.ts`.
- Projects: `setup` (files `*.setup.ts`) runs first; `chromium` (every other file) depends on it and starts with `storageState: STUDENT_STORAGE_STATE`, so every page opens already logged in as the Student created by the setup.
- `retries: 0` everywhere, `workers: 1` in CI, `fullyParallel: false`. `trace: 'retain-on-failure'`, `screenshot: 'only-on-failure'`. Locally the config starts `npm run dev` when nothing answers on 5173; in CI the workflow serves the production build with `vite preview` on 5173.
- Frontend: React + React Router; the default language is **Romanian** (`src/i18n/store.ts`, key `campusmarket.language` in localStorage). Every visible text is a key of `src/i18n/ro.ts` (`export const ro`). The tokens are in localStorage under `campusmarket.tokens` (`src/api/tokens.ts`); the client refreshes them by itself.
- Routes: `/register`, `/login`, `/listings/new` (logged in), `/my/listings` (logged in), `/listings` (browse and search, `?search=`), `/listings/:id`.
- API: every endpoint is under `/api/v1`. Register `POST /auth/register` → 201, **no tokens and no email confirmation** (the page shows "Contul a fost creat" and a link to `/login`). Login `POST /auth/login` → tokens, or `{ requiresTwoFactor: true, challengeId }` for an Admin or a Student with 2FA on. 2FA opt-in: `PUT /members/me/two-factor { enabled, currentPassword }` with the bearer token.
- A new Student has **2FA off**. The seeded Admin (`admin@campusmarket.ro`, Development only) **always** has 2FA.
- Validation: name 2–100 characters, email with one `@` (any domain), password at least 8 characters and equal to the confirmation; listing title (max 100), category, condition and price are required, description and photos are optional (JPEG/PNG/WebP, max 5, max 10 MB).
- Enum values used by the selects (`value` attribute, never the visible text): `Category` Textbook, Notes, Electronics, LabEquipment, Other; `Condition` New, Good, Worn.
- The photo model `ml/models/photo-category/vision_model_int8.onnx` (git-ignored) is needed to **build** the API: `CampusMarket.Api.csproj` names it by its exact path, so without it `dotnet build`/`dotnet run` fails with `MSB3030: Could not copy … vision_model_int8.onnx`. Download it once with `bash ml/scripts/download-photo-model.sh` (pinned revision, SHA-256 checked); CI does it in `e2e.yml` before "Build the API", as `build.yml` does.
- The ONNX features are turned off when the e2e tests run (`SemanticSearch__Enabled=false`, `Ml__PhotoCategory__Enabled=false`, in CI and in the local command below), so the model file is only there for the build: search by words only (no "Găsit după sens" badge), no duplicate-listing dialog (the check answers `checked: false` and the page publishes at once), no category suggestion from a photo (the form just shows none). Photos are stored on the local disk (no S3 credentials). The price suggestion runs automatically after category and condition are chosen; it never blocks the form.
- Rate limits (per IP address, and every test runs from the same one): policy `login`, **5 per minute, not configurable**, shared by `/auth/login`, `/auth/login/verify-code`, `/auth/login/resend-code` and `/auth/forgot-password`. Policy `register`: 5 per minute by default, raised with `RateLimiting__RegisterPermitLimit` (50 in CI and in the local commands below).
- The 2FA code is **never** in the logs (the logging sender drops the body) and **never** in the database (only its SHA-256 hash). The only place to read it is Mailpit, through `frontend/e2e/support/mailpit.ts`.

## Folder layout
```
frontend/
  playwright.config.ts                 # exists, do not change without a reason in this skill
  tsconfig.e2e.json                    # exists: type-checks playwright.config.ts and e2e/ (part of npm run build)
  e2e/
    support/
      env.ts                           # exists: BASE_URL, API_URL, MAILPIT_URL, STUDENT_STORAGE_STATE
      mailpit.ts                       # exists: getLatestTwoFactorCode, deleteMessagesTo, deleteAllMessages
      testData.ts                      # exists: uniqueEmail, uniqueName, uniqueTitle, uniqueToken, TEST_PASSWORD
      api.ts                           # exists: registerMember, loginThroughApi, studentAccessToken, createPublishedListing, TOKENS_STORAGE_KEY
      admin.ts                         # exists: ADMIN_EMAIL / ADMIN_PASSWORD of the seeded Admin (E2E_ADMIN_EMAIL / E2E_ADMIN_PASSWORD)
    fixtures/                          # files used by the tests (a small JPEG copied from ml/data/photos)
    auth.setup.ts                      # the setup project: one Student, one API login, storageState saved
    <flow>.spec.ts                     # one file per user flow: register, login, two-factor, create-listing, search
```
- One spec file per flow, named after the flow in kebab case. Helpers go in `e2e/support/`, never in a spec file and never in `src/`.
- Relative imports keep the `.ts` extension (`import { uniqueEmail } from './support/testData.ts'`), as the existing helpers do (`module: nodenext`).
- Texts: `import { ro } from '../src/i18n/ro.ts'`, then `ro['listingForm.title']`. Use only keys without `{placeholder}`; for a text with a placeholder, match its fixed part with a `RegExp`.

## Naming
- File: `<flow>.spec.ts` (`register.spec.ts`, `create-listing.spec.ts`).
- One `test.describe('<Flow>')` per file, the flow name in plain words (`test.describe('Register')`).
- Test title: `Given_<state>_When_<action>_Then_<expected>`, like the unit and integration tests.
  Example: `Given_NewStudent_When_RegisteringThroughTheForm_Then_SeesTheAccountCreatedScreen`
- Step names (`test.step`) are optional; when used, they are short sentences (`'fill in the listing form'`).

## Login (storageState)
- The **setup project** (`e2e/auth.setup.ts`) is the only place that creates the shared Student: register it through the API with `uniqueEmail()`/`uniqueName()`/`TEST_PASSWORD`, log in **once** through the API, write `{ token, expiresAt, refreshToken }` to localStorage `campusmarket.tokens` for `BASE_URL` and save `page.context().storageState({ path: STUDENT_STORAGE_STATE })`. One login permit per run.
- Every test in the `chromium` project is already logged in. It never opens `/login` and never calls `/auth/login`.
- **Only** `login.spec.ts` and `two-factor.spec.ts` go through the login page. They start logged out: `test.use({ storageState: { cookies: [], origins: [] } })` at the top of the file.
- `register.spec.ts` also starts logged out (same `test.use`): the register page sends a logged-in user to `/`. It does not log in, so it costs no `login` permit.
- A test that creates data through the API as the shared Student (for example a published listing to search for) takes the access token with `studentAccessToken()` from `e2e/support/api.ts`. It reads `campusmarket.tokens` from the saved `STUDENT_STORAGE_STATE`, so it costs no `login` permit. Never log the Student in again for that.
- A test that needs a fresh member (for example one whose listings must not collide with other tests) registers it through the API (register permits are raised) and, if it must be logged in, sets its tokens through the API login, counted against the same 5-per-minute budget below.

## Rate-limit rules
- Count the `login` permits of the whole run: the setup (1), every UI login, every verify-code (1 each), every resend-code, every API login. The total must stay **at most 5**, so a full run never sees a 429, whatever the order. Write the count in a comment at the top of `login.spec.ts`.
- Never test the 429 of login in e2e (the integration tests do it). Never raise or disable the login limit, never change `src/` or the API configuration for it.
- Never retry a login in a loop and never add `retries` to the config to hide a 429.
- The window is fixed (one minute): a run that uses the whole budget and finishes in under a minute makes the next run fail with 429 if it starts in the same window. Between **consecutive local runs** (for example the three runs of "Check after generating") pause about one minute, only in how the runs are started (`sleep 65` between the commands), never in the tests or in the config.

## Two-factor (Mailpit)
- The API must send email through SMTP to Mailpit (`Email__Host`, `Email__Port=1025`, `Email__UseSsl=false`); the commands are in "Run locally". Without Mailpit the 2FA test fails with the helper's message "Mailpit is not reachable…": that is the expected failure, do not skip it silently.
- Flow: register a Student through the API, turn 2FA on through `PUT /api/v1/members/me/two-factor` (API login for the token, counted in the budget), call `deleteMessagesTo(email)`, then log in through the page; when the code field is visible call `getLatestTwoFactorCode(email)` and type the code.
- Prefer `deleteMessagesTo(email)` before the login over `since`: the clocks of Mailpit (Docker) and of the test machine may differ by a second.
- The code is only typed into the page. Never `console.log` it, never put it in a step name, an attachment or a file.
- Use the Admin seed only if a test is really about the Admin; it costs the same permits and its address is shared by every run.
- The Admin flow: import `ADMIN_EMAIL` and `ADMIN_PASSWORD` from `e2e/support/admin.ts` (defaults are the Development seed of `appsettings.Development.json`, overridden with `E2E_ADMIN_EMAIL` / `E2E_ADMIN_PASSWORD`; never write them in a spec). The Admin always has 2FA, so no API login is needed before: `deleteMessagesTo(ADMIN_EMAIL)`, open an Admin page (for example `/admin/moderation`, which sends you to `/login`), log in through the page, type the code from `getLatestTwoFactorCode(ADMIN_EMAIL)`, then assert the Admin page. 2 permits (login + verify-code).

## Selectors
1. `page.getByRole(role, { name: ro['…'], exact: true })` first, then `page.getByLabel(ro['…'], { exact: true })` for fields. `exact: true` always: several Romanian texts contain each other ("Parolă" / "Confirmă parola").
2. The same text can be a link and a button ("Intră în cont" is the header link and the submit button of the login form; "Caută" is the search field and its button): the role decides which one.
3. Selects: `page.getByLabel(ro['listingForm.category'], { exact: true }).selectOption('Electronics')`, always **by value** (the enum value), never by the visible label: the labels change with the language and with the admin's display names.
4. Photos: `page.locator('input[type="file"]').setInputFiles('e2e/fixtures/<file>.jpg')` (the input is hidden inside its label, which is the only reason for a CSS locator).
5. Never CSS classes, never XPath, never `nth()` on a list whose order the test does not control, never a text written by hand that exists in `ro.ts`.

## Waiting
- Only web-first assertions and waits that end on a condition: `await expect(locator).toBeVisible()`, `toHaveURL(/\/my\/listings$/)`, `toHaveText`, `expect.poll(...)`, `page.waitForResponse(...)` when a test needs the answer of a call.
- Never `page.waitForTimeout`, never `setTimeout`/`sleep` in a test, never a longer `timeout` to make a slow step pass.
- The automatic price suggestion and the photo upload are asynchronous: wait for what the user waits for (the button is enabled again, the page navigates), not for a time.

## Independent tests and unique data
- Every test creates what it needs: emails with `uniqueEmail()`, names with `uniqueName()`, titles with `uniqueTitle()` (search by its `token`). Never use the demo data (`Seed__DemoData`), fixed emails, or data created by another test.
- No test depends on another test or on the order. No `test.describe.serial`, no shared variables between tests, no `beforeAll` that creates data for several tests (except the setup project).
- No cleanup through the database and no "delete everything" in a test: the data is unique, so it does not matter that it stays (the CI database is new on every run). `deleteAllMessages()` is only for a clean local run by hand.
- Assert on what belongs to this test only (its own title, its own email), never on counts of the whole page.

## Rules
1. Arrange, Act, Assert, with one blank line between the blocks. Arrange through the API when the setup is not what the test is about (create the member, turn 2FA on), Act through the page, Assert on the page.
2. One behaviour per test, at least one `expect` that checks what the user sees.
3. No logic inside tests: no `if`, no loops, no `try/catch`.
4. Out of scope: Google sign-in (needs real Google accounts) and pickup points (map tiles and Nominatim are external services). Do not test them and do not touch their UI.
5. Do not assert anything that needs the ONNX models ("Găsit după sens", the duplicate dialog, the photo suggestion) in a test that runs in CI.
6. Every run starts in a new Claude Code session, so that the current version of this file is read and not an older context.

## Run locally
From the repository root (Git Bash), in four terminals or in the background:
```
docker compose up -d db mailpit
bash ml/scripts/download-photo-model.sh   # once: the API does not build without the photo model
```
```
cd src/CampusMarket.Api
Email__Host=localhost Email__Port=1025 Email__UseSsl=false RateLimiting__RegisterPermitLimit=50 \
  SemanticSearch__Enabled=false Ml__PhotoCategory__Enabled=false \
  dotnet run --launch-profile http
```
```
cd frontend
npm ci
npx playwright install chromium      # once
npm run e2e                           # starts `npm run dev` when 5173 is free; or npm run e2e:ui
```
- The report: `npx playwright show-report` (folder `frontend/playwright-report/`), traces of failed tests in `frontend/test-results/`. Both are git-ignored, never commit them.
- Mailpit's web page `http://localhost:8025` shows the emails the API sent.
- The local database on 5433 keeps the data between runs; that is fine (unique data). `docker compose down -v` starts from an empty one.
- CI: `.github/workflows/e2e.yml` (services `pgvector/pgvector:pg17` and Mailpit, the API in Development, `vite preview` on 5173, Chromium only); on failure it uploads the report, the traces and the API log as the artifact `playwright-report`.

## Never do
- Never change `src/` (frontend or API), `playwright.config.ts`, `e2e/support/env.ts`, the CI workflows, `README.md`, `PROMPTS.md` or `.claude/skills/` (this skill included). If something here is wrong or missing, stop and report it.
- Never add a test-only endpoint, a fixed 2FA code, a log of the code, a lower security setting or a higher login limit.
- Never read the 2FA code from logs or from the database.
- Never use `page.waitForTimeout`, `test.slow()`, retries or a bigger timeout to make a test pass.
- Never use `test.only` (CI forbids it) and never leave a `test.skip` without a reason in its message.
- Never use a mocking or route-interception of the API (`page.route`) in these tests: they are end-to-end.
- Never install another browser or another test library.
- Never commit or push; report the results.

## Example: `e2e/create-listing.spec.ts`
```ts
import { expect, test } from '@playwright/test'
import { ro } from '../src/i18n/ro.ts'
import { uniqueTitle } from './support/testData.ts'

test.describe('Create listing', () => {
  test('Given_LoggedInStudent_When_PublishingAListingWithoutPhotos_Then_SeesItInMyListings', async ({ page }) => {
    const { title } = uniqueTitle('Calculator Casio')
    await page.goto('/listings/new')

    await page.getByLabel(ro['listingForm.title'], { exact: true }).fill(title)
    await page.getByLabel(ro['listingForm.category'], { exact: true }).selectOption('Electronics')
    await page.getByLabel(ro['listingForm.condition'], { exact: true }).selectOption('Good')
    await page.getByLabel(ro['listingForm.price'], { exact: true }).fill('45')
    await page.getByRole('button', { name: ro['listings.action.publish'], exact: true }).click()

    await expect(page).toHaveURL(/\/my\/listings$/)
    await expect(page.getByText(title, { exact: true })).toBeVisible()
  })
})
```

## Check after generating
- `npm run lint` (oxlint) has no new warning or error in `e2e/`.
- `npm run build` passes (it type-checks `playwright.config.ts` and `e2e/` through `tsconfig.e2e.json`).
- `npx playwright test --list` lists the new tests under `setup` and `chromium`.
- `npm run e2e` passes **three runs in a row** on the local setup above, with about one minute between runs (see "Rate-limit rules"), no 429 in the API log and no flaky test.
- After the first spec exists, remove `--pass-with-no-tests` from the `Run the Playwright tests` step of `.github/workflows/e2e.yml` (report it; the person running the skill makes that change).
- `git status` shows changes only in `frontend/e2e/` (and `e2e/support/api.ts` / `e2e/fixtures/` when the run added them).

## Expected output
Report, in this order:
1. The files created or changed, one per line.
2. The tests, as a table: file, test title, what it checks.
3. The `login` permit count of a full run (must be ≤ 5).
4. The results: lint, build, `--list`, and the three `npm run e2e` runs (passed / failed / duration).
5. Anything in this skill that was wrong or missing, as a list for the next version (never fixed in the skill by the run itself).
