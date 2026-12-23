---
name: e2e-testing
description: Generates Playwright end-to-end tests for the CampusMarket web frontend, in frontend/e2e, that drive Chromium through the real pages against the real API on PostgreSQL, with Mailpit receiving the emails (2FA codes). Use when adding or changing an e2e test or a user flow of the frontend (register, login, two-factor, publishing a listing, search), or when a flow has no e2e test yet.
---

# E2E testing skill for CampusMarket

> **Status: v5.** Checked against `frontend/playwright.config.ts`, `frontend/e2e/support/`, `.github/workflows/e2e.yml`, `src/CampusMarket.Api/CampusMarket.Api.csproj` and `src/CampusMarket.Api/CampusMarketSetup.cs` (branch `feature/e2e-full-flow`). v3: the login limit is configurable (`RateLimiting__LoginPermitLimit`, 50 in e2e, 5 in production), new rules for flows with two members (second browser context, live messages, confirm dialogs, sale confirmed through the API). v4: the Admin-mailbox projects (tests that read the same Mailpit mailbox never run in parallel), the badge of a direct reservation in `/my/listings`, the combobox selector for a `<label>` that wraps its `<select>`, how to prove "no 429", the `text()` helper, `session.ts` and the new `api.ts` helpers in the layout, the stale `--pass-with-no-tests` check removed. v5: deleting a listing and cancelling a reservation ask with the in-app `ConfirmDialog`, no longer with `window.confirm`.

## Goal
Generate Playwright tests that check what a user sees and does in the browser, from the first click to the result on the page, against the real API and the real database. The infrastructure (config, helpers, CI) already exists: a run of this skill adds tests, never changes production code.

## Project facts (read the real files, do not guess)
- Playwright `@playwright/test` **1.65.1** (pinned in `frontend/package.json`), **Chromium only**. Config: `frontend/playwright.config.ts`, `testDir: ./e2e`. Scripts: `npm run e2e`, `npm run e2e:ui` (from `frontend/`).
- Addresses come from `frontend/e2e/support/env.ts`: `BASE_URL` (`E2E_BASE_URL`, default `http://localhost:5173`), `API_URL` (`E2E_API_URL`, default `http://localhost:5112`), `MAILPIT_URL` (`E2E_MAILPIT_URL`, default `http://localhost:8025`), `STUDENT_FILE` (`playwright/.auth/student.json`, git-ignored). Never write an address in a test; import it from `env.ts`.
- Projects: `setup` (files `*.setup.ts`) runs first; `chromium` (every other file) depends on it. A spec that takes `test` from `e2e/support/test.ts` opens every page logged in as the Student created by the setup.
- Admin-mailbox projects: the specs listed in `ADMIN_MAILBOX_SPECS` (`playwright.config.ts`: `two-factor.spec.ts`, `moderation.spec.ts`) are ignored by `chromium` and run in `admin-mailbox-1`, `admin-mailbox-2`, …, one spec per project, each depending on `setup` and on the previous one. So they never overlap (locally or in CI), while `chromium` runs next to them as before. Same browser as `chromium`. If an earlier Admin-mailbox test fails, the later ones are skipped (Playwright dependencies).
- `retries: 0` everywhere, `workers: 1` in CI, `fullyParallel: false`. `trace: 'retain-on-failure'`, `screenshot: 'only-on-failure'`. Locally the config starts `npm run dev` when nothing answers on 5173; in CI the workflow serves the production build with `vite preview` on 5173.
- Frontend: React + React Router; the default language is **Romanian** (`src/i18n/store.ts`, key `campusmarket.language` in localStorage). Every visible text is a key of `src/i18n/ro.ts` (`export const ro`). The tokens are in localStorage under `campusmarket.tokens` (`src/api/tokens.ts`); the client refreshes them by itself.
- Routes: `/register`, `/login`, `/listings/new` (logged in), `/my/listings` (logged in), `/listings` (browse and search, `?search=`), `/listings/:id`.
- API: every endpoint is under `/api/v1`. Register `POST /auth/register` → 201, **no tokens and no email confirmation** (the page shows "Contul a fost creat" and a link to `/login`). Login `POST /auth/login` → tokens, or `{ requiresTwoFactor: true, challengeId }` for an Admin or a Student with 2FA on. 2FA opt-in: `PUT /members/me/two-factor { enabled, currentPassword }` with the bearer token.
- A new Student has **2FA off**. The seeded Admin (`admin@campusmarket.ro`, Development only) **always** has 2FA.
- Validation: name 2–100 characters, email with one `@` (any domain), password at least 8 characters and equal to the confirmation; listing title (max 100), category, condition and price are required, description and photos are optional (JPEG/PNG/WebP, max 5, max 10 MB).
- Enum values used by the selects (`value` attribute, never the visible text): `Category` Textbook, Notes, Electronics, LabEquipment, Other; `Condition` New, Good, Worn.
- The photo model `ml/models/photo-category/vision_model_int8.onnx` (git-ignored) is needed to **build** the API: `CampusMarket.Api.csproj` names it by its exact path, so without it `dotnet build`/`dotnet run` fails with `MSB3030: Could not copy … vision_model_int8.onnx`. Download it once with `bash ml/scripts/download-photo-model.sh` (pinned revision, SHA-256 checked); CI does it in `e2e.yml` before "Build the API", as `build.yml` does.
- The ONNX features are turned off when the e2e tests run (`SemanticSearch__Enabled=false`, `Ml__PhotoCategory__Enabled=false`, in CI and in the local command below), so the model file is only there for the build: search by words only (no "Găsit după sens" badge), no duplicate-listing dialog (the check answers `checked: false` and the page publishes at once), no category suggestion from a photo (the form just shows none). Photos are stored on the local disk (no S3 credentials). The price suggestion runs automatically after category and condition are chosen; it never blocks the form.
- Rate limits (per IP address, and every test runs from the same one): policy `login`, shared by `/auth/login`, `/auth/login/verify-code`, `/auth/login/resend-code` and `/auth/forgot-password`: 5 per minute by default (production), raised with `RateLimiting__LoginPermitLimit` (**100** in CI and in the local command below, so the non-mailbox specs can run on chromium, firefox and webkit without tripping the limit). Policy `register`: 5 per minute by default, raised with `RateLimiting__RegisterPermitLimit` (100 in CI and in the local commands below). Both are read in `src/CampusMarket.Api/CampusMarketSetup.cs`; neither has a key in any `appsettings*.json`.
- More routes used by the full flow: `/messages/:id` (a conversation), `/my/reservations` (the buyer's reservations and the review form), `/members/:id` (public seller profile with reviews), `/admin/moderation` and `/admin/audit-log` (Admin only).
- There is **no page to confirm a sale**: only `POST /api/v1/listings/{id}/reservations/{reservationId}/confirm` (seller's token). `/my/listings` has no button and no reservation id; the buyer's `GET /api/v1/members/me/reservations` gives the `reservationId` (`getReservationId()` in `api.ts`).
- A reserved listing in `/my/listings`: after a **direct** reservation (at the listing's price) the row shows only the status badge `ro['listings.status.Reserved']`; "Rezervat la {price}" (`myListings.reservedAt`) appears only when the reserved price differs from the listing's price (an accepted offer).
- The 2FA code is **never** in the logs (the logging sender drops the body) and **never** in the database (only its SHA-256 hash). The only place to read it is Mailpit, through `frontend/e2e/support/mailpit.ts`.

## Folder layout
```
frontend/
  playwright.config.ts                 # exists: setup, chromium and the admin-mailbox-<n> projects (ADMIN_MAILBOX_SPECS)
  tsconfig.e2e.json                    # exists: type-checks playwright.config.ts and e2e/ (part of npm run build)
  e2e/
    support/
      env.ts                           # exists: BASE_URL, API_URL, MAILPIT_URL, STUDENT_FILE
      mailpit.ts                       # exists: getLatestTwoFactorCode, deleteMessagesTo, deleteAllMessages
      testData.ts                      # exists: uniqueEmail, uniqueName, uniqueTitle, uniqueToken, TEST_PASSWORD
      api.ts                           # exists: registerMember, loginThroughApi, studentAccessToken, createPublishedListing, REFRESH_COOKIE,
                                       #   getMyProfile, reserveListing, getMyReservations, getReservationId, confirmSale,
                                       #   startConversation, reportListing, loginAdminThroughApi (2 permits)
      session.ts                       # exists: newMember (register + API login, 1 permit), openAs (second browser context), text
      admin.ts                         # exists: ADMIN_EMAIL / ADMIN_PASSWORD of the seeded Admin (E2E_ADMIN_EMAIL / E2E_ADMIN_PASSWORD)
    fixtures/                          # files used by the tests (a small JPEG copied from ml/data/photos)
    auth.setup.ts                      # the setup project: one Student, one API login, STUDENT_FILE saved
    <flow>.spec.ts                     # one file per user flow: register, login, two-factor, create-listing, search,
                                       #   messaging, reservation-sale, review, report-listing, moderation
```
- One spec file per flow, named after the flow in kebab case. Helpers go in `e2e/support/`, never in a spec file and never in `src/`.
- Relative imports keep the `.ts` extension (`import { uniqueEmail } from './support/testData.ts'`), as the existing helpers do (`module: nodenext`).
- Texts: `import { ro } from '../src/i18n/ro.ts'`, then `ro['listingForm.title']`. Use only keys without `{placeholder}`; for a text with a placeholder, match its fixed part with the `RegExp` built by `text(key, params)` from `e2e/support/session.ts`: the fixed parts come from `ro.ts`, a placeholder given in `params` must be that value, every other placeholder matches anything (`text('reviews.seller.ratingOf5', { rating: 5 })` → `/^5 din 5$/`; `text('listingPage.reserved')` for a text with a date). Never write that `RegExp` by hand.

## Naming
- File: `<flow>.spec.ts` (`register.spec.ts`, `create-listing.spec.ts`).
- One `test.describe('<Flow>')` per file, the flow name in plain words (`test.describe('Register')`).
- Test title: `Given_<state>_When_<action>_Then_<expected>`, like the unit and integration tests.
  Example: `Given_NewStudent_When_RegisteringThroughTheForm_Then_SeesTheAccountCreatedScreen`
- Step names (`test.step`) are optional; when used, they are short sentences (`'fill in the listing form'`).

## Login (refresh cookie)
- The **setup project** (`e2e/auth.setup.ts`) is the only place that creates the shared Student: register it through the API with `uniqueEmail()`/`uniqueName()`/`TEST_PASSWORD`, log in **once** through the API and save `{ email, token }` to `STUDENT_FILE`. A spec that starts logged in takes `test` from `e2e/support/test.ts`, which logs the Student in for each test (one login permit each): the refresh token is an HttpOnly cookie that is replaced on every refresh, so a saved `storageState` cannot be shared between tests. Another member: `openAs(browser, tokens)`, once per login.
- Every test in the `chromium` project is already logged in. It never opens `/login` and never calls `/auth/login`.
- **Only** `login.spec.ts` and `two-factor.spec.ts` go through the login page. They start logged out: `test.use({ storageState: { cookies: [], origins: [] } })` at the top of the file.
- `register.spec.ts` also starts logged out (same `test.use`): the register page sends a logged-in user to `/`. It does not log in, so it costs no `login` permit.
- A test that creates data through the API as the shared Student (for example a published listing to search for) takes the access token with `studentAccessToken()` from `e2e/support/api.ts`. It reads `campusmarket.tokens` from the saved `STUDENT_FILE`, so it costs no `login` permit. Never log the Student in again for that.
- A test that needs a fresh member (for example one whose listings must not collide with other tests) registers it through the API (register permits are raised) and, if it must be logged in, sets its tokens through the API login, counted in the budget below.

## Rate-limit rules
- Count the `login` permits of the whole run: the setup (1), every UI login, every verify-code (1 each), every resend-code, every API login (an Admin API login is 2: login + verify-code). Write the count, file by file, in a comment at the top of `login.spec.ts`.
- **Budget:** all the logins of a full run (counted ×3 for the non-mailbox specs that run on chromium, firefox and webkit) must fit under the e2e limit, `RateLimiting__LoginPermitLimit=100` (CI and the local command below). Keep the total at most 50, so two consecutive runs in the same one-minute window still never see a 429; no pause between runs is needed.
- Production keeps the default of **5**: never add `LoginPermitLimit` to an `appsettings*.json`, never disable the limiter, never raise it anywhere other than `e2e.yml` and the local e2e command.
- Never test the 429 of login in e2e (the integration tests do it, on the default of 5).
- "No 429" is proven by the tests, not by the API log: the API logs `Microsoft.AspNetCore` at `Warning`, the rate limiter logs a rejection only at `Debug`, and there is no line per request with its status, so a grep for 429 finds nothing even when one happens. Every login of the e2e helpers and pages checks success (`loginThroughApi` / `loginAdminThroughApi` throw on any non-2xx answer, the UI logins assert the page they land on), so green runs mean no 429. Report it that way.
- Never retry a login in a loop and never add `retries` to the config to hide a 429.
- Still prefer no login at all: `studentAccessToken()` costs nothing and the shared Student costs one permit per test; log in a new member only when the test needs a second person (buyer, reporter, seller of someone else's listing).

## Two-factor (Mailpit)
- The API must send email through SMTP to Mailpit (`Email__Host`, `Email__Port=1025`, `Email__UseSsl=false`); the commands are in "Run locally". Without Mailpit the 2FA test fails with the helper's message "Mailpit is not reachable…": that is the expected failure, do not skip it silently.
- Flow: register a Student through the API, turn 2FA on through `PUT /api/v1/members/me/two-factor` (API login for the token, counted in the budget), call `deleteMessagesTo(email)`, then log in through the page; when the code field is visible call `getLatestTwoFactorCode(email)` and type the code.
- Prefer `deleteMessagesTo(email)` before the login over `since`: the clocks of Mailpit (Docker) and of the test machine may differ by a second.
- The code is only typed into the page. Never `console.log` it, never put it in a step name, an attachment or a file.
- Use the Admin seed only if a test is really about the Admin; it costs the same permits and its address is shared by every run.
- **Tests that read the same Mailpit mailbox must not run in parallel**: each one deletes and reads that mailbox, so one could take or delete the other's code. Every spec that logs the seeded Admin in (through the page or with `loginAdminThroughApi()`) is added to `ADMIN_MAILBOX_SPECS` in `playwright.config.ts` and gets its own project `admin-mailbox-<n>` that depends on `setup` and on `admin-mailbox-<n-1>` (the only change to the config a run may make). A test with its own new member (`uniqueEmail()`) has its own mailbox and stays in `chromium`.
- The Admin flow through the page (only `two-factor.spec.ts`): import `ADMIN_EMAIL` and `ADMIN_PASSWORD` from `e2e/support/admin.ts` (defaults are the Development seed of `appsettings.Development.json`, overridden with `E2E_ADMIN_EMAIL` / `E2E_ADMIN_PASSWORD`; never write them in a spec). The Admin always has 2FA, so no API login is needed before: `deleteMessagesTo(ADMIN_EMAIL)`, open an Admin page (for example `/admin/moderation`, which sends you to `/login`), log in through the page, type the code from `getLatestTwoFactorCode(ADMIN_EMAIL)`, then assert the Admin page. 2 permits (login + verify-code). Any other Admin test takes its tokens with `loginAdminThroughApi()` and opens them with `openAs(browser, tokens)` (also 2 permits).

## Two members in one test (buyer and seller, reporter and Admin)
- The seller is usually the shared Student (default `page`, its token from `studentAccessToken()`). The other member is registered and logged in through the API (1 permit), then opened in a **second browser context** with its session, without going through `/login`:
  `openAs(browser, tokens)` from `e2e/support/session.ts` (the refresh cookie and the `campusmarket.session` marker). Take `browser` from the test arguments.
- **Close the second context** at the end of the test (`await context.close()`): it holds an open live stream (`/members/me/events`).
- The sale: the buyer reserves through the page (`ro['listingPage.reserve']`); the seller **confirms the sale through the API** (no page exists for it, see Project facts), then the test asserts on the pages (`/my/reservations`, `/listings/:id`).
- Live messages (`src/features/live`, `fetch` on `GET /api/v1/members/me/events`, not `EventSource`): the conversation page reloads on a live event and only falls back to polling every 5 s when the stream is not connected. Open the page of the member who must **receive** the message first and **wait for its live connection** before the other member sends or replies: `page.waitForResponse((r) => r.url().includes('/members/me/events') && r.ok())`, set up before the `goto` that opens the page. Then assert with `await expect(page.getByText(reply, { exact: true })).toBeVisible()`, never with a delay.
- Message texts are plain and short with a `uniqueToken()` (no links, phone numbers or emails): the message spam guard may mark or block the others.

## Selectors
1. `page.getByRole(role, { name: ro['…'], exact: true })` first, then `page.getByLabel(ro['…'], { exact: true })` for fields. `exact: true` always: several Romanian texts contain each other ("Parolă" / "Confirmă parola").
2. The same text can be a link and a button ("Intră în cont" is the header link and the submit button of the login form; "Caută" is the search field and its button): the role decides which one.
3. Selects: `page.getByLabel(ro['listingForm.category'], { exact: true }).selectOption('Electronics')`, always **by value** (the enum value), never by the visible label: the labels change with the language and with the admin's display names.
4. Photos: `page.locator('input[type="file"]').setInputFiles('e2e/fixtures/<file>.jpg')` (the input is hidden inside its label, which is the only reason for a CSS locator).
5. A `<label>` that wraps its `<select>` (the filters of `/admin/audit-log`): the label's text also holds every option, so `getByLabel(…, { exact: true })` never matches. Use `page.getByRole('combobox', { name: ro['auditLog.filter.action'], exact: true })`, then `selectOption` by value.
6. The chat box of `/messages/:id` has no label, only a placeholder: `page.getByPlaceholder(ro['messages.placeholder'], { exact: true })` (the only field found by its placeholder). Messages have no role: find them by their unique text.
7. `window.confirm` dialogs (hide a listing and dismiss reports in `/admin/moderation`): register `page.once('dialog', (dialog) => dialog.accept())` **before** the click that opens it. The in-app `ConfirmDialog` (delete a listing in `/my/listings`, cancel a reservation in `/my/reservations`, confirm a sale, block a member) is a modal `<dialog>` and fires no `dialog` event: click the row's button, then the confirm button inside it, e.g. `page.getByRole('dialog').getByRole('button', { name: ro['myListings.delete'], exact: true }).click()` (`ro['myReservations.cancel']` for a reservation).
8. Never CSS classes, never XPath, never `nth()` on a list whose order the test does not control, never a text written by hand that exists in `ro.ts`.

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
Email__Host=localhost Email__Port=1025 Email__UseSsl=false RateLimiting__RegisterPermitLimit=100 \
  RateLimiting__LoginPermitLimit=100 SemanticSearch__Enabled=false Ml__PhotoCategory__Enabled=false \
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
- Never change `src/` (frontend or API), `playwright.config.ts` (except adding an Admin-mailbox spec, see "Two-factor"), `e2e/support/env.ts`, the CI workflows, `README.md`, `PROMPTS.md` or `.claude/skills/` (this skill included). If something here is wrong or missing, stop and report it.
- Never add a test-only endpoint, a fixed 2FA code, a log of the code, a lower security setting, or a login limit raised anywhere other than `e2e.yml` and the local e2e command (see "Rate-limit rules").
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
- `npx playwright test --list` lists the new tests under `setup`, `chromium` and, for an Admin-mailbox spec, `admin-mailbox-<n>`.
- `npm run e2e` passes **three runs in a row** on the local setup above, back to back (no pause needed, see "Rate-limit rules"), no flaky test and no 429 (proven by the passing logins, see "Rate-limit rules").
- The Admin-mailbox tests never overlap: in the JSON report (`PLAYWRIGHT_JSON_OUTPUT_NAME=<file> npx playwright test --reporter=list,json`, `startTime` + `duration` of each result), each `admin-mailbox-<n>` test starts after the previous one ends.
- `git status` shows changes only in `frontend/e2e/` (and `e2e/support/api.ts` / `e2e/fixtures/` when the run added them).

## Expected output
Report, in this order:
1. The files created or changed, one per line.
2. The tests, as a table: file, test title, what it checks.
3. The `login` permit count of a full run (must fit under the e2e limit of 50, see "Rate-limit rules").
4. The results: lint, build, `--list`, and the three `npm run e2e` runs (passed / failed / duration).
5. Anything in this skill that was wrong or missing, as a list for the next version (never fixed in the skill by the run itself).
