---
name: frontend-unit-testing
description: Generates Vitest unit tests for the CampusMarket web frontend (React, in frontend/src), with Testing Library, user-event and jest-dom in jsdom, colocated next to the file under test, through one shared render helper with our providers (language, auth, router) and a test double of the API client. Use when adding or changing a component, page, hook or plain module in frontend/src, or when a frontend file the PR targets is below 100% line and branch coverage.
---

# Frontend unit testing skill for CampusMarket

> **Status: v4.** Checked against `frontend/package.json`, `frontend/vitest.config.ts`, `frontend/src/test/setup.ts`, `frontend/.oxlintrc.json`, `frontend/tsconfig.app.json`, `frontend/src/main.tsx`, `frontend/src/api/` (`client.ts`, `auth.ts`, `tokens.ts`, `errors.ts`, `jwt.ts`), `frontend/src/i18n/` (`store.ts`, `LanguageProvider.tsx`, `LanguageContext.ts`, `ro.ts`), `frontend/src/app/auth/` (`AuthContext.ts`, `AuthProvider.tsx`, `RequireAuth.tsx`), `frontend/src/app/router.tsx` and `.github/workflows/frontend-ci.yml` (branch `feature/carina-frontend-ci`). v2 (after Run 1): the Node 25+ `localStorage` fix in `setup.ts` (the helpers below are now the files in `frontend/src/test`), one `describe` per exported module, queueing several `fetch` answers in order, jsdom's `DOMException` is not an `Error`, reading files at 100% from a `json-summary` report, the fieldset-legend selector for a `<select>` with no name of its own, and a prompt may relax the 100% rule per file (the `PROMPTS.md` entry says so). v3 (after Run 2): `fireEvent.change` for a range input, reaching a hidden file input by its type, a CSS class asserted only when the prompt asks for it, and a relaxed file's entry names its unreachable branches by line. v4: versions updated, no rule changes.

## Goal
Generate unit tests for the files in `frontend/src` that the PR targets, reaching 100% line and branch coverage on those files (unless the run's prompt relaxes it for a file, see "Coverage"), with tests that check what the user sees and does (texts, roles, fields, clicks, navigation, the request the page sends), never how a component is built inside. A component can be split, renamed or restyled and its tests must still pass. A run of this skill adds tests (and, on the first run only, the shared test helpers below); it never changes production code.

## Project facts (read the real files, do not guess)
- Stack (pinned in `frontend/package.json`): Vitest **5.1.2** with `@vitest/coverage-v8` 5.1.2, `jsdom` 31.3.0, `@testing-library/react` 16.3.3, `@testing-library/dom` 10.4.2, `@testing-library/user-event` 14.6.15, `@testing-library/jest-dom` 8.0.0. React 19, React Router 8 (`react-router`). Never add another test library (no MSW, no Enzyme, no react-test-renderer, no Jest).
- `frontend/vitest.config.ts` merges `vite.config.ts`: `environment: 'jsdom'`, `setupFiles: ['./src/test/setup.ts']`, `include: ['src/**/*.{test,spec}.{ts,tsx}']`, coverage `v8` over `src/**/*.{ts,tsx}` (without the tests, `src/test/**`, `src/main.tsx`, `*.d.ts`), reports `text`, `html`, `lcov` in `frontend/coverage/` (git-ignored). **Globals are off**: import `describe`, `it`, `expect`, `vi`, `beforeEach` from `vitest` in every file.
- `src/test/setup.ts` loads `@testing-library/jest-dom/vitest` (the matchers `toBeInTheDocument`, `toBeVisible`, `toHaveValue`, `toHaveAttribute`, …) and calls `cleanup()` after each test. On Node 25+ it also puts jsdom's `localStorage`/`sessionStorage` back as the globals (Node's own `localStorage` is `undefined` without `--localstorage-file` and hides jsdom's, so every test failed with `Cannot read properties of undefined (reading 'getItem')`); CI runs Node 22, where the fix does nothing.
- Scripts, from `frontend/`: `npm test` (`vitest run`), `npm run test:coverage` (`vitest run --coverage`), `npm run lint` (oxlint and ESLint), `npm run typecheck` (`tsc -b`). CI (`.github/workflows/frontend-ci.yml`) runs lint, typecheck, `npm run test:coverage` and the build on every PR that touches `frontend/`.
- `frontend/tests/*.test.ts` are older `node:test` files (`npm run test:node`) and `frontend/e2e/` is Playwright (e2e-testing skill). Neither belongs to this skill: never move, change or copy them.
- `tsconfig.app.json` includes all of `src`, so the test files are type-checked by `npm run typecheck` and the build (`noUnusedLocals`, `noUnusedParameters`, `verbatimModuleSyntax`: type-only imports use `import type`). Imports inside `src` have **no** `.ts`/`.tsx` extension, like the production files.
- **API:** every page and hook talks to the API only through `api.get/post/put/delete` from `src/api/client.ts` (`client.ts` alone calls `fetch`, plus `features/pickup-points/nominatim.ts`). `client.ts` adds the bearer token, refreshes it, and turns error answers into `ApiError { status, code, message }` (`src/api/errors.ts`, re-exported by `client.ts`). Pages show errors with `errorMessage(err)` (`src/app/errorMessage.ts`): the text of the key `error.<code>` when it exists, otherwise the API's message, otherwise `common.unexpectedError`.
- **Auth:** `useAuth()` (`src/app/auth/AuthContext.ts`) reads `AuthContext` and throws outside a provider. Its value is `{ user: CurrentUser | null, login, googleSignIn, verifyTwoFactorCode, logout }`; `CurrentUser` is `{ id, email, role: 'Student' | 'Admin' }` (`src/api/jwt.ts`). The real `AuthProvider` reads the tokens from localStorage (`campusmarket.tokens`).
- **Language:** `useT()` / `useLanguage()` (`src/i18n/LanguageContext.ts`) throw outside `<LanguageProvider>`. The current language lives in the module `src/i18n/store.ts` (`getLanguage`, `applyLanguage`, `translate(key, params)`), default **`ro`**, stored under `campusmarket.language`. Every visible text is a key of `src/i18n/ro.ts` (type `TKey`), with the same key in `en.ts`.
- **Routing:** `src/app/router.tsx` builds the app with `createBrowserRouter`; each feature exports its `RouteObject[]` from `features/<feature>/routes.tsx`. Pages use `useNavigate`, `useParams`, `useSearchParams`, `<Link>`, and `RequireAuth` sends a logged-out user to `/login`.
- Other contexts that throw outside their provider: `useLiveEvents` (`features/live/LiveEventsContext.ts`), `useNotifications` (`features/notifications/NotificationsContext.ts`), `useUnreadMessages` (`features/messages/UnreadMessagesContext.ts`). The render helper does not provide them: a test of a component that uses one wraps it in that context's `Provider` with a plain fake value.
- **Module-level state survives between the tests of one file** (Vitest isolates files, not tests): the category list in `features/listings/categories.ts` (loaded once, then cached), the language in `i18n/store.ts`, the refresh promise in `api/client.ts`, the token listeners in `api/tokens.ts`. Give `/categories` the same answer in every test of a file; a test that needs another category list goes in its own file.
- `main.tsx` renders in `<StrictMode>`; the tests do **not** (effects run once, like the production build), so a count of API calls stays meaningful.
- There is no `data-testid` in `src`, and none is ever added for a test.

## Folder layout
```
frontend/src/
  test/
    setup.ts                     # exists; the first run adds the resets below
    render.tsx                   # created by the first run: renderPage, t, STUDENT, ADMIN
    apiClient.ts                 # created by the first run: the test double of api/client.ts, answer, pending
  features/<feature>/<Name>.tsx
  features/<feature>/<Name>.test.tsx   # a component, page or hook: next to the file under test
  features/<feature>/<name>.ts
  features/<feature>/<name>.test.ts    # a plain module (formatting, mapping, validation)
  api/<name>.test.ts                   # the API layer itself (fetch stub, see "Mocking the API")
```
- One test file per production file, colocated, same base name: `MyFavoritesPage.tsx` → `MyFavoritesPage.test.tsx`, `formatUntil.ts` → `formatUntil.test.ts`. A component that is split later keeps its tests in the file of the page or component the user reaches; the new pieces need no file of their own when that file already covers them.
- Helpers shared by several test files go in `src/test/`, never in a production file and never in a test file that another test file imports.

## First run only: the test infrastructure
If `src/test/render.tsx` does not exist yet, the run creates the three files below **exactly** as written (types checked by `npm run typecheck`), and removes `passWithNoTests: true` and its comment from `vitest.config.ts` (the comment there asks for it once the first test exists). Every later run uses them as they are; a run that needs something they lack stops and reports it (see "Expected output").

`src/test/setup.ts` (replaces the current file; it keeps what it does today):
```ts
// Loaded by Vitest before every unit test file (vitest.config.ts, setupFiles).
// Adds the jest-dom matchers (toBeInTheDocument, toHaveValue...) to expect, starts every test in
// Romanian, and after each test unmounts what Testing Library rendered (globals are off, so it is not
// automatic), puts the real timers back, resets every mock and stub and empties localStorage.
import '@testing-library/jest-dom/vitest'
import { cleanup } from '@testing-library/react'
import { afterEach, beforeEach, vi } from 'vitest'
import { applyLanguage } from '../i18n/store'

// Node 25+ has its own localStorage global, undefined without --localstorage-file, and it hides the one
// of jsdom: put jsdom's back (Vitest keeps the JSDOM instance in globalThis.jsdom). No effect on Node 22-24.
const jsdomWindow = (globalThis as { jsdom?: { window: Window } }).jsdom?.window
if (jsdomWindow && globalThis.localStorage === undefined) {
  Object.defineProperty(globalThis, 'localStorage', { value: jsdomWindow.localStorage, configurable: true })
  Object.defineProperty(globalThis, 'sessionStorage', { value: jsdomWindow.sessionStorage, configurable: true })
}

beforeEach(() => {
  applyLanguage('ro')
})

afterEach(() => {
  cleanup()
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.resetAllMocks()
  vi.unstubAllGlobals()
  localStorage.clear()
})
```

`src/test/apiClient.ts`:
```ts
// The test double of src/api/client.ts. In a test file:
//   vi.mock('<relative path>/api/client', () => import('<relative path>/test/apiClient'))
// then import { api } from the real path: it is this object, so expect(api.post).toHaveBeenCalledWith(...) works.
import { vi } from 'vitest'

export { ApiError } from '../api/errors'

export const api = {
  get: vi.fn(),
  post: vi.fn(),
  put: vi.fn(),
  delete: vi.fn(),
}
export const request = vi.fn()
export const refreshTokens = vi.fn()
export const openStream = vi.fn()

type Method = keyof typeof api

// What the API answers for each path (query string included), for one method:
//   answer('get', { '/categories': categories, '/members/me/favorites?page=1&pageSize=10': favorites })
// An Error value is thrown (an ApiError for an error answer), a Promise is waited for (pending()),
// anything else is the answer. A path missing from the table fails the test with its name.
// Calling answer again for the same method replaces the table (the server after a change).
export function answer(method: Method, table: Record<string, unknown>): void {
  api[method].mockImplementation((path: string) => {
    if (!(path in table)) return Promise.reject(new Error(`No answer for ${method.toUpperCase()} ${path}`))
    const value = table[path]
    return value instanceof Error ? Promise.reject(value) : Promise.resolve(value)
  })
}

// An answer that never comes: the page stays in its loading state.
export function pending(): Promise<never> {
  return new Promise<never>(() => {})
}
```

`src/test/render.tsx`:
```tsx
// Renders a page or component the way the app does (main.tsx): language, auth and a router,
// so a test only says where the user is and who is logged in.
import { render } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ReactElement } from 'react'
import { createMemoryRouter, RouterProvider, type RouteObject } from 'react-router'
import { vi } from 'vitest'
import type { CurrentUser } from '../api/jwt'
import { AuthContext, type AuthState } from '../app/auth/AuthContext'
import { LanguageProvider } from '../i18n/LanguageProvider'
import type { TKey } from '../i18n/ro'
import { applyLanguage, translate, type Language, type Params } from '../i18n/store'

export const STUDENT: CurrentUser = { id: '11111111-1111-1111-1111-111111111111', email: 'student@campus.test', role: 'Student' }
export const ADMIN: CurrentUser = { id: '22222222-2222-2222-2222-222222222222', email: 'admin@campus.test', role: 'Admin' }

export interface RenderPageOptions {
  // The URL the user opens, query string included. Default '/'.
  route?: string
  // The route pattern of the page, for useParams ('/listings/:id'). Default: the path of route.
  path?: string
  // More pages the test needs to land on, e.g. { path: '/login', element: <LoginPage /> }.
  // Any other URL renders nothing; read where the user went from router.state.location.
  routes?: RouteObject[]
  // The logged-in member, or null (default) for a visitor.
  member?: CurrentUser | null
  // Default 'ro', the language of the app.
  language?: Language
  // Fake timers that still move with real time, so findBy* keeps working; user-event follows them.
  fakeTimers?: boolean
}

export function renderPage(ui: ReactElement, options: RenderPageOptions = {}) {
  const { route = '/', member = null, language = 'ro', fakeTimers = false } = options
  if (fakeTimers) vi.useFakeTimers({ shouldAdvanceTime: true })
  applyLanguage(language)

  const auth = {
    user: member,
    login: vi.fn<AuthState['login']>(),
    googleSignIn: vi.fn<AuthState['googleSignIn']>(),
    verifyTwoFactorCode: vi.fn<AuthState['verifyTwoFactorCode']>(),
    logout: vi.fn<AuthState['logout']>(),
  }
  const router = createMemoryRouter(
    [{ path: options.path ?? route.split('?')[0], element: ui }, ...(options.routes ?? []), { path: '*', element: null }],
    { initialEntries: [route] },
  )
  const user = userEvent.setup(
    fakeTimers
      ? {
          advanceTimers: async (ms: number) => {
            await vi.advanceTimersByTimeAsync(ms)
          },
        }
      : {},
  )

  const result = render(
    <LanguageProvider>
      <AuthContext.Provider value={auth}>
        <RouterProvider router={router} />
      </AuthContext.Provider>
    </LanguageProvider>,
  )
  return { ...result, user, router, auth }
}

// The text the app shows for a key, in the language of the test (Romanian unless the test chose
// another one), with its {placeholders} filled: t('common.requestFailed', { status: 500 }).
export function t(key: TKey, params?: Params): string {
  return translate(key, params)
}
```

## Rendering
- Every component or page test renders through `renderPage(ui, options)`. Never call Testing Library's `render` directly in a test file, never build `LanguageProvider`, `AuthContext.Provider` or a router by hand in a test.
- A page that needs login gets `member: STUDENT` (or `ADMIN`). Render the page itself, not the route with `RequireAuth`; `RequireAuth` has its own tests (a visitor lands on `/login`, a Student on an Admin page lands on `/`).
- A page with a URL parameter: `renderPage(<ListingPage />, { route: '/listings/l-1', path: '/listings/:id' })`.
- Where the user went: `expect(router.state.location.pathname).toBe('/my/listings')` (and `.search` for the query string). Never mock `useNavigate`.
- What a page asks of auth (log in, log out): `auth.login` / `auth.logout` from the returned object are `vi.fn`s; give them an answer with `mockResolvedValue` and assert the call with the values the user typed. `AuthProvider` itself is tested on its own file, with `api/auth` mocked.
- A hook is tested through the page or component that uses it, so the test sees what the user sees. Only a hook that needs no provider and is used by no component in the PR may be tested with `renderHook` from `@testing-library/react` (no `wrapper`); a hook that needs a provider is always tested through its page.
- A plain module (no React) is tested by calling its exported functions: no render, no mocks unless it calls the API.

## Mocking the API
Decision for v1: **mock the layer directly under the file under test, never deeper, never anything above it.**

| File under test | What is replaced | How |
|---|---|---|
| Pages, components, hooks, feature modules that import `api/client` | `src/api/client.ts` | `vi.mock('../../api/client', () => import('../../test/apiClient'))` (relative path from the test file), answers with `answer(method, table)` |
| Files that import `api/auth` directly | `src/api/auth.ts` | `vi.mock('../../api/auth')` (automock), then `vi.mocked(register).mockResolvedValue(...)` |
| Files under `src/api/` (`client.ts`, `auth.ts`, `tokens.ts`, `errors.ts`, `jwt.ts`, `suspension.ts`) and `features/pickup-points/nominatim.ts` | the global `fetch` | `vi.stubGlobal('fetch', vi.fn())`, answers `new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })` |

Why: every page goes through `api` in `client.ts`, so one double covers the whole app and keeps tokens, refresh and `fetch` out of page tests; `client.ts` is the only place that sees `fetch`, so it is the only place where a `fetch` stub tests real code. A page test that stubs `fetch` would also test `client.ts` (refresh, 401 retry) and break when that changes.

- Several `fetch` calls in one test (the 401 → refresh → retry flow): queue the answers in the order the calls happen, one per call, with a small function at the top of the test file (rule 13). A `Response` is resolved with `mockResolvedValueOnce`; anything else is what `fetch` throws, with `mockRejectedValueOnce` (a `TypeError` when the API is down, a `DOMException` on abort). Return the double to assert the calls:
  ```ts
  // The answers of the API, one per call, in order; anything that is not a Response is what fetch throws
  // (a TypeError when the API is down, a DOMException on abort). Returns the fetch double to assert the calls.
  function server(...responses: (Response | Error | DOMException)[]) {
    const fetchMock = vi.fn<typeof fetch>()
    for (const response of responses) {
      if (response instanceof Response) fetchMock.mockResolvedValueOnce(response)
      else fetchMock.mockRejectedValueOnce(response)
    }
    vi.stubGlobal('fetch', fetchMock)
    return fetchMock
  }
  ```
  Sort the answers with `instanceof Response`, never `instanceof Error`: in jsdom a `DOMException` (the abort) is **not** an `Error`, so it would be resolved as an answer instead of thrown.

- Typed test data: build the API answers with the app's own types (`const FAVORITE: MyFavoriteItem = { … }`, `import type` from `features/<feature>/types.ts` or `publicTypes.ts`), so a changed contract fails `npm run typecheck`.
- An API error: put `new ApiError(status, code, message)` (from `api/client`) in the table, then assert the text the user sees: `t('error.<code>')` when `ro.ts` has that key, the `message` given when it does not.
- The request a page sends is part of what it does (like a form posting to the server): assert it with `expect(api.post).toHaveBeenCalledWith('/listings', { … })` only in the test about that action. Do not assert the GETs a page makes to load itself; assert what it shows from them.
- `answer` tables use the exact path the page builds (query string included). When the page asks for a path that is not in the table, the test fails with `No answer for GET <path>`: add that path, never loosen the helper.
- Browser APIs jsdom lacks (`matchMedia`, `IntersectionObserver`, `navigator.geolocation`, `Notification`, `navigator.serviceWorker`, `URL.createObjectURL`): `vi.stubGlobal` or `vi.spyOn` in the test that needs it; the setup removes them after the test.
- Never mock our own components, hooks or contexts with `vi.mock` (no `vi.mock('./ListingCard')`): that is what breaks when a component is split. Never mock React, React Router or Testing Library.

## Texts (RO by default)
- Every text the app owns is asserted through its key: `t('favorites.remove')` from `src/test/render.tsx`. Never write a Romanian or English sentence that exists in `ro.ts`/`en.ts`, never import `ro` or `en` in a test.
- Texts with a placeholder: `t('common.requestFailed', { status: 500 })` gives the exact text.
- Data that comes from the API (a listing title, a member name, a price) is test data: write it as a literal in the test's data, and assert that same constant (`FAVORITE.title`), never a copy of it.
- Formatted values (prices, dates) are asserted with the app's own formatter (`formatPrice(25)` from `publicTypes.ts`), never a hand-written `"25 lei"`.
- English is tested only where the language is the behaviour (the language switch, a text chosen by language): `renderPage(ui, { language: 'en' })`, then `t(...)` gives the English text.

## Selectors and interaction
1. Query from `screen`, in this order: `getByRole(role, { name })`, `getByLabelText`, `getByPlaceholderText`, `getByText`, `getByDisplayValue`, `getByAltText`, `getByTitle`. String names match the whole text by default; keep that (never `exact: false`, never a hand-written `RegExp` for a text from `ro.ts`).
2. Never `container.querySelector`, CSS classes, element ids, tag names, `getByTestId`, the DOM tree shape (`parentElement`, `children`, `nth`) or a component's props, state or hooks. If the only way to reach an element is one of these, stop and report that the element has no accessible name (a production fix, not a test workaround).
   One exception: a `hidden` `<input type="file">` opened by a button (the Upload button of `AvatarCard`) has no role or name to query. Reach it by its type in one small function at the top of the file, `document.querySelector<HTMLInputElement>('input[type="file"]')`, then `await user.upload(input, file)`; report the missing name as a production fix to consider (an `aria-label` on the input, or a `<label>` around the button). That the button opens the file picker is checked with `vi.spyOn(HTMLInputElement.prototype, 'click')` (jsdom shows no dialog).
3. A label that wraps its `<select>` repeats every option text: use `getByRole('combobox', { name: t('…') })`. Selects are changed with `user.selectOptions(select, 'Electronics')` **by value** (the enum value), never by the visible label.
4. Several elements with the same name (a "Remove" button per row): give each test only the rows it needs (one row → one button), or scope with `within(...)` on an element that has an accessible name (`getByRole('listitem', { name })`, `getByRole('region', { name })`). Never an index into the list, never `closest(...)`. If the rows have no accessible name and the test needs several, report it.
   A `<select>` with no name of its own (its `<label>` has an empty text, like the `SelectField label=""` filters of `BrowsePage`) inside a `<fieldset>`: scope by the `group` its legend names, `within(screen.getByRole('group', { name: t('listings.browse.category') })).getByRole('combobox')`, in a small function at the top of the file. Report the missing name as a production fix to consider (an `aria-label`, or the select tied to the legend).
5. Interact only through `user-event`: `const { user } = renderPage(...)`, then `await user.click`, `await user.type`, `await user.selectOptions`, `await user.upload`, `await user.keyboard`. Never `fireEvent`, never call an `onClick` prop.
   One exception: user-event cannot move an `<input type="range">`, so a slider is moved with `fireEvent.change(slider, { target: { value: '2' } })` (the value as a string), the slider found by its label (`getByLabelText(t('…'))`). Nothing else uses `fireEvent`.
6. Something that appears after an answer: `await screen.findBy…`. Something that must disappear: `await waitForElementToBeRemoved(() => screen.queryBy…)` or a `findBy` on what replaces it. Something absent: `expect(screen.queryBy…(…)).not.toBeInTheDocument()`. `waitFor` only around an `expect`, never around an action.
7. Prefer user-facing matchers: `toBeVisible`, `toHaveValue`, `toBeDisabled`, `toHaveAccessibleName`, `toHaveAttribute('href', '/listings/l-1')` for a link's target.

## Time
- Never depend on the real clock or on real waiting. A component with a delay (`setTimeout`/`setInterval`: the price suggestion debounce, the member search typing delay, the 2FA resend countdown, polling) is rendered with `fakeTimers: true` and moved with `await act(() => vi.advanceTimersByTimeAsync(ms))` (the delay's constant, imported when the module exports it).
- A text that depends on "now" (relative times, expiry): `vi.useFakeTimers({ shouldAdvanceTime: true })` and `vi.setSystemTime(new Date('2026-01-01T10:00:00Z'))` before rendering, with every date in the data written as a literal ISO string.
- The setup puts the real timers back after each test; a test never calls `vi.useRealTimers()` itself.

## Naming
- File: `<Name>.test.tsx` for a component/page/hook, `<name>.test.ts` for a module, next to the file under test.
- One `describe('<ComponentOrModule>')` per file, the exported name (`describe('MyFavoritesPage')`, `describe('formatUntil')`). A module that exports several things gets one `describe` with the module's file name (`errors.ts` exports `ApiError`, `toApiError` and `networkError` → `describe('errors')`; `client.ts` → `describe('client')`). No nested `describe`.
- Test: `it('given <state> when <action> then <expected>')`, one plain sentence in lower case, like the backend `Given_<state>_When_<action>_Then_<expected>` and the e2e titles. Example: `it('given a saved listing when the member removes it then shows the empty state')`. No `test(...)`, no `it.each` titles without `given … when … then …` (`it.each` is allowed, its title uses `$name` placeholders and keeps the three parts).

## Rules
| # | Rule | Why |
|---|---|---|
| 1 | Arrange, Act, Assert, one blank line between the blocks, no `// Arrange` comments. Copy the layout of the example. | Same shape as the .NET and e2e tests. |
| 2 | One behaviour per test, at least one `expect` on what the user sees (or, for a plain module, on what the function returns). | A failing title says what broke. |
| 3 | No logic in tests: no `if`, `switch`, loops, `try/catch`, ternaries. Variants go in `it.each`. | A test with branches can pass for the wrong reason. |
| 4 | Test behaviour, never structure: no snapshot tests (`toMatchSnapshot`, `toMatchInlineSnapshot`), no assertions on CSS classes, markup shape, props, state, hook calls or render counts. Only when the run's prompt asks for a CSS class by name (a visual state, like a dimmed disabled slider), assert it with `toHaveClass` on the element reached by its role or label, or on that control's own label (`getByLabelText<HTMLInputElement>(…).labels?.[0]`), never through `parentElement`/`closest`, next to the user-facing check (`toBeDisabled`); the `PROMPTS.md` entry records it under **Problems seen**. | Refactors and splits must not break tests; snapshots pass anything once accepted. |
| 5 | Never test third-party code: React, React Router, Leaflet/react-leaflet, Testing Library, the browser. Test our code's use of it (the link goes to our URL, our page shows our text). | Their own suites cover them. |
| 6 | No real network, ever: the API layer is replaced as in "Mocking the API"; an unexpected request fails the test. | Unit tests run without the API, in CI, in milliseconds. |
| 7 | Tests are independent and in any order: no shared mutable variables between tests, every test builds its data and its answers (constants that are never changed are fine). No `beforeAll`. | Same rule as the backend skills. |
| 8 | Cover every branch of the target file: success, every error the page handles (each `ApiError` code it maps, the fallback message, the network error), empty, loading, every conditional text, disabled/enabled states, every role (visitor, Student, Admin) the file distinguishes. | 100% branches is the target, and each branch is something a user can see. |
| 9 | A branch the user cannot reach (dead code, a defensive check) is reported, not covered by forcing internals and not hidden with `/* v8 ignore */`. | Coverage must mean behaviour. |
| 10 | Never change production code to make a test pass or to make an element reachable; report it (missing label, missing role, dead branch). | Same rule as the other test skills. |
| 11 | The frontend lint rules apply to tests: `npm run lint` (oxlint: `react`, `typescript`, `oxc` plugins, `react/rules-of-hooks`, `react/only-export-components`, and ESLint) has no new warning or error, and no `oxlint-disable` comment. | CI runs lint on `src/`, tests included. |
| 12 | The tests type-check (`npm run typecheck`): no `any`, no `@ts-ignore`/`@ts-expect-error`, no `as unknown as`, no non-null `!` on a query result (use `getBy…`, which throws). | `tsc -b` covers `src/**`. |
| 13 | An arrange block used by two or more tests goes in a small function at the top of the file (`function savedListing(overrides?: Partial<MyFavoriteItem>)`); never repeat 8+ identical lines in several tests. | SonarCloud counts duplicated lines on new code. |
| 14 | If tests already exist for the file, keep them and add only what is missing for the current code; never rewrite or rename a passing test. | Same rule as the backend skills. |
| 15 | Every run starts in a new Claude Code session, so that the current version of this file is read and not an older context. | Same rule as the other skills. |

## Coverage
- Run the whole suite first: `npm test` (from `frontend/`), all green.
- Then the coverage of the target files only, with the 100% thresholds:
  `npm run test:coverage -- --coverage.include=src/features/favorites/MyFavoritesPage.tsx --coverage.thresholds.100`
  (one `--coverage.include=<file>` per target file). Check in the text report that only the target files are listed and that `% Stmts`, `% Branch`, `% Funcs` and `% Lines` are 100 for each.
- The text report leaves out the files that are fully covered, so a file at 100% does not show in the table. Add `--coverage.reporter=text --coverage.reporter=json-summary` to the command and read each target file's `statements`, `branches`, `functions` and `lines` `pct` from `frontend/coverage/coverage-summary.json`.
- A run's prompt may relax the 100% rule for a given file (for example "behaviour tests of the main flows only, full coverage is NOT required for this file"). Then that file gets the tests the prompt asks for, its coverage is still reported (with what is not covered), and the 100% rule keeps applying to every other target file. The `PROMPTS.md` entry must say so in a **Note:** line after **Skill version**, naming each relaxed file. When a relaxed file stays below 100% because a branch cannot be reached by the user (rule 9), the **Result** names each such branch by file and line, with why it is unreachable (`AvatarCard.tsx` line 120: `if (!picked) return` in `save()`, Save only renders while a photo is picked), and says whether 100% of the file is reachable.
- When a file is below 100%, read the uncovered lines in the report, add tests for exactly those lines (each one a behaviour the user can see, rule 8), and run again. If the same kind of gap repeats, report it as a rule for the next version of this file.
- `frontend/coverage/` is only for reading locally and is git-ignored; never commit it.

## Never do
- Never change `src/` outside the new `*.test.ts(x)` files and, on the first run only, `src/test/` (see "First run only"). Never change `vitest.config.ts` (except removing `passWithNoTests` on the first run), `package.json`, `.oxlintrc.json`, the tsconfigs, the CI workflows, `e2e/`, `tests/`, `README.md` or `.claude/skills/` (this skill included). If something here is wrong or missing, stop and report it.
- Never install a package.
- Never use snapshots, `data-testid`, `fireEvent` (except `fireEvent.change` on a range input, Selectors 5), `container.querySelector` (except the hidden file input, Selectors 2), `act` around a user-event call, `vi.mock` of our own components or hooks, real timers for a delay, or real network.
- Never use `it.only`/`describe.only`, and never leave `it.skip`/`it.todo`.
- Never `console.log` in a test; never silence `console.error` to hide a React warning (an `act` warning means a test ends before the page settled: await what the user waits for).
- Never commit or push; report the results.

## Example: `src/features/favorites/MyFavoritesPage.test.tsx`
```tsx
import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, STUDENT, t } from '../../test/render'
import type { GetMyFavoritesResponse, MyFavoriteItem } from '../listings/publicTypes'
import { MyFavoritesPage } from './MyFavoritesPage'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const FIRST_PAGE = '/members/me/favorites?page=1&pageSize=10'
const CATEGORIES = { items: [], count: 0 }
const FAVORITE: MyFavoriteItem = {
  listingId: 'l-1',
  title: 'Algebra liniară, ediția a 3-a',
  category: 'Textbook',
  condition: 'Good',
  price: 25,
  status: 'Active',
  favoritedAt: '2026-01-01T10:00:00Z',
}

function favorites(items: MyFavoriteItem[]): GetMyFavoritesResponse {
  return { items, count: items.length, totalCount: items.length, page: 1, pageSize: 10 }
}

function openPage() {
  return renderPage(<MyFavoritesPage />, { route: '/my/favorites', member: STUDENT })
}

describe('MyFavoritesPage', () => {
  it('given a saved listing when the page opens then links its title to the listing', async () => {
    answer('get', { '/categories': CATEGORIES, [FIRST_PAGE]: favorites([FAVORITE]) })

    openPage()

    expect(await screen.findByRole('link', { name: FAVORITE.title })).toHaveAttribute('href', '/listings/l-1')
  })

  it('given no saved listing when the page opens then shows the empty state', async () => {
    answer('get', { '/categories': CATEGORIES, [FIRST_PAGE]: favorites([]) })

    openPage()

    expect(await screen.findByText(t('favorites.emptyTitle'))).toBeVisible()
  })

  it('given a saved listing when the member removes it then deletes it and shows the empty state', async () => {
    answer('get', { '/categories': CATEGORIES, [FIRST_PAGE]: favorites([FAVORITE]) })
    answer('delete', { '/members/me/favorites/l-1': undefined })
    const { user } = openPage()
    const remove = await screen.findByRole('button', { name: t('favorites.remove') })

    answer('get', { '/categories': CATEGORIES, [FIRST_PAGE]: favorites([]) })
    await user.click(remove)

    expect(await screen.findByText(t('favorites.emptyTitle'))).toBeVisible()
    expect(api.delete).toHaveBeenCalledWith('/members/me/favorites/l-1')
  })

  it('given the API is unreachable when the page opens then shows the network error', async () => {
    answer('get', { '/categories': CATEGORIES, [FIRST_PAGE]: new ApiError(0, 'Network.Unreachable', 'unreachable') })

    openPage()

    expect(await screen.findByRole('alert')).toHaveTextContent(t('error.Network.Unreachable'))
  })
})
```
In the third test, the second `answer('get', …)` is the server after the delete: the page loads the list again, and now it is empty. It sits in the Act block, right before the click that causes it.

## PROMPTS.md
Every run is logged in the repository's `PROMPTS.md`, in the section `## frontend-unit-testing` (the first run adds it at the end of the file, with one line saying who wrote and runs the skill and what it generates, like `## e2e-testing`). Follow the "Format" at the top of `PROMPTS.md`:
```
### Run <n>, skill v<x> (Feature: <feature>)

- **Prompt:** the exact prompt, first message and every follow-up of the same run
- **Skill version:** v<x>, commit <hash of the last commit that changed this SKILL.md> (`git log -1 --format=%h -- .claude/skills/frontend-unit-testing/SKILL.md`; "not committed yet" when it is not)
- **Result:** files created or changed, number of tests, `npm test`, coverage of each target file (lines / branches), lint, typecheck
- **Problems seen (bad output):** what was wrong, with an excerpt of the generated test (or "none")
- **Change to SKILL.md (v<x> → v<y>) and why:** a table `| # | v<x> (before) | v<y> (after) | Why |` (or "none")
- **Commits:** _filled in by Carina_
```
- The run writes this entry itself, under its own section only, and leaves the **Commits** line exactly as above: the commits are made by hand after the run.
- If the run's prompt says not to edit `PROMPTS.md`, the run writes nothing there and gives the complete entry at the end of its report instead.
- A change to this skill without a run gets a **Skill update v<x> → v<y>** entry (`| What | Before | After |`, the reason, who made it, Commits filled in by hand), as the Format says.

## Check after generating
- `npm test` passes, twice in a row (no flaky test, no order dependence).
- The coverage command above shows 100% statements, branches, functions and lines for every target file (read from `coverage-summary.json` for the files the text report leaves out), except a file the prompt relaxed.
- `npm run lint` has no new warning or error (the older warning in `features/pickup-points/distance.ts` does not count).
- `npm run typecheck` passes.
- No `act(...)` warning and no React error in the test output.
- `git status` (read-only) shows changes only in the new `*.test.ts(x)` files, `PROMPTS.md` and, on the first run, `src/test/` and `vitest.config.ts`.

## Expected output
Report, in this order:
1. The files created or changed, one per line.
2. The tests, as a table: file, test title, what it checks.
3. Coverage per target file: statements, branches, functions, lines (from the text report).
4. The results: `npm test` (both runs: passed / failed / duration), lint, typecheck.
5. Anything that could not be tested without changing production code (missing accessible name, unreachable branch), with file and line.
6. Anything in this skill that was wrong or missing, as a list for the next version (never fixed in the skill by the run itself).
7. The `PROMPTS.md` entry, or a note that it was written there.
