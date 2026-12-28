# Contributing to CampusMarket

This file holds the naming and code conventions of the team. The README links here; the skills in `.claude/skills/` (folder layout, CQRS names, test names) and `REVIEW.md` (earlier review decisions) still apply.

## C# (API, ML, tests)

### Casing

- Types, methods, properties, events, enum values and namespaces use `PascalCase`: `PublishListingHandler`, `GetByIdAsync`, `CreatedAt`.
- `const` and `static readonly` fields use `PascalCase`: `Now`, `CreatedAt`, `InvalidCredentials`.
- Private instance fields use `_camelCase`: `_reservations`, `_hasher`, `_sendHsts`. Decided in week 5, because code review v3 and v5 disagreed on the `_` (`REVIEW.md`, row 14).
- Constructor parameters, including primary constructor parameters (`repository` in `RegisterHandler`), local variables and method parameters use `camelCase` without `_`.
- Interfaces start with `I`: `IListingRepository`, `ITranslator`.
- When EF Core uses a field by name (`HasField("_reservations")`), rename the string together with the field: a wrong name still builds, but fails at runtime.

### Async methods

- Every method that returns `Task`, `Task<T>`, `ValueTask` or `IAsyncEnumerable<T>` ends in `Async`: `GetByIdAsync`, `SaveChangesAsync`, `ReadAllAsync`.
- That includes the CQRS handlers (`HandleAsync`) and the static endpoint methods mapped with `MapGet`/`MapPost`/...: the endpoint method is `HandleAsync`, not `Handle`. The rule is pinned by an architecture test (`tests/CampusMarket.ArchitectureTests/EndpointMethodNameTests.cs`): it fails if a class ending in `Endpoint` under `CampusMarket.Api.Features` has a declared method named `Handle`, or an async method whose name does not end in `Async`. One synchronous exception is listed in `SyncHandleExceptions` and kept pinned by a canary: `StreamMyEventsEndpoint.Handle` returns a `ServerSentEventsResult<LiveEvent>` synchronously (the stream itself is the `IAsyncEnumerable` inside the result), so `Async` would be a wrong name. Any other synchronous `Endpoint.Handle` is a violation.
- Framework methods whose name is fixed by the framework keep that name (`InvokeAsync` of a middleware, `ExecuteAsync` of a `BackgroundService`, xUnit's `InitializeAsync`/`DisposeAsync`).

### Booleans

- Boolean properties, fields and locals read as a yes/no question and start with `Is`, `Has` or `Can`: `IsAdmin`, `IsPending`, `IsAutomatic`, `IsTwoFactorEnabled`, `IsBackgroundEnabled`.
- When the name is a contract someone else relies on, the C# name follows the rule and the outside name is kept with an attribute or a mapping:
  - configuration key: `[ConfigurationKeyName("BackgroundEnabled")] public bool IsBackgroundEnabled` (the key stays `Translation:BackgroundEnabled`);
  - EF Core column: `builder.Property(m => m.IsTwoFactorEnabled).HasColumnName("TwoFactorEnabled")` (no migration, no data change);
  - JSON field: the response record keeps the field name the frontend reads (`GetMyProfileResponse.TwoFactorEnabled` → `twoFactorEnabled`), or uses `[property: JsonPropertyName("...")]`.
- A rename of a mapped property must leave `dotnet ef migrations has-pending-model-changes` (from `src/CampusMarket.Api`) with no changes.

### Names and files

- Names are descriptive and spelled out: `listing`, `member`, `reservation`. No `l`, `m`, `x`, `tmp`, `res`, `obj`.
- Short names are allowed only for these well-known cases, used the same way across the codebase:
  - `ct` for a `CancellationToken` parameter;
  - `id` for an identifier (`Guid id` of a route or a method);
  - `ex` for the exception in a `catch (… ex)`;
  - `db` for a `DbContext` (`CampusMarketDbContext db`);
  - lambda parameters: `m => m.Email`, `(a, b) => a.CreatedAt.CompareTo(b.CreatedAt)`;
  - loop counters: `for (var i = 0; i < count; i++)`, nested `j`.
- One public type per file, and the file name is the name of its main type: `PublishListingHandler.cs` contains `PublishListingHandler`. A response record and the item records it is made of may share the response's file (`GetAuditLogResponse.cs` with `AuditLogItem`).
- CQRS names follow the `cqrs` skill: `<UseCase>Command` / `<UseCase>Query`, `<UseCase>Handler`, `<UseCase>Endpoint`, `<UseCase>Response`.
- Test names follow `Given_<state>_When_<action>_Then_<result>` (see the `unit-testing` and `integration-testing` skills).

## TypeScript / React (frontend)

- Variables, functions, parameters and object properties use `camelCase`: `listingId`, `formatPrice`, `onSubmit`.
- Components use `PascalCase`, both exported ones and components local to a file: `ListingCard`, `FitBounds`. The file of an exported component has the component's name: `ListingCard.tsx`.
- Types and interfaces use `PascalCase`: `ListingSummary`, `MapMarker`.
- Only hooks start with `use` (`useAuth`, `useMyConversations`), and every function that calls a hook is a hook or a component. A plain function never starts with `use`.
- Booleans start with `is`, `has` or `can`: `isActive`, `isBuyer`, `isPromoted`, `canUseCategory`. A field that is part of an API response keeps the name the API sends (`twoFactorEnabled`).
- Names are descriptive; short names are allowed only for lambda parameters (`items.map((l) => l.id)`) and loop counters (`i`, `j`).

## Vertical slices

The API is organized by use case under `src/CampusMarket.Api/Features/<Aggregate>/<UseCase>/`, not by technical layer. One folder per use case holds everything the slice needs and nothing more: no shared "Controllers", "Services" or "DTOs" folders. The `cqrs` skill is the generator; this section is the rule the skill encodes.

### Folder layout

One folder per use case, named after it (`PublishListing`, `GetMembers`, `ReserveListing`). The folder contains:

| file | required? | holds |
|---|---|---|
| `<UseCase>Endpoint.cs` | yes | the static endpoint class with `Map(RouteGroupBuilder)` and `HandleAsync(...)`; calls `.RequireAuthorization(...)` and `.WithName(...)` on the mapped route |
| `<UseCase>Command.cs` or `<UseCase>Query.cs` | yes | the input record passed to the handler (one file per slice, never both) |
| `<UseCase>Handler.cs` | yes | sealed class implementing `ICommandHandler<,>` or `IQueryHandler<,>`; one `HandleAsync` method, returns `Result<T>` |
| `<UseCase>Request.cs` | optional | an `[AsParameters]` record for query-string or route inputs (`GetMembersRequest`), when the raw HTTP shape is different from the command/query |
| `<UseCase>Response.cs` | optional | the response record and the item records it is made of (one file is allowed to carry both, e.g. `GetAuditLogResponse` with `AuditLogItem`) |

Names follow the pattern `<UseCase>` + role (`PublishListingCommand`, `PublishListingHandler`, `PublishListingEndpoint`). One public type per file; see the N-CS-14 note in "Names and files" above.

### Rules enforced by architecture tests

`tests/CampusMarket.ArchitectureTests/` pins the dependency direction. Breaking one of these fails the build (`dotnet test`).

- **`Features` does not depend on `Infrastructure`** (`FeatureTests`). A slice talks to the outside world through the interfaces it declares (`IListingRepository`, `IUnitOfWork`, `ITranslator`, ...), never through `DbContext`, `HttpClient`, Stripe clients or an S3 SDK directly.
- **`Endpoint` classes do not depend on `Infrastructure`, `Microsoft.EntityFrameworkCore`, or repositories/`IUnitOfWork`** (`EndpointTests`). An endpoint parses the HTTP input, resolves the command/query handler through DI, and maps `Result<T>` to a typed result; it never queries the database. All data access goes through the handler.
- **Query handlers (`Get*Handler`) do not depend on `IUnitOfWork`** (`HandlerTests`). A query reads; a command writes. A query that needs `IUnitOfWork` is a command in disguise and should be renamed.
- **Every `*Handler` class is `sealed`** (`HandlerTests`). Handlers are not meant to be inherited from; the hand-written fakes in the unit tests substitute for the collaborators, not for the handler itself.
- **Endpoint async methods end in `Async`, and `Handle` is not allowed** (`EndpointMethodNameTests`, see "Async methods" above). The one synchronous exception (`StreamMyEventsEndpoint`) is pinned by a canary.

### What a slice does not hold

- No controller base class, no `MediatR` pipeline, no behaviours: handlers are plain classes resolved from DI. "CQRS" here means hand-written `ICommandHandler<,>` / `IQueryHandler<,>` only.
- No cross-slice `*Service` with business logic. A rule that is used by more than one slice goes on the domain entity (`Member.RecordFailedLogin`, `Listing.Publish`) or in `Domain/`. A reusable piece of HTTP glue (`ProblemDetails` mapping, `RefreshTokenCookie`) goes in `Common/` and is shared by composition, not inheritance.
- No shared DTOs. Each slice owns its request and its response. Two slices that look identical today are still separate; a shared contract couples them to each other and fights the vertical cut.
- No direct EF Core calls in the endpoint or the handler. The handler takes `IListingRepository` / `IMemberRepository` / `IUnitOfWork`; the EF implementation lives in `Infrastructure/Persistence/`.

A useful example to copy from: `src/CampusMarket.Api/Features/Listings/PublishListing/` (three files, `Command` + `Endpoint` + `Handler`).

## Documented exceptions

These names break a rule above on purpose. A review tool that flags them is a false positive; do not rename them.

| where | name | rule it seems to break | why it stays |
|---|---|---|---|
| `ml/CampusMarket.ML.Training/Evaluation/Baselines.cs`, `ml/CampusMarket.ML.Training/Evaluation/ExternalEvaluation.cs` | `bool PredictedLabel` | booleans start with `Is`/`Has`/`Can` | `PredictedLabel` is the output column of the ML.NET binary trainers, and ML.NET binds it by property name. A rename gives an unbound column at run time (`CreatePredictionEngine` / `CreateEnumerable` throws). It is the standard ML.NET name. |
| `frontend/src/features/pickup-points/PickupPointMap.tsx` | `FitBounds`, `ClickHandler`, `Recenter` | local functions use `camelCase` | They are React components (react-leaflet children that call `useMap` / `useMapEvents`), used as `<FitBounds />`. React requires a capital first letter: `<clickHandler />` would be rendered as an unknown DOM element. |
| `src/CampusMarket.Api/Infrastructure/ML/Versions/ActiveModelRegistry.cs`, `private sealed class Slot` | `public ActiveModel? Active;`, `public CancellationTokenSource Reload = new();` | no public mutable fields, use properties | `Volatile.Read(ref …)`, `Volatile.Write(ref …)` and `Interlocked.Exchange(ref …)` need a `ref` to a field, and a property cannot be passed by `ref`. The class is private to the registry, so the fields are not visible outside it. |
| `src/CampusMarket.Api/Common/Translation/ITranslator.cs` | `bool IsAvailable => true;` | flagged as a local without `_` / camelCase | It is not a local: it is a public default interface property (C# 8), `PascalCase` with an `Is` prefix, so it follows the rules. `UnavailableTranslator` overrides it and `TranslationBackfillService` reads it. |

## Code smells: documented decisions

A smells review flagged these groups. They stay as they are on purpose (intentional) or the rule does not apply to them (false positive). Do not "fix" them without reading the last column. One row per group, not per line.

| rule | where | why | what would break |
|---|---|---|---|
| S-CS-CONSOLE (intentional) | `ml/CampusMarket.ML.DatasetGenerator/Program.cs`, `ml/CampusMarket.ML.Training/` (`Program.cs`, `Evaluation/ExternalEvaluation.cs`, `Evaluation/FeedbackEvaluation.cs`, `MessageSpamTraining.cs`, `PhotoPrompts.cs`), `ml/CampusMarket.ML.Retrainer/Program.cs`; none in `src/` | They are CLI tools and stdout is their product: Markdown tables that are pasted into `docs/ml/*.md` and `ML.md`, and the dataset SHA-256 that developers compare with CI. The ML projects do not use `Microsoft.Extensions.Logging`; `ILogger` would add a dependency and prefix every table line. CI (`ml.yml`, `retrain.yml`) reads only exit codes and the JSON sidecars, never stdout. | `RetrainerConsoleTests` (asserts `Run {id}: Succeeded.` and `Run {id} marked Failed.`) and `FeedbackEvaluationTests` (asserts the `=== Feedback evaluation … ===` header, the `\| n \| MAE (lei) \| R² \|` table and `Feedback rows: 0, nothing to evaluate.`) fail; the model-card tables and the dataset hash are no longer printed. |
| S-CS-SERVICELOCATOR (false positive) | DI factory lambdas `services.AddX(sp => …)` and startup code: `CampusMarketSetup*.cs`, `*ServiceCollectionExtensions.cs` in `Infrastructure/ML`, `Infrastructure/ML/Retraining`, `Infrastructure/Search`, and the console host root in `ml/CampusMarket.ML.Retrainer/Program.cs` | This is the composition root, where resolving from `IServiceProvider` is how DI is set up. It is not service location. | Nothing to change. |
| S-CS-SERVICELOCATOR (intentional) | Singletons and hosted services that take `IServiceScopeFactory` and resolve scoped services inside a scope: `ListingExpiryService`, `ReservationExpiryService`, `SavedSearchAlertService`, `WeeklyDigestService`, `TranslationBackfillService`, `TranslationService`, `ImageGenerationService`, `ListingIndexService`, `PeriodicIndexing`, `ActiveModelRegistry`, `ModelVersionStartup`, `RetrainingRunner.RunWork`; also `Common/Http/RefreshTokenCookie.cs` (static helper over `HttpContext`) | The documented pattern for "consuming a scoped service in a background task": DbContext, repositories and handlers are scoped, and one scope per run or per item keeps the DbContext lifetime short. `GetRequiredService` anywhere else is a real finding. | Constructor injection makes a captive dependency: `ValidateScopes` (Development) throws at startup with "Cannot consume scoped service … from singleton", and in production one DbContext would live for the whole process. |
| S-CS-CATCHALL (intentional) | Boundaries that log and continue: hosted-service loops (`PeriodicExpiryService`, `TranslationBackfillService`, `ListingIndexService`, `PeriodicIndexing`, `InProcessRetrainingService`), per-item loops (`TranslationService`, `ImageGenerationService`, `ListingPhotoIndexer`), startup (`ModelVersionStartup`, `InProcessRetrainingService`), the run boundary in `RetrainingRunner`, best-effort emails after a committed state change (`ExpireListingsHandler`, `LiftSuspensionHandler`, `SuspendMemberHandler`, `SendWeeklyDigestsHandler`), the price suggestion in `ConfirmSaleHandler`, and search degradation (`DuplicateListingFinder`, `PgClipTitleSearch`, `PgPhotoSemanticSearch`, `SemanticListingSearch`) | Every one of them logs the exception. One failed item, email, model or vector must not stop the service, undo committed work or break the search; the implementations behind them (SMTP/Brevo, ONNX, Npgsql/pgvector, local/S3) throw many unrelated types. | An unexpected exception escapes `ExecuteAsync` and, with the default `BackgroundServiceExceptionBehavior.StopHost`, stops the whole API; a search request returns 500 instead of the keyword results; a sale or suspension fails because an email or the price model failed. |
| S-CS-CATCHALL (false positive) | `CloudflareImageGenerator`, `CloudflarePromptWriter`, `OllamaImageGenerator`, `MlModelCatalog`, `GitHubActionsRetrainingExecutor`, `DeepLTranslator`, `ActivateModelVersionHandler`, `TrainingThread` | The analyzer matches `catch (Exception ex)` textually, but these already have a `when (…)` filter for specific types, or rethrow (`throw;` after compensating), or hand the exception to a `TaskCompletionSource` whose caller rethrows it. | Nothing to change. |
| S-CS-GCCOLLECT (intentional) | `src/CampusMarket.Api/Infrastructure/ML/Retraining/RetrainingRunner.cs`, `finally` of the run (added in `cf2b55bf`) | In-process mode runs the training inside the API, which is deployed on Render's free plan with a small RAM limit. A training allocates a few hundred MB of short-lived arrays; a compacting full GC after the run makes the working set drop back. It is not related to the CI OOM fix (`e62246d7`, `dotnet test -m:1`). | No test or function breaks, but the API keeps its peak memory after a retraining and the host can kill it. |
| S-REACT-CLASS (intentional) | `frontend/src/app/ErrorBoundary.tsx`, `ChunkErrorBoundary` in `frontend/src/app/LazyPage.tsx` | Error boundaries need `getDerivedStateFromError` / `componentDidCatch`, which have no hook API in React; `react-error-boundary` is not a dependency. `ChunkErrorBoundary` rethrows anything that is not a `ChunkLoadError`. | A render error, or a lazy chunk that fails to load after a deploy, blanks the whole app. |
| S-REACT-EFFECTDEPS (intentional) | `frontend/src/features/listings/PhotoPicker.tsx`, `useLiveEvents` in `frontend/src/features/live/LiveEventsContext.ts` | Latest-ref pattern: an effect with no deps array copies the newest prop into a ref after each render, and a second effect with stable deps reads the ref. | PhotoPicker: with `[photos]` the cleanup revokes previews still on screen (broken thumbnails); without the sync effect unmount frees only the first photos (blob URL leak). `useLiveEvents`: with `[onEvent]` the SSE listener unsubscribes and resubscribes on every render, because callers pass inline lambdas. |
| S-TS-NONNULL (intentional) | `frontend/src/main.tsx`, `document.getElementById('root')!` | Vite scaffold idiom: `#root` is static in `frontend/index.html`. | Nothing: without `#root` the app cannot start either way. |
| S-REACT-KEYINDEX (false positive, no longer applies) | flagged as `MetricsPage.tsx` ~245 | `MetricsPage` was split into `features/admin-ml/` (`93aff197`). The list is now `RouteText` in `MetricsCommon.tsx`, with the key `` `${i}:${part}` `` over `route.split('/')`, an immutable list that never reorders (comment at the site). | Nothing to change. |
| S-TS-PARAMS (false positive, no longer applies) | `load-tests/lib/campus.js`, `summarize(name, data, vus, durationSeconds, trendNames)` | It has 5 parameters (and always had), below the 7 threshold; its 4 callers pass the k6 `handleSummary` data. | Nothing to change. |
| ESLint version (intentional) | `frontend/package.json`: `eslint` and `@eslint/js` stay on 9.39.5 | `eslint-plugin-jsx-a11y` has no ESLint 10 support yet (upstream PRs #1079 / #1081). Revisit when it ships. The fork `eslint-plugin-jsx-a11y-x` was considered and rejected (0.x, rule renames). | `npm install` fails on the plugin's `eslint` peer range (`^9` at most). |
