---
name: architecture-testing
description: Generates the CampusMarket architecture tests with NetArchTest.Rules and xUnit, in a separate test project that checks the dependency rules between Domain, Features, Infrastructure and the CQRS handlers. Use when adding or changing architecture rules, or when the architecture test project does not exist yet.
---

# Architecture testing skill for CampusMarket

## Goal
Create the project `tests/CampusMarket.ArchitectureTests` with one test per architecture rule below. The tests load the compiled `CampusMarket.Api` assembly and check its types with NetArchTest.Rules, or with plain reflection where NetArchTest cannot see what the rule is about (see "Plain reflection" below). Unit tests check behaviour; these tests check that the structure of the code follows the rules the team agreed on.

## Project facts (read the real files, do not guess)
- API project: `src/CampusMarket.Api`, root namespace `CampusMarket.Api`.
- Folders and namespaces: `Domain/` → `CampusMarket.Api.Domain`, `Features/` → `CampusMarket.Api.Features`, `Infrastructure/` → `CampusMarket.Api.Infrastructure`, `Common/` → `CampusMarket.Api.Common`.
- CQRS interfaces are in `Common/CQRS/`: open the folder and read their exact names before writing any rule (`IQueryHandler<TQuery, TResult>`, `ICommandHandler<TCommand, TResult>` and the marker interfaces).
- Repository interfaces are in `Domain/` (`IListingRepository`, `IMemberRepository`); `IUnitOfWork` is in `Domain/Common/`. The EF Core implementations and `CampusMarketDbContext` are in `Infrastructure/`.
- Every slice has one endpoint class named `<UseCase>Endpoint` (a `static class`) and one handler named `<UseCase>Handler`.
- Query handlers implement `IQueryHandler<,>`; command handlers implement `ICommandHandler<,>`.

## Project layout
```
tests/CampusMarket.ArchitectureTests/
  CampusMarket.ArchitectureTests.csproj
  ArchitectureTestBase.cs      # the API assembly, shared by all test classes
  DomainTests.cs
  EndpointTests.cs
  HandlerTests.cs
  FeatureTests.cs
  CommonTests.cs
  InfrastructureTests.cs
  MlTests.cs
  ValidationTests.cs           # rules 16–17, their canary tests and canary type
  EndpointMethodNameTests.cs   # rules 19–22 (plain reflection) and their canary tests
  EndpointMethodNameCanaries.cs  # canary endpoint classes, namespace CampusMarket.ArchitectureTests.EndpointMethodNameCanaries
```
- Namespace: `CampusMarket.ArchitectureTests`.
- `.csproj`: copy the structure of `tests/CampusMarket.UnitTests/CampusMarket.UnitTests.csproj`: `net11.0`, `Nullable` and `ImplicitUsings` enabled, `IsPackable` false, `<Using Include="Xunit" />` and `<Using Include="FluentAssertions" />`, `<FrameworkReference Include="Microsoft.AspNetCore.App" />` (the API is a web project, so the test project does not build without it), and a `ProjectReference` to `src/CampusMarket.Api/CampusMarket.Api.csproj`.
- Packages, with the same versions as `CampusMarket.UnitTests` where they overlap: `Microsoft.NET.Test.Sdk`, `xunit`, `xunit.runner.visualstudio`, `FluentAssertions` 7.2.0 (never 8), and `NetArchTest.Rules` (latest 1.3.x).
- Add the project to the solution: `dotnet sln add tests/CampusMarket.ArchitectureTests`. The CI already runs `dotnet test` on the whole solution, so nothing else is needed.

`ArchitectureTestBase.cs` exposes the assembly once:
```csharp
public abstract class ArchitectureTestBase
{
    protected static readonly Assembly ApiAssembly = typeof(CampusMarket.Api.Domain.Common.IUnitOfWork).Assembly;
}
```

## Rules to test (one test each)

| # | Class | Rule |
|---|---|---|
| 1 | `DomainTests` | Types in `CampusMarket.Api.Domain` have no dependency on `Microsoft.EntityFrameworkCore`. |
| 2 | `DomainTests` | Types in `CampusMarket.Api.Domain` have no dependency on `Microsoft.AspNetCore`. |
| 3 | `DomainTests` | Types in `CampusMarket.Api.Domain` have no dependency on `CampusMarket.Api.Infrastructure` or `CampusMarket.Api.Features`. |
| 4 | `EndpointTests` | Classes whose name ends with `Endpoint` have no dependency on `CampusMarket.Api.Infrastructure` (this covers `CampusMarketDbContext` and the EF repositories) nor on `Microsoft.EntityFrameworkCore`. |
| 5 | `EndpointTests` | Classes whose name ends with `Endpoint` have no dependency on `IListingRepository`, `IMemberRepository` or `IUnitOfWork` (use their full type names). |
| 6 | `HandlerTests` | Query handlers (classes implementing `IQueryHandler<,>`) have no dependency on `IUnitOfWork`. |
| 7 | `HandlerTests` | Every handler class (implementing `IQueryHandler<,>` or `ICommandHandler<,>`) is `sealed`. |
| 8 | `FeatureTests` | Types in `CampusMarket.Api.Features` have no dependency on `CampusMarket.Api.Infrastructure`: handlers and endpoints use only the interfaces from `Domain`. This is the main architecture rule. |
| 9 | `CommonTests` | Types in `CampusMarket.Api.Common` have no dependency on `CampusMarket.Api.Features`. |
| 10 | `CommonTests` | Types in `CampusMarket.Api.Common` have no dependency on `CampusMarket.Api.Infrastructure`. |
| 11 | `CommonTests` | Types in `CampusMarket.Api.Common` have no dependency on `Microsoft.EntityFrameworkCore`, `Npgsql` or `Pgvector`. |
| 12 | `CommonTests` | Types in `CampusMarket.Api.Common` have no dependency on `Microsoft.ML` (this also covers OnnxRuntime and Tokenizers). |
| 13 | `CommonTests` | Types in `CampusMarket.Api.Common` have no dependency on the external service SDKs: Stripe (listed by the types we use: `Stripe.Checkout`, `Stripe.StripeClient`, `Stripe.Event`, `Stripe.EventUtility`, `Stripe.StripeException`), `Amazon`, `SkiaSharp`, `Lib.Net.Http.WebPush`. |
| 14 | `CommonTests` | Types in `CampusMarket.Api.Common` outside `CampusMarket.Api.Common.Http` have no dependency on `Microsoft.AspNetCore` (`FormFiles` in `Common.Http` reads an `IFormFile` and is the only exception). |
| 15 | `InfrastructureTests` | Types in `CampusMarket.Api.Infrastructure` have no dependency on `CampusMarket.Api.Features`: Infrastructure implements the ports of `Domain` and `Common`; the background services of a slice live in the slice. |
| 16 | `ValidationTests` | Types implementing `IValidatable` (`Common/Validation/`) reside in `CampusMarket.Api.Features`: a request and its shape check belong to their slice. Select with `ImplementInterface(typeof(IValidatable))`. Proven by a canary (see below), because the real set may be empty. |
| 17 | `ValidationTests` | Types implementing `IValidatable` are `sealed`. Same selection and canary as rule 16. |
| 18 | `DomainTests` | Types in `CampusMarket.Api.Domain` have no dependency on `CampusMarket.Api.Common.Validation`: shape validation stays at the HTTP edge; the domain enforces its business rules and returns `Result`/`Error`. (`Common.Validation` not depending on `Microsoft.AspNetCore` is already covered by rule 14: do not duplicate it.) |
| 19 | `EndpointMethodNameTests` | Endpoint classes (top-level classes in `CampusMarket.Api.Features` whose name ends with `Endpoint`) have no method named `Handle` (code review rule N-CS-13), except the explicit list `SyncHandleExceptions`. Plain reflection. |
| 20 | `EndpointMethodNameTests` | Every async method (returns `Task`, `Task<T>`, `ValueTask` or `ValueTask<T>`) of an endpoint class ends with `Async`. Plain reflection. |
| 21 | `EndpointMethodNameTests` | Every entry of `SyncHandleExceptions` names a `Handle` of a selected endpoint class that still exists and is synchronous, so an exception cannot outlive its method or cover an async `Handle` later. Today the list holds only `StreamMyEventsEndpoint.Handle` (it returns `ServerSentEventsResult<LiveEvent>` synchronously). |
| 22 | `EndpointMethodNameTests` | `MetricsRouteExtensions` (`Infrastructure/Observability`, name not ending with `Endpoint`) is not selected by rules 19–20, and its single `Handle` is synchronous. If it moves into Features or becomes async, this fails and the exception has to be decided again. |

How to select the types:
- Always add `.And().AreClasses()` when selecting by name, so the CQRS interfaces themselves (whose names also end with `Handler`) are never selected.
- If `ImplementInterface` does not match the open generic interfaces, select handlers by name instead (`HaveNameEndingWith("Handler")`), and query handlers as the handlers whose name starts with `Get`. Say in the report which way was used.
- NetArchTest 1.3.2 matches dependency names by prefix: a bare prefix can match our own types (`Stripe` matches `CampusMarket.Api.Common.Payments.StripeOptions`), and a prefix with a trailing dot (`"Stripe."`) matches nothing at all. Use the plain namespace prefix, or list the exact types when the prefix is ambiguous, and check once that the rule finds the real users when run on `Infrastructure`.
- Every rule must select at least one type. Add an assertion that the selection is not empty (for example `Types.InAssembly(ApiAssembly).That()...GetTypes().Should().NotBeEmpty()`), so a rule that matches nothing never passes by accident. NetArchTest reports an empty selection as a success. The only exception is a rule whose real set may legitimately be empty (rules 16–17, written before the first `IValidatable` existed): leave out the not-empty check, say why in a comment, and prove the rule with canary tests instead (below).

## Plain reflection
NetArchTest checks types and their dependencies. It does not see method names or the generic arguments of an interface, so a rule about those (rules 19–22) uses plain `System.Reflection` in the same project, in the same test style:
- Select the types with `ApiAssembly.GetTypes()` and LINQ (`IsClass`, `!IsNested`, name, namespace prefix with `StringComparison.Ordinal`), and assert the selection is not empty as above.
- Read the methods with `GetMethods(BindingFlags.DeclaredOnly | Public | NonPublic | Static | Instance)`, and leave out `IsSpecialName` (property accessors), methods with `[CompilerGenerated]` and names containing `<` (lambdas, local functions, async state machines).
- Put the selection and the check in private static functions that take the `Assembly` (and the namespace prefix), so the canary tests run exactly the same code on the test assembly.
- Collect the violations as `Type.FullName.Method` strings and assert `violations.Should().BeEmpty("...: {0}", string.Join(", ", violations))`, so the message names them, like `FailingTypeNames`.
- Use LINQ, not `if` or loops, in the tests and the helpers.

## Explicit exceptions
When production code has a justified exception today, never weaken the rule to let it pass (for example by checking only async methods for the name `Handle`). Instead:
- List the exceptions by `typeof(...)` and member name in one `static readonly` array in the test class, and explain each one in a comment on the class.
- Add a rule that every entry still exists, is still selected by the rule, and still has the property that makes it an exception (rule 21), so the list cannot go stale.
- A type the rule does not select because of where it lives or how it is named (like `MetricsRouteExtensions`) gets its own test that pins both facts (rule 22).

## Canary tests
A rule that passes on the API only proves something if it can also fail. Add canary tests when the real set is empty (rules 16–17) or when the rule has explicit exceptions (rules 19–21):
- Canary types live in the test assembly, so they never count against the API rules: an `internal` type next to the tests (`UnsealedValidatableOutsideFeatures` in `ValidationTests.cs`), or `internal static` classes in their own namespace and file (`EndpointMethodNameCanaries.cs`) when the selection is by namespace. Each canary breaks exactly one rule; use `static` classes or real members so the analyzers (warnings are errors) do not flag them as unused.
- Each canary test runs the same selection and check on `typeof(<TestClass>).Assembly`, first asserts the selection finds exactly the canary types (`ContainSingle` / `HaveCount`), then asserts the rule fails and names exactly the canary (`result.IsSuccessful.Should().BeFalse()` plus `FailingTypeNames.Should().Equal(...)`, or `violations.Should().Equal(...)`).
- With an exception list, add one canary test that passes the canary as an exception and asserts the rule then accepts it, so an exception covers only what it names.
- Name them `Given_<Canary>_When_<checking>_Then_RuleReportsIt` (or `..._Then_RuleAcceptsIt`).
- Once, by hand, check the rule on the real code too: for example empty the exception list and see that rule 19 names `StreamMyEventsEndpoint.Handle`, then put it back. Say in the report that it was done.

## Naming and structure
- Method: `Given_<types>_When_<checking>_Then_<expected>`, for example `Given_DomainTypes_When_CheckingDependencies_Then_DoNotDependOnEntityFrameworkCore`.
- Each test: build the rule, call `GetResult()`, then assert with FluentAssertions and show the failing types in the message:
```csharp
result.IsSuccessful.Should().BeTrue(
    "these types break the rule: {0}",
    string.Join(", ", result.FailingTypeNames ?? []));
```
- One rule per test. No `if`, no loops. For the reflection rules, assert on the list of violations instead of `GetResult()` (see "Plain reflection").

## When a rule fails
A failing rule means the production code breaks an agreed rule. Never change files in `src/` and never weaken or delete a rule to make it pass. Leave the test failing, and report the rule and the failing type names, so the author of that code can fix it.

## Never do
- Never edit `src/`, `tests/CampusMarket.UnitTests`, `tests/CampusMarket.IntegrationTests`, `postman/`, `.github/` or `.claude/skills/`.
- Never use FluentAssertions 8 or a mocking library.
- Never commit or push; report the results.
- Every run starts in a new Claude Code session, so that the current version of this file is read.

## Check after generating
- `dotnet build` finishes with 0 errors and 0 warnings.
- `dotnet test tests/CampusMarket.ArchitectureTests` runs one test per rule in the table (22), plus the 2 `MlTests` rules already in the project and the 5 canary tests (2 in `ValidationTests`, 3 in `EndpointMethodNameTests`), so 29 tests (or more, if a rule was split). All pass.
- `CampusMarket.sln` lists the new project.
- `git status` shows changes only in `tests/CampusMarket.ArchitectureTests/` and `CampusMarket.sln`.