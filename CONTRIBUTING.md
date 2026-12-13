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
- That includes the CQRS handlers (`HandleAsync`) and the static endpoint methods mapped with `MapGet`/`MapPost`/...: the endpoint method is `HandleAsync`, not `Handle`.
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

## Documented exceptions

These names break a rule above on purpose. A review tool that flags them is a false positive; do not rename them.

| where | name | rule it seems to break | why it stays |
|---|---|---|---|
| `ml/CampusMarket.ML.Training/Evaluation/Baselines.cs`, `ml/CampusMarket.ML.Training/Evaluation/ExternalEvaluation.cs` | `bool PredictedLabel` | booleans start with `Is`/`Has`/`Can` | `PredictedLabel` is the output column of the ML.NET binary trainers, and ML.NET binds it by property name. A rename gives an unbound column at run time (`CreatePredictionEngine` / `CreateEnumerable` throws). It is the standard ML.NET name. |
| `frontend/src/features/pickup-points/PickupPointMap.tsx` | `FitBounds`, `ClickHandler`, `Recenter` | local functions use `camelCase` | They are React components (react-leaflet children that call `useMap` / `useMapEvents`), used as `<FitBounds />`. React requires a capital first letter: `<clickHandler />` would be rendered as an unknown DOM element. |
| `src/CampusMarket.Api/Infrastructure/ML/Versions/ActiveModelRegistry.cs`, `private sealed class Slot` | `public ActiveModel? Active;`, `public CancellationTokenSource Reload = new();` | no public mutable fields, use properties | `Volatile.Read(ref …)`, `Volatile.Write(ref …)` and `Interlocked.Exchange(ref …)` need a `ref` to a field, and a property cannot be passed by `ref`. The class is private to the registry, so the fields are not visible outside it. |
| `src/CampusMarket.Api/Common/Translation/ITranslator.cs` | `bool IsAvailable => true;` | flagged as a local without `_` / camelCase | It is not a local: it is a public default interface property (C# 8), `PascalCase` with an `Is` prefix, so it follows the rules. `UnavailableTranslator` overrides it and `TranslationBackfillService` reads it. |
