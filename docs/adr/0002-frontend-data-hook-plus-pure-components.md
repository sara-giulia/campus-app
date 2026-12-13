# ADR 0002: Frontend pages are split into a data hook and pure presentation components

- Status: accepted
- Date: 2026-12-13

## Context

Several pages of `frontend/src/` had grown to 400–700 lines in a single `*.tsx`
file, mixing API calls, derived state, URL parsing, event handlers and the whole
render tree. Tests of these pages had to mount the full component with a mocked
API client, which made every behaviour test slow, every broken assertion noisy
(unrelated subtrees in the diff) and every follow-up refactor risky.

The week set a goal of one file per public type (code-review rule N-CS-14) and
"a component does one thing". Starting from `BrowsePage` (PR for commit
`198b5778`), we split pages the same way, one after the other:

- `BrowsePage` → `useBrowseSearch` hook + `BrowseHero`, `BrowseFilters`, `BrowseResults` (`198b5778`)
- `ListingPage` → `useListingData` / `useListingTranslation` / `useListingActions` hooks + per-role cards (`9dfb2556`)
- `ConversationPane` → `useConversation` hook + `ConversationHeader`, `ConversationTimeline`, `ConversationComposer` (`aff9e431`)
- `MessagesPage` → `useMyConversations` hook + sidebar list, list item (`487a5c6e`, after the first pass in `d71500e3`)
- `MyReservationsPage` → hook + row and thumbnail components (`d768d7c2`)
- `AuditLogPage` → hook + filters, results, per-entry views (`6bcabd7c`)
- `SearchByPhotoPage` → hook + dropzone and results (`8e46851a`)
- `PickupLocationSection` → hook + toggle, official, custom (`d7e57f86`)
- `MyListingsPage` → row, sections, hooks (`19839a3f`)
- `MetricsPage` → table, cards, ml components (`93aff197`)

The pattern that came out of these ten splits is consistent enough to be worth
pinning as an ADR, so the next page follows the same shape without a second
review arguing the structure again.

## Decision

Any page or section complex enough to need its own API calls, URL state or
derived lists is written as:

1. **One data hook** (`use<Thing>Data`, `use<Thing>`, `useMy<Thing>`, named by
   what it returns). The hook owns the `useEffect` / `useState` /
   `AbortController` plumbing, the API calls and the derived values. It
   returns plain data and a few callbacks; it renders nothing.
2. **One shell component** (`<Thing>Page`, `<Thing>Pane`) that calls the hook
   and composes the small components below. It passes props down; it holds no
   side-effectful state of its own.
3. **Pure presentation components**, one file each, receiving their data and
   their callbacks through props. They may hold UI-only local state (a form
   value, "expanded"), but never call the API client, read the auth context or
   touch `window.location` directly.

Example (`frontend/src/features/listings/`):
`useListingData` + `useListingTranslation` + `useListingActions` →
`ListingPage.tsx` → `ListingGallery`, `ListingBuyerActions`,
`ListingSellerActions`, `ListingRow`, ... (one `.tsx` per component).

### Rules

- A function that starts with `use` is a hook or a component (see
  CONTRIBUTING.md, "TypeScript / React"). A plain helper never starts with
  `use`.
- A presentation component does not import `api/client.ts`, `AuthContext`,
  `LanguageContext` or `useNavigate` unless the whole component is navigation
  UI (a `<Link>` wrapper). If it needs any of those, the call moves into the
  page's hook and the value is passed as a prop.
- The hook returns a plain object with named fields, not a tuple: adding a
  field is a non-breaking change, reordering a tuple is not.
- `AbortController` belongs in the hook's `useEffect` cleanup, so a route
  change cancels the in-flight request. The presentation component never
  owns an abort controller.
- One public type per file (N-CS-14); the file name is the component or
  hook name (`ListingGallery.tsx`, `useListingData.ts`).

## Consequences

**What gets easier.**

- Unit tests of a presentation component render it with plain props, no
  provider stack and no mocked API client. `ListingGallery.test.tsx`,
  `BrowsePage.test.tsx`, `ListingBuyerActions.test.tsx` are all ~50–150 lines
  because of this.
- A failing assertion points at one file, usually the one in the PR diff.
- Replacing a data source (SSE instead of polling, a new endpoint) changes
  one hook, not the render tree.

**What gets harder, and what we accept.**

- The folder has more files. We accept that, because the alternative (one
  700-line file) is what we moved away from on purpose. The
  `one-type-per-file` rule (N-CS-14) already pointed this way.
- A presentation component that grows a real need for the API client
  has to be lifted back up: either its page's hook grows one more field, or
  the component becomes a sub-page with its own hook. There is no third
  option (a `useX` called from the middle of a render tree): that would put
  effects back inside a presentation component.
- Prop drilling. For a page three components deep it is still shorter than
  a `useContext` detour; past three levels we add a small context scoped to
  that page, not a global one.

## When to revisit

- A component that is 100% presentational but keeps growing props: if the
  prop list passes ~8 fields and most of them travel together, group them
  into one prop object or lift a sub-hook out of the page's hook; do not
  merge them into the component.
- A page whose hook grows past ~200 lines: split the hook by concern
  (`useListingData` / `useListingTranslation` / `useListingActions` is the
  example), not the component.
- A piece of state that two sibling components share: raise it to the
  page's hook, not to a context.
