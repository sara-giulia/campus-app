---
name: unit-testing
description: Generates xUnit unit tests with FluentAssertions 7.* for the domain and for the CQRS handlers of CampusMarket, with hand-written fakes. Use when adding or changing domain classes or handlers, or when coverage of Domain/ or of the handlers is below 100%.
---

# Unit testing skill for CampusMarket

## Goal
Generate unit tests for `src/CampusMarket.Api/Domain/` and for every handler in `Features/`, reaching 100% line and branch coverage, with assertions that check behaviour. Never edit production code to make a test pass.

## Project facts (read the real files, do not guess)
- Test project: `tests/CampusMarket.UnitTests` (net11.0). It already references xUnit 2.9.3, coverlet.collector and the API project.
- Add the package `FluentAssertions` with version `7.*` to the test project if it is missing. Never use version 8 or newer (different licence).
- No mocking library (no Moq, no NSubstitute) and no `Microsoft.Extensions.TimeProvider.Testing`.
- `Result<T>` and `Error` (with `ErrorType`: `Validation`, `NotFound`, `Conflict`) are in `Domain/Common/`. Assert on `result.IsSuccess`, `result.IsFailure`, `result.Error.Type` and `result.Error.Code`. `Result<T>.Value` is of type `T` (not nullable) and throws when the result is a failure: read it only after asserting `IsSuccess`, never use the `!` operator on it and never read it in a failure test (assert on `Error` instead).
- Handlers are `sealed class` types with constructor injection, namespace `CampusMarket.Api.Features.<Resource>.<UseCase>`. They expose `Task<Result<T>> HandleAsync(request, CancellationToken ct)`.
- Command handlers take the repository interface, `IUnitOfWork` and sometimes `TimeProvider`. Query handlers take only the repository interface.
- Repository interfaces (`IListingRepository`, `IMemberRepository`): `AddAsync` returns `Task<bool>` (false = duplicate Id), `GetByIdAsync` returns `null` when missing, `GetAllAsync` returns a snapshot, `Update` and `Delete` take the entity. Open the interface files and implement exactly their signatures in the fakes.
- `IUnitOfWork.CommitAsync(CancellationToken ct)` returns `Task<int>`.
- The repositories behind `IListingRepository` and `IMemberRepository` are now EF Core implementations. Unit tests never use EF Core, a database or Docker (the API runs on PostgreSQL, tested by the integration-testing skill with Testcontainers): handlers are always tested with the hand-written fakes.

## Folder layout (mirrors production)
```
tests/CampusMarket.UnitTests/
  Domain/Listings/ListingTests.cs, MoneyTests.cs, ReservationTests.cs
  Domain/Members/MemberTests.cs, EmailTests.cs
  Domain/Common/ResultTests.cs, ErrorTests.cs
  Features/Listings/CreateListing/CreateListingHandlerTests.cs   (one file per handler, 10 in total)
  Features/Members/CreateMember/CreateMemberHandlerTests.cs
  Fakes/FakeListingRepository.cs, FakeMemberRepository.cs, FakeUnitOfWork.cs, FixedTimeProvider.cs
```
The old week 2 tests in `Domain/` (`ListingTests`, `MemberReservationTests`, `MemberTests`, `ResultTests`) are replaced by the generated ones: delete them, never edit them. The old `Api/` and `Infrastructure/` test folders no longer exist: never recreate them (HTTP tests belong to the integration-testing skill).

## Naming
- Class: `<ClassUnderTest>Tests`
- Method: `Given_<state>_When_<action>_Then_<expected>`
  Example: `Given_ActiveListing_When_SellerReservesOwnListing_Then_ReturnsValidationError`

## Fakes (hand-written, in `Fakes/`)
- `FakeListingRepository` and `FakeMemberRepository`: implement the real interface over a `Dictionary<Guid, T>`. Expose the stored items (for example `Items`) so tests can assert on them. Add a public property `RejectAdd` (bool, default false): when true, `AddAsync` returns `false` without storing. This is the only way to reach the `Conflict` branch, because the domain generates the Id itself.
- `FakeUnitOfWork`: implements `IUnitOfWork`, counts calls in `SaveCount`, returns `Task.FromResult(0)`.
- `FixedTimeProvider`: `class FixedTimeProvider(DateTimeOffset now) : TimeProvider` overriding `GetUtcNow()`. Never use `DateTime.Now`, `DateTime.UtcNow` or `DateTimeOffset.UtcNow` in tests.
- Fakes contain no assertions and no business logic.

## Rules
1. Arrange, Act, Assert, with one blank line between the blocks. No "// Arrange" comments. Copy the layout of the examples exactly.
2. One behaviour per test.
3. No logic inside tests: no `if`, no loops, no `try/catch`.
4. Use `[Theory]` with `[InlineData]` for input variants (invalid titles, invalid prices, invalid emails, undefined enum values).
5. Cover every success path AND every failure branch of every method that returns a `Result`: check `IsFailure`, `Error.Type` and `Error.Code`. Use the coverage report to find what is still missing.
6. Handler tests, per handler:
- Create: success (item stored, `SaveCount` 1), invalid data (each domain failure, `SaveCount` 0, nothing stored), duplicate Id with `RejectAdd = true` (`ErrorType.Conflict`, `SaveCount` 0).
- Update: success (entity changed, `SaveCount` 1), id not found (`NotFound`, `SaveCount` 0), invalid data (`Validation`, `SaveCount` 0).
- `CreateMemberHandler` also: email already used by another stored member → `ErrorType.Conflict`, code `Member.EmailTaken`, `SaveCount` 0, nothing new stored. Seed the other member in the fake first.
- `UpdateMemberHandler` also: new email already used by another member → `ErrorType.Conflict`, code `Member.EmailTaken`, `SaveCount` 0, member unchanged; keeping the member's own email → success, `SaveCount` 1; and an invalid new email → `Validation` (so both sides of the email check are covered).
- Delete: success (item removed, `SaveCount` 1), id not found (`NotFound`, `SaveCount` 0).
- GetById: found (response matches the entity), not found (`NotFound`).
- GetAll: empty list and list with items. Query handlers have no unit of work: assert that the repository content is unchanged after the call.
7. Tests never depend on each other or on execution order. Every test builds its own fakes. No static mutable state.
8. Assert on behaviour (returned `Result`, state of the object, content of the fake repository), not on implementation details. Private members are tested only through the public API.
9. Every test has at least one assertion.
10. ResultTests must also check both throwing branches: reading `Value` on a failed result throws `InvalidOperationException`, and reading `Error` on a successful result throws `InvalidOperationException`. Use `Action act = () => _ = result.Value;` and `act.Should().Throw<InvalidOperationException>()`. Otherwise those branches stay uncovered.
11. Every run starts in a new Claude Code session, so that the current version of this file is read and not an older context.
12. Never pass a constant array literal as an argument (CA1861): put it in a `private static readonly` field.
13. A private helper that does not use instance fields is `static` (CA1822). To check a `Type`, use the generic overload: `type.Should().Be<T>()`, not `Be(typeof(T))` (SonarCloud reports both on new code).
14. Build the handler under test through one private `BuildHandler` with optional fakes (`FakeX? x = null` → `x ?? new FakeX()`), and put an arrange block that two tests share in a private helper. Never repeat a long constructor call or the same 8+ lines of arrange in several tests: SonarCloud counts them as duplicated lines on new code. When a handler gets a new constructor parameter, change that one helper, not every test.

- If unit tests already exist, keep them and only add the tests that are missing for the current code. Then generate the coverage report again.

## Coverage
- Collect with the repo file `coverlet.runsettings` (the CI uses it too, format opencover): `dotnet test tests/CampusMarket.UnitTests --collect:"XPlat Code Coverage" --settings coverlet.runsettings --results-directory ./TestResults`
- Generate the HTML report only for the target files: `reportgenerator -reports:"TestResults/**/coverage.opencover.xml" -targetdir:coverage-report -reporttypes:Html -filefilters:"+*Domain*;+*Features*Handler.cs;+*MetricsRegistry.cs;+*PriceTextFeatures.cs;+*DemoListings.cs"`
- Target: 100% line and branch coverage for every file in the report (all of `Domain/`, every handler, `MetricsRegistry.cs`, `PriceTextFeatures.cs` and `DemoListings.cs`).
- The report in `coverage-report/` is only for reading locally. It is ignored by `.gitignore`: never commit it. Before committing, `git status` must not list `coverage-report/`. Never commit `TestResults/` either.
- When coverage is below 100%, list the uncovered lines from the report, add tests for exactly those lines and run again. If the same kind of gap repeats, add a rule to this file instead of fixing the tests by hand.
- Everything that is not in the report is outside the target. This is the single list of exclusions (the README copies it word for word):
  - `Program.cs`: starts the web host, no logic to test (also excluded in the CI).
  - `CampusMarketSetup.cs`: only registers services and routes.
  - `Common/CQRS/`: marker interfaces and reflection-based handler registration, checked by the integration tests.
  - `Infrastructure/`: EF Core DbContext, configurations, repositories and unit of work, no domain logic, covered by the integration tests. Exceptions that are in the target (pure logic, no database, HTTP or file access): `Infrastructure/Observability/MetricsRegistry.cs`, `Infrastructure/ML/PriceTextFeatures.cs` and `Infrastructure/Persistence/Seed/DemoListings.cs`, all at 100% lines and branches (for `DemoListings.cs` the unit tests cover what the integration tests cannot reach, see "Feature: Demo seed (Diana)").
  - `Features/` except `*Handler.cs`: endpoints, requests, responses, commands and queries are HTTP mapping or plain data, covered by the integration tests.

## Never do
- Never use a mocking library.
- Never use `Thread.Sleep` or real time.
- Never put two behaviours in one test.
- Never change production code to make a test pass.
- Never share one object between tests.
- Never guess a signature: read the interface or the class first.
- Never touch production code, `postman/` or the CI workflow.
- Never use the ! operator on Result.Value.

## Example: domain test
```csharp
public class ListingTests
{
    [Fact]
    public void Given_ValidData_When_Creating_Then_ReturnsDraftListingWithVersionOne()
    {
        var sellerId = Guid.NewGuid();
        var createdAt = new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

        var result = Listing.Create(sellerId, "Algebra book", Category.Textbook, Condition.Good, 25m, createdAt);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(ListingStatus.Draft);
        result.Value.Version.Should().Be(1);
    }
}
```

## Example: handler tests
```csharp
public class CreateListingHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Given_ValidCommand_When_Handling_Then_StoresListingAndSavesOnce()
    {
        var repository = new FakeListingRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateListingHandler(repository, unitOfWork, new FixedTimeProvider(Now));
        var command = new CreateListingCommand(Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 25m);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.Items.Should().HaveCount(1);
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_RepositoryRejectsId_When_Handling_Then_ReturnsConflictAndDoesNotSave()
    {
        var repository = new FakeListingRepository { RejectAdd = true };
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateListingHandler(repository, unitOfWork, new FixedTimeProvider(Now));
        var command = new CreateListingCommand(Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 25m);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        unitOfWork.SaveCount.Should().Be(0);
    }
}

```

## Feature: Authentication (Sara)

Production code (written by hand, read it before generating):
- `Domain/Members/Member.cs`: `Member.Register(name, email, passwordHash, createdAt, role = MemberRole.Student)`, `PasswordHash`, `Role`, `IsAdmin`.
- `Domain/Members/IPasswordHasher.cs` and `Common/Auth/ITokenService.cs`.
- `Features/Auth/Register/RegisterHandler.cs` and `Features/Auth/Login/LoginHandler.cs`.

New fakes in `Fakes/` (hand-written style, no mocking library):
- `FakePasswordHasher`: `Hash(p)` returns `"hashed:" + p`, `Verify` compares with the same prefix. Never use the real `AspNetPasswordHasher` in unit tests.
- `FakeTokenService`: returns `"token-{member.Id}"` and a fixed `ExpiresAt`, and remembers `LastMember`.

Tests to add:
- `Domain/Members/MemberTests.cs` (add to the existing file, do not delete anything): Register with valid data returns a Student with the hash; Register with `MemberRole.Admin` returns an Admin; empty or null hash returns `Member.PasswordRequired`; invalid name and invalid email still return validation errors.
- `Features/Auth/Register/RegisterHandlerTests.cs`: valid command stores the member with the hashed password and saves once; weak password (shorter than 8, `[Theory]`) returns `Auth.WeakPassword`; invalid name and invalid email return validation errors; email already used returns `Member.EmailTaken` (Conflict); repository rejects the Id returns Conflict. In every failure case: nothing stored and `CommitAsync` never called.
- `RegisterCommand` now has `ConfirmPassword` after `Password`. Update the existing `RegisterHandlerTests` so every command sends the same value in both (they must keep testing what they tested before). Add: `ConfirmPassword` different from `Password` (also a [Theory] with only the letter case different, `"secret123"` vs `"Secret123"`) → `Validation` `Auth.PasswordsDoNotMatch`, nothing stored, `CommitAsync` never called; a weak password with a different confirmation → `Auth.WeakPassword` (the weak check comes first).
- `Features/Auth/Login/LoginHandlerTests.cs`: valid credentials return the token and `ExpiresAt` from the fake; email with different casing still works; invalid email format (`[Theory]`), empty password, unknown email, member without password hash and wrong password all return the same `Auth.InvalidCredentials` error.

Rules for this feature:
- Never assert on a real hash or a real JWT. Only the fakes' values.
- The error code is the same for every login failure. Test that it is the same code, so we never leak whether the email exists.
- The password must never appear in the response object.

## Feature: Listing search and paging (Diana)

Production code (written by hand, read it before generating):
- `Features/Listings/GetListings/GetListingsQuery.cs`: optional `Category`, `MinPrice`, `MaxPrice`, `Search`, `Page` (default `DefaultPage` = 1), `PageSize` (default `DefaultPageSize` = 20), and `MaxPageSize` = 100.
- `Features/Listings/GetListings/GetListingsHandler.cs`: validates the query, filters the result of `GetAllAsync` in memory, orders by `CreatedAt` descending then `Id` ascending, then pages.
- `Features/Listings/GetListings/GetListingsResponse.cs`: `Items`, `Count` (items on this page), `TotalCount` (items after the filters, before paging), `Page`, `PageSize`.

File: `Features/Listings/GetListings/GetListingsHandlerTests.cs`. Keep the two existing tests and add the new ones to the same file.

Only `Active` listings are returned. Arrange: build each listing with `Listing.Create(...).Value`, call `listing.Publish()` so it becomes `Active`, then seed it straight into `FakeListingRepository.Items`. Give each listing its own fixed `createdAt` (for example `Now`, `Now.AddHours(1)`, `Now.AddHours(2)`) so the expected order is known.


Tests to add:

- Status: with one `Draft`, one `Active` and one `Reserved` listing seeded (reserve with `listing.Publish()` then `listing.Reserve(buyerId, Now)`), only the `Active` one is returned, and `TotalCount` is 1.
- Validation, each one returns `ErrorType.Validation` and leaves the repository unchanged:
  - `Page` 0 and -1 (`[Theory]`) return `Listings.InvalidPage`.
  - `PageSize` 0, -1 and 101 (`[Theory]`) return `Listings.InvalidPageSize`.
  - `MinPrice` greater than `MaxPrice` returns `Listings.InvalidPriceRange`.
- Limits that are valid: `PageSize` 1 and 100 (`[Theory]`) succeed; `MinPrice` equal to `MaxPrice` succeeds; only `MinPrice` or only `MaxPrice` set succeeds (no range error when one side is null).
- Filters, each one alone, checking exactly which ids come back:
  - `Category` returns only listings of that category.
  - `MinPrice` is inclusive: a listing priced exactly at `MinPrice` is returned, one below it is not.
  - `MaxPrice` is inclusive: a listing priced exactly at `MaxPrice` is returned, one above it is not.
  - `Search` matches part of the title and ignores case (`"oop"` finds `"OOP textbook"`).
  - `Search` with spaces around the text (`"  oop  "`) still matches.
  - `Search` that is empty or only spaces (`[Theory]` with `""` and `"   "`) does not filter: every listing comes back.
  - `Search` that matches nothing returns an empty `Items`, `Count` 0, `TotalCount` 0.
- Two filters together (`Category` and `Search`) return only the listings that match both.
- Order: newest first (`CreatedAt` descending). Two listings with the same `CreatedAt` come back ordered by `Id` ascending (check with `BeInAscendingOrder`).
- Paging, with 3 seeded listings:
  - page 1, size 2: 2 items (the two newest), `Count` 2, `TotalCount` 3, `Page` 1, `PageSize` 2.
  - page 2, size 2: 1 item (the oldest), `Count` 1, `TotalCount` 3.
  - page 5, size 2: empty `Items`, `Count` 0, `TotalCount` 3.
  - default query (no paging values): `Page` 1 and `PageSize` 20 in the response.
- `TotalCount` counts after the filters: with a filter and paging together, `TotalCount` is the number of matching listings, not all listings.

Rules for this feature:
- The handler is a query handler: no `IUnitOfWork`. In every test, assert that the repository still has the same items after the call.
- Never use real time; every `createdAt` is a fixed `DateTimeOffset`.


## Feature: Groundwork (Carina)

New code in the groundwork PR: `Error.Forbidden`, `ErrorType.Forbidden` and `CurrentUserExtensions`. Nothing else changed in behaviour (`SaveChangesAsync` was renamed to `CommitAsync`; the existing tests already cover it).

Files to read: `src/CampusMarket.Api/Domain/Common/Error.cs`, `src/CampusMarket.Api/Domain/Common/ErrorType.cs`, `src/CampusMarket.Api/Common/Auth/CurrentUserExtensions.cs`.

Files:
- `tests/CampusMarket.UnitTests/Domain/Common/ErrorTests.cs`: keep the existing tests and add the one below to the same class.
- `tests/CampusMarket.UnitTests/Common/Auth/CurrentUserExtensionsTests.cs`: new file, same folder structure as `src/`.

Tests to add:
- `Error.Forbidden("Listing.NotOwner", "Not allowed")` → `Code` is `"Listing.NotOwner"`, `Message` is `"Not allowed"`, `Type` is `ErrorType.Forbidden`.
- `GetMemberId` with a `sub` claim set to the fixed id `11111111-1111-1111-1111-111111111111` → returns that `Guid`.
- `IsAdmin` with the claim `role` = `Admin` → `true`.
- `IsAdmin` with the claim `role` = `Student` → `false`.
- `IsAdmin` with no `role` claim → `false`.

Arrange:
- Build the user with `new ClaimsPrincipal(new ClaimsIdentity(claims, "test"))`. The authentication type must be set, otherwise the identity counts as not authenticated.
- Claim names are exactly `sub` and `role` (the API reads tokens with `MapInboundClaims = false`).
- No mocks, no `HttpContext`.

Rules for this feature:
- The coverage of `Domain/` stays 100% for lines and branches, so `Error.Forbidden` must be called by a test.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Ownership (Anca)

Production code (written by hand, read it before generating):
- `Features/Listings/UpdateListing/UpdateListingCommand.cs` and `Features/Listings/DeleteListing/DeleteListingCommand.cs` now have `RequesterId` and `IsAdmin` right after `Id`. The handlers return `Error.Forbidden("Listing.NotOwner", ...)` when `listing.SellerId != RequesterId` and `IsAdmin` is false.
- `Features/Members/UpdateMember/UpdateMemberCommand.cs` and `Features/Members/DeleteMember/DeleteMemberCommand.cs`: the same two fields; the handlers return `Error.Forbidden("Member.NotOwner", ...)` when `member.Id != RequesterId` and `IsAdmin` is false.
- The order in all four handlers: 404 when the entity does not exist, then 403, then the other checks (validation, `Member.EmailTaken`).
- `Domain/Listings/Reservation.cs`: `Cancel()` is now `internal`. The test project sees it through `InternalsVisibleTo` in `CampusMarket.Api.csproj`, so `ReservationTests` keeps calling it directly.
- `CreateListingCommand` did not change (the endpoint fills `SellerId` from the token), so `CreateListingHandlerTests` stays as it is.

Update the existing tests (do not delete any):
- `UpdateListingHandlerTests`, `DeleteListingHandlerTests`, `UpdateMemberHandlerTests`, `DeleteMemberHandlerTests`: build every command with the new fields. In the existing tests the requester is the owner (`listing.SellerId` or `member.Id`) and `IsAdmin` is false, so they keep testing what they tested before. For an unknown id use any `Guid` as requester.
- `Domain/Listings/ListingTests.cs`: rename `Given_ReservedListing_When_CancellingAlreadyCancelledReservation_Then_ReturnsValidationError` to `Given_ListingWithCancelledReservation_When_CancellingItAgain_Then_ReturnsValidationError`. The Arrange cancels the reservation first, so the listing is `Active`, not `Reserved`, when the Act runs. Change only the name.

Tests to add, in the same four handler test files:
- another member, not Admin → `ErrorType.Forbidden` with `Listing.NotOwner` (listings) or `Member.NotOwner` (members); the entity is unchanged (same values, same `Version` for a listing), it is still in the repository, and `SaveCount` is 0.
- an Admin who is not the owner → success, the change is made (updated, or removed for delete), `SaveCount` 1.
- unknown id, requester is another member and not Admin → `NotFound`, not `Forbidden` (404 comes before 403).
- `UpdateMemberHandlerTests` only: another member, not Admin, sending an email that a third member already uses → `Member.NotOwner`, not `Member.EmailTaken` (403 comes before the email check).

Rules for this feature:
- Use fixed, named ids for the people in a test (`OwnerId`, `OtherMemberId`, `AdminId`) so it is clear who is calling.
- `ErrorType.Forbidden` exists in `Domain/Common/ErrorType.cs`; never assert on a status code in a unit test, only on `ErrorType` and the error code.

## Feature: Reservations (Sara)

Production code (written by hand, read it before generating):
- `Features/Listings/PublishListing/`: `PublishListingCommand(Id, RequesterId, IsAdmin)`. Order in the handler: 404 `Listing.NotFound`, then 403 `Listing.NotOwner` (not the seller and not Admin), then the domain error from `listing.Publish()` (`Listing.NotDraft`), then `Update` and one `CommitAsync`.
- `Features/Listings/ReserveListing/`: `ReserveListingCommand(ListingId, BuyerId)`, handler with `IListingRepository`, `IMemberRepository`, `IUnitOfWork`, `TimeProvider`. Order: 404 `Listing.NotFound`, 404 `Member.NotFound` (the buyer does not exist), `Reservation.LimitReached` (Validation) when the buyer already has `MaxActiveReservations` (3) reservations with status `Active` on any listing, then the domain errors from `listing.Reserve` (`Listing.NotActive`, `Reservation.OwnListing`), then one `CommitAsync`. It does **not** call `repository.Update` (see the comment in the handler). The response is built from the new reservation.
- `Features/Listings/CancelReservation/`: `CancelReservationCommand(ListingId, ReservationId, RequesterId, IsAdmin)`. Order: 404 `Listing.NotFound`, 404 `Reservation.NotFound` (no reservation with that id on the listing), 403 `Reservation.NotAllowed` (the requester is not the buyer, not the seller and not Admin), then the domain error from `listing.CancelReservation` (`Reservation.NotActive`), then `Update` and one `CommitAsync`.
- `Features/Members/GetMyReservations/`: query handler with `IListingRepository` and `TimeProvider`, no `IUnitOfWork`. It returns the reservations of `MemberId` from every listing, with the listing's title and price, newest `CreatedAt` first (then `ReservationId` ascending). A reservation that `IsExpired(now)` is shown with status `Expired`; nothing is saved.

Files (same folders as `src/`):
- `Features/Listings/PublishListing/PublishListingHandlerTests.cs`
- `Features/Listings/ReserveListing/ReserveListingHandlerTests.cs`
- `Features/Listings/CancelReservation/CancelReservationHandlerTests.cs`
- `Features/Members/GetMyReservations/GetMyReservationsHandlerTests.cs`

Arrange:
- Use `FakeListingRepository`, `FakeMemberRepository`, `FakeUnitOfWork` and `FixedTimeProvider` with a fixed `Now`. Fixed, named ids: `SellerId`, `BuyerId`, `OtherMemberId`, `AdminId`.
- An `Active` listing: `Listing.Create(...).Value` then `listing.Publish()`. A reserved listing: then `listing.Reserve(BuyerId, Now)`. The buyer exists when `FakeMemberRepository.Items` has a member with that id: create it with `Member.Create(...).Value` and use its `Id` as `BuyerId`.

Tests to add:
- PublishListing: the seller publishes a draft → success, status `Active`, `Version` 2, `SaveCount` 1; an Admin who is not the seller → success; another member → `Forbidden` `Listing.NotOwner`, status still `Draft`, `SaveCount` 0; unknown id → `NotFound`; an `Active` listing → `Validation` `Listing.NotDraft`, `SaveCount` 0.
- ReserveListing: success → the response has the buyer, the listing id, status `Active`, `CreatedAt` = `Now`, `ExpiresAt` = `Now` + 48 h; the listing is `Reserved` and has one reservation; `SaveCount` 1. Then: unknown listing → `Listing.NotFound`; unknown buyer → `Member.NotFound`; a `Draft` listing → `Listing.NotActive`; the seller reserves their own listing → `Reservation.OwnListing`; the buyer already has 3 active reservations on 3 other listings → `Reservation.LimitReached`; the buyer has 2 active and 1 cancelled reservation → success (cancelled ones do not count). Every failure: `SaveCount` 0 and the listing unchanged.
- CancelReservation: the buyer cancels → success, reservation `Cancelled`, listing `Active`, `SaveCount` 1; the seller cancels → success; an Admin cancels → success; another member → `Forbidden` `Reservation.NotAllowed`, reservation still `Active`, `SaveCount` 0; unknown listing → `Listing.NotFound`; unknown reservation id → `Reservation.NotFound`; a reservation already cancelled → `Validation` `Reservation.NotActive`, `SaveCount` 0.
- GetMyReservations: a member with no reservations → empty `Items`, `Count` 0; two reservations on two listings → both, newest first, with the right title and price; a reservation of another member is not returned; a cancelled reservation is returned with status `Cancelled`; a reservation created more than 48 h before `Now` → status `Expired`, and the reservation in the repository is still `Active`.

Rules for this feature:
- Never assert on a status code in a unit test, only on `ErrorType` and the error code.
- Never use real time: `Now` is a fixed `DateTimeOffset`, given to `FixedTimeProvider`.

## Feature: Surviving mutants (Diana)

Stryker.NET left mutants alive in `Domain/` and the handlers. The goal is a mutation score of 100%: add or extend unit tests so that each mutant below makes at least one test fail. Production code does not change, except the `// Stryker disable once` comments for equivalent mutants (point 6 and *"Feature: Full coverage (Carina)"*).

Read the production code of every file named below before writing a test, and use the exact texts and values from it.

### 1. Error messages (String mutations, about 47 mutants)
Stryker replaces error messages with `""`. Today the tests check only `Error.Code` and `Error.Type`.
- In every existing test that asserts on `result.Error.Code`, add one assertion on `result.Error.Message` with the exact text from the production code. For interpolated messages (`$"... {id} ..."`), build the expected text from the same values the test uses. This is the only change allowed in existing tests; do not change anything else in them.
- If an error in `Domain/` or in a handler has no test that reaches it yet, add one.
- `ResultTests`: the two tests that expect `InvalidOperationException` also check the message with `.WithMessage(...)`, using the exact texts from `Result.cs`.

### 2. `repository.Update(...)` calls (Statement mutations, 4 mutants)
`UpdateListingHandler`, `UpdateMemberHandler`, `PublishListingHandler` and `CancelReservationHandler` call `repository.Update(...)`. The fakes store the same object, so a missing call is not visible.
- `FakeListingRepository` and `FakeMemberRepository` get a public `int UpdateCount`, incremented in `Update`.
- In the success test of each of the four handlers, assert `UpdateCount` is 1.

### 3. Boundaries (Equality mutations, 3 mutants)
- `Listing.Create` with a title of exactly `Listing.MaxTitleLength` (100) characters succeeds.
- `Member.Create` with a name of exactly 2 characters succeeds.
- `Member.Create` with a name of exactly 100 characters succeeds.

### 4. Login early return (Logical mutation, 1 mutant)
`LoginHandler` returns early when the email is invalid **or** the password is empty.
- `FakePasswordHasher` gets a public `int VerifyCount`, incremented in `Verify`.
- New test: a stored member with a password, a login with that member's valid email and an **empty** password returns `Auth.InvalidCredentials` and `VerifyCount` is 0. (With `&&` instead of `||`, the handler would reach `Verify`.)

### 5. Order of my reservations (Linq mutation, 1 mutant)
`GetMyReservationsHandler` orders by `CreatedAt` descending, then by `ReservationId` ascending.
- New test: the same buyer reserves two different active listings at the same fixed time (same `CreatedAt`). The items come back ordered by `ReservationId` ascending (`BeInAscendingOrder(i => i.ReservationId)`).

### 6. Equivalent mutants: no test
`Listing.cs:14` (`Title = string.Empty`) and `Member.cs:8` (`Name = string.Empty`) are always overwritten by the factories, so no test can see the change. They are marked in the code with `// Stryker disable once` by hand. Do not write tests for them. The later equivalent mutants (`Message.cs` `Text = string.Empty`, `Review.cs` `First` vs `FirstOrDefault`, `Photo.cs` `FileName` and `ContentType` defaults, `ExpireReservationsHandler.cs` `&&` vs `||` in the active-reservation predicate, `GetListingsHandler.cs` the `"newest"` fallback of the sort) and the rule for marking them are in *"Feature: Full coverage (Carina)"*. `Domain/Views/ListingView.cs` (`ViewerKey = string.Empty`, String) is equivalent for the same reason as `Photo.cs`: `ListingView.Create` always sets `ViewerKey` from its argument, and the private constructor is only used by EF Core, which overwrites it; it is marked with `// Stryker disable once String : ...` above the property. `Domain/Conversations/Conversation.cs:81` (`unread > 0` → `>= 0`, Equality, from main) is equivalent: when nothing is unread, the member's read mark is already at the last message, so setting it again changes nothing; it is marked with `// Stryker disable once Equality : ...` on the line above.

### 7. Rules from the week 9 run (score 98.62%, 19 mutants)
These rules apply to every new test, not only to the mutants that showed them:
- **`Error.Message`, not only `Error.Code`.** Every failure test asserts the exact `Error.Message` next to `Type` and `Code` (String mutants on `Block.Self`, `Listing.CategoryRequired`, `Listing.ConditionRequired`, `Member.NotFound`, `Listing.NotFound`, `Photo.NotSeller`, `Photo.OrderMismatch`, `Photo.StorageFailed` survived). When the message contains an id the test does not keep in a variable (for example `Guid.NewGuid()` written inline in the command), use `.Match("Member '*' was not found.")`; otherwise build the exact text.
- **The full email body.** An email is asserted with `Body.Should().Be(...)` on the whole text (greeting, every line, the link), built with `Environment.NewLine` like the handler; `Contain` on the title and the link does not kill a missing line (`ExpireListingsHandler`). A `catch` that logs is tested with `FakeLogger<T>`: one `Warning` entry with the exact message, and no entry on success.
- **Decimal amounts with trailing zeros.** When the code formats with `"0.##"`, one test uses a `decimal` literal with two decimal digits such as `99.50m` (expected `99.5`). `[InlineData(99.5)]` passes a `double`, so the `decimal` has scale 1 and `ToString("")` gives the same text (`PriceFeedbackHandler`, `MakeOfferHandler`).
- **Sorting tests send the sort they test.** Every arm of a sort `switch` (including `"newest"`) has a test with that exact `Sort` value and at least two items with the same first key, so the `ThenBy` tie-breaker is checked; a test without `Sort` goes through the default arm and checks nothing about the `"newest"` arm (`GetListingsHandler`).
- **Every part of a condition `A || B || C`.** Add one input where only that part is true (`ReorderPhotosHandler`: all the photos once plus one unknown id, so only the count differs → `Photo.OrderMismatch`).
- **`Sum` vs `Max`.** A total over days needs events on at least two different days for each counted kind (`GetListingStatsHandler`: views, favorites, messages and offers each on two days); with one event `Sum` and `Max` are equal.
- **Fakes behave like the EF Core repositories.** A fake query filters on what the database has stored, not on the in-memory state changed by the handler before `CommitAsync`. `FakeOfferRepository` keeps the status each offer had when it was added (`Add`) and its `Pending` queries filter on it, like `EfOfferRepository` before the save: an offer accepted in the same request is still returned by `GetPendingForListingAsync`, so the `other.Id == offer.Id` branch of `AcceptOfferHandler` is reached (test: the accepted buyer gets no `OfferRejected` notification). Arrange the offer's status before `Add` when the test needs a stored non-`Pending` offer.

Rules for this feature:
- Keep every existing test and its name. In existing tests, only add the assertions described in points 1 and 2; everything else is a new test.
- Never change production code, except a `// Stryker disable once <Mutator> : <reason>` comment on a mutant that no test can kill (see *"Feature: Full coverage (Carina)"*).
- After the run, `dotnet test` passes and coverage of `Domain/` and the handlers stays 100%.


## Feature: Code review v5 renames (Carina)

Code review v5 (`REVIEW.md`, "Week 4 – code-review v5", rows 12 and 13) found two test names that do not match what the test does or do not follow `Given_<state>_When_<action>_Then_<expected>`. Change only the names: no new tests, no other change in these files, nothing in `src/`.

- `Domain/Listings/ReservationTests.cs`: rename `Given_CancelledReservation_When_CheckingExpirationAfterExpiry_Then_ReturnsFalse` to `Given_CancelledReservation_When_CheckingExpirationAtExpiry_Then_ReturnsFalse`. The test checks `Now.AddHours(48)`, which is exactly the expiry moment, not after it. Keep `Now.AddHours(48)`: mutation testing needs the exact boundary.
- `Domain/Listings/ListingTests.cs`: rename `Given_ActiveListing_When_BuyerIdIsEmpty_Then_ReturnsValidationError` to `Given_ActiveListing_When_ReservingWithEmptyBuyerId_Then_ReturnsValidationError`. The `When` part must be the action (`Reserve`), not a state.

Rules for this feature:
- Only names change, so the coverage does not change: do not generate the coverage report again for this feature.
- After the run, `dotnet test` passes with the same number of unit tests as before.
## Feature: Price suggestion (Sara)

Production code (read it before generating):
- `Common/Pricing/IPriceSuggester.cs`: `int Suggest(string title, string? description, Category category, Condition condition)`. The real implementation (`Infrastructure/ML/PriceSuggester.cs`) uses the ML model; unit tests never use it.
- `Features/Listings/SuggestPrice/SuggestPriceQuery.cs` and `SuggestPriceHandler.cs`: a query handler (no `IUnitOfWork`). Validation order: unknown category `Listing.CategoryInvalid`, unknown condition `Listing.ConditionInvalid`, description longer than `Listing.MaxDescriptionLength` after trim `Listing.DescriptionTooLong`, empty title `Listing.TitleEmpty`, title longer than `Listing.MaxTitleLength` after trim `Listing.TitleTooLong`. Then it calls the suggester once with the **trimmed** title and returns `SuggestPriceResponse` with the suggester's value.

New fake in `Fakes/` (hand-written, no mocking library):
- `FakePriceSuggester : IPriceSuggester`: returns the public property `SuggestedPrice` (default `123`), counts calls in `CallCount`, and remembers `LastTitle`, `LastDescription`, `LastCategory`, `LastCondition`.

File: `Features/Listings/SuggestPrice/SuggestPriceHandlerTests.cs`.

Tests to add:
- Valid query (title `"  Casio fx-991EX  "`, a description, `Electronics`, `Good`) → success, `SuggestedPrice` equals the fake's value; `CallCount` 1; `LastTitle` is `"Casio fx-991EX"` (trimmed); description, category and condition are passed unchanged.
- Description `null` → success, `LastDescription` is `null`.
- Invalid category (`(Category)99`) → `Listing.CategoryInvalid`; invalid condition (`(Condition)99`) → `Listing.ConditionInvalid`.
- Description of 1001 characters → `Listing.DescriptionTooLong`; exactly 1000 → success; 1000 characters with spaces around → success (the length is checked after trim).
- Title `""` and `"   "` (`[Theory]`) → `Listing.TitleEmpty`; 101 characters → `Listing.TitleTooLong`; exactly 100 → success; 100 characters with spaces around → success.
- Order of the checks: invalid category **and** empty title → `Listing.CategoryInvalid`; description too long **and** empty title → `Listing.DescriptionTooLong`.

Rules for this feature:
- In every failure test: `ErrorType.Validation`, the exact `Error.Code` **and** the exact `Error.Message` from the handler, and `CallCount` 0 (the model is never asked when the input is invalid).
- Build the expected messages for the length errors from `Listing.MaxDescriptionLength` and `Listing.MaxTitleLength`, the same way the handler does.
- Never use the real `PriceSuggester` or a `.zip` model in unit tests.

## Feature: Confirm sale (Sara)

Production code (read it before generating):
- `Domain/Listings/Reservation.cs`: `internal Complete()`: only an `Active` reservation becomes `Completed`, otherwise `Reservation.NotActive`. Tests may call it directly (`InternalsVisibleTo`).
- `Domain/Listings/Listing.cs`: `ConfirmSale(reservationId, currentTime)`: unknown reservation → NotFound `Reservation.NotFound`; not `Active` → `Reservation.NotActive`; `IsExpired(currentTime)` → `Reservation.Expired`; otherwise the reservation is `Completed`, the listing `Sold` and `Version` + 1. `UpdateDetails` on a `Sold` listing → `Listing.Sold` (checked before the other details).
- `Features/Listings/ConfirmSale/`: `ConfirmSaleCommand(ListingId, ReservationId, RequesterId, IsAdmin)`; order in the handler: 404 `Listing.NotFound`, 403 `Listing.NotOwner` (not the seller and not Admin; the buyer cannot confirm), the domain errors, then `Update` and one `CommitAsync`.

Files: `Domain/Listings/ReservationTests.cs` and `ListingTests.cs` (add to them), `Features/Listings/ConfirmSale/ConfirmSaleHandlerTests.cs` (new).

Arrange: a reserved listing is `Listing.Create(...).Value`, `Publish()`, then `Reserve(BuyerId, Now)`. Fixed, named ids: `SellerId`, `BuyerId`, `OtherMemberId`, `AdminId`. The reservation expires at `Now` + 48 h.

Tests to add:
- `Reservation.Complete()`: an active reservation → `Completed`; a cancelled one → `Reservation.NotActive`, status unchanged.
- `Listing.ConfirmSale`: at `Now` + 1 h → success, listing `Sold`, `Version` + 1, reservation `Completed`; unknown reservation id → `Reservation.NotFound`; a cancelled reservation → `Reservation.NotActive`; confirming twice → `Reservation.NotActive`; at exactly `Now` + 48 h → `Reservation.Expired`; at `Now` + 48 h minus 1 second → success. In every failure: status `Reserved` and `Version` unchanged.
- `UpdateDetails` on a sold listing → `Listing.Sold`, details unchanged; with invalid details too (empty title) → still `Listing.Sold` (it is checked first).
- A sold listing cannot be published (`Listing.NotDraft`) or reserved (`Listing.NotActive`).
- Handler: the seller confirms → success, `Sold`, `SaveCount` 1, `UpdateCount` 1; an Admin who is not the seller → success; the buyer → Forbidden `Listing.NotOwner`; another member → Forbidden `Listing.NotOwner`; unknown listing → `Listing.NotFound`; unknown reservation → `Reservation.NotFound`; the clock at `Now` + 48 h → `Reservation.Expired`. Order: unknown listing with another member as requester → `NotFound`; the buyer with an unknown reservation id → `Forbidden` (403 comes before the reservation check). In every failure: `SaveCount` 0, `UpdateCount` 0, listing unchanged.

Rules for this feature:
- Every failure test checks `ErrorType`, the exact `Error.Code` and the exact `Error.Message`.
- Never use real time: `Now` is fixed, the handler gets it through `FixedTimeProvider`.

## Feature: Reservation expiry (Sara)

Production code (read it before generating):
- `Domain/Listings/Reservation.cs`: `internal Expire()`: only an `Active` reservation becomes `Expired`, otherwise `Reservation.NotActive`. Tests may call it directly (`InternalsVisibleTo`).
- `Domain/Listings/Listing.cs`: `ExpireReservations(currentTime)` returns 0 or 1. When the active reservation `IsExpired(currentTime)`: the reservation becomes `Expired`, the listing `Active` again, `Version` + 1, and it returns 1. Otherwise nothing changes and it returns 0.
- `Features/Listings/ExpireReservations/`: `ExpireReservationsCommand()` (a system job, no requester); the handler gets every listing, calls `ExpireReservations(now)`, calls `repository.Update` only for the listings that changed, one `CommitAsync` only when at least one changed, and returns the number expired.

Files: `Domain/Listings/ReservationTests.cs` and `ListingTests.cs` (add to them), `Features/Listings/ExpireReservations/ExpireReservationsHandlerTests.cs` (new).

Arrange: a reserved listing is `Listing.Create(...).Value`, `Publish()`, then `Reserve(BuyerId, Now)`; it expires at `Now` + 48 h. Fixed, named ids: `SellerId`, `BuyerId`, `OtherBuyerId`.

Tests to add:
- `Reservation.Expire()`: an active reservation → `Expired`; a cancelled one → `Reservation.NotActive` with the exact message, status unchanged.
- `Listing.ExpireReservations`: at `Now` + 48 h minus 1 second → 0, listing `Reserved`, `Version` unchanged; at exactly `Now` + 48 h → 1, reservation `Expired`, listing `Active`, `Version` + 1; a cancelled or a completed (sold) reservation → 0, nothing changed; a draft listing with no reservations → 0; calling it twice → the second call returns 0; after expiry another buyer (`OtherBuyerId`) can reserve the listing.
- Handler: no listings → 0, `SaveCount` 0, `UpdateCount` 0; one expired, one still valid and one draft listing → 1, `UpdateCount` 1, `SaveCount` 1, only the expired one changed; two expired → 2, `UpdateCount` 2, `SaveCount` 1 (one commit for all); nothing expired → 0, `SaveCount` 0, `UpdateCount` 0. The clock comes from `FixedTimeProvider`.

Rules for this feature:
- Never use real time: `Now` is fixed.
- Failure tests check `ErrorType`, the exact `Error.Code` and the exact `Error.Message`.

## Feature: Favorites (Anca)

Production code (read it before generating):
- `Domain/Favorites/Favorite.cs`: `Favorite.Create(memberId, listing, createdAt)`: `Guid.Empty` member → `Favorite.MemberEmpty`; the member is the listing's seller → `Favorite.OwnListing`; the listing is `Draft` → `Favorite.ListingNotAvailable`; otherwise a favorite with a new `Id`, the member, `listing.Id` and `createdAt`. `Active`, `Reserved` and `Sold` listings can all be saved.
- `Domain/Favorites/IFavoriteRepository.cs`: `AddAsync` (false = duplicate Id), `GetAsync(memberId, listingId)` (null when the member has not saved that listing), `GetByMemberAsync(memberId)`, `Delete(favorite)`.
- `Features/Favorites/AddFavorite/`: `AddFavoriteCommand(MemberId, ListingId)`. Order in the handler: 404 `Listing.NotFound`, 404 `Member.NotFound`, the domain errors of `Favorite.Create`, 409 `Favorite.AlreadyExists` (the member already saved this listing), 409 `Favorite.Duplicate` (`AddAsync` returned false), then one `CommitAsync`. Returns `AddFavoriteResponse(Id, ListingId, CreatedAt)`.
- `Features/Favorites/RemoveFavorite/`: `RemoveFavoriteCommand(MemberId, ListingId)`. No favorite of this member for this listing → 404 `Favorite.NotFound`; otherwise `Delete` and one `CommitAsync`, returns the listing id.
- `Features/Favorites/GetMyFavorites/`: `GetMyFavoritesQuery(MemberId, Page = 1, PageSize = 20)`, `MaxPageSize` 100. `Page` < 1 → `Favorites.InvalidPage`; `PageSize` < 1 or > 100 → `Favorites.InvalidPageSize`. Only the member's favorites whose listing exists, newest first (`CreatedAt` descending, then `ListingId`), then paged. `Count` = items on the page, `TotalCount` = all matching favorites.

New fake `Fakes/FakeFavoriteRepository.cs`, built like `FakeListingRepository`: implements `IFavoriteRepository` over a `List<Favorite>` exposed as `Items`; `RejectAdd` (bool, default false: `AddAsync` returns false without storing); `DeleteCount` that counts `Delete` calls. `GetAsync` and `GetByMemberAsync` read `Items`; `GetByMemberAsync` returns a snapshot (`ToList()`).

Files: `Domain/Favorites/FavoriteTests.cs`, `Features/Favorites/AddFavorite/AddFavoriteHandlerTests.cs`, `Features/Favorites/RemoveFavorite/RemoveFavoriteHandlerTests.cs`, `Features/Favorites/GetMyFavorites/GetMyFavoritesHandlerTests.cs` (all new).

Arrange: a published listing is `Listing.Create(SellerId, ...).Value` then `Publish()`; a reserved one also `Reserve(OtherMemberId, Now)`. A favorite in the fake is `Favorite.Create(memberId, listing, createdAt).Value`, with `createdAt` chosen by the test (for example `Now.AddHours(-2)`) to control the order. For `AddFavorite` the member must exist in `FakeMemberRepository`: create it with `Member.Create(...)` and use its `member.Id`. Fixed, named ids for the rest: `SellerId`, `OtherMemberId`. `Now` is fixed and reaches the handler through `FixedTimeProvider`.

Tests to add:
- `Favorite.Create`: a published listing of someone else → success with a non-empty `Id`, the member id, `listing.Id` and `createdAt`; `Guid.Empty` member → `Favorite.MemberEmpty`; the seller → `Favorite.OwnListing`; a draft → `Favorite.ListingNotAvailable`; a reserved listing → success; a sold listing (published, reserved, `ConfirmSale`) → success. Two calls give two different `Id`s.
- `AddFavoriteHandler`: success → the response has the favorite's `Id`, the listing id and `Now`, one favorite in the fake with this member and listing, `SaveCount` 1; unknown listing → NotFound `Listing.NotFound`; unknown member → NotFound `Member.NotFound`; unknown listing and unknown member together → `Listing.NotFound` (the listing is checked first); the seller → `Favorite.OwnListing`; a draft → `Favorite.ListingNotAvailable`; the member already saved this listing → Conflict `Favorite.AlreadyExists`, still exactly one favorite; the same member saving another listing → success (two favorites); `RejectAdd = true` → Conflict `Favorite.Duplicate`. In every failure `SaveCount` 0 and nothing new in the fake.
- `RemoveFavoriteHandler`: success → returns the listing id, the favorite is gone from the fake, `DeleteCount` 1, `SaveCount` 1; no favorite for this listing → NotFound `Favorite.NotFound`; another member's favorite for the same listing → NotFound `Favorite.NotFound` and that favorite is still in the fake. In every failure `DeleteCount` 0 and `SaveCount` 0.
- `GetMyFavoritesHandler`: no favorites → empty `Items`, `Count` 0, `TotalCount` 0; two favorites of the member → newest first, each item has the listing's id, title, category, condition, price (`Price.Amount`), status and the favorite's `CreatedAt` as `FavoritedAt`; two favorites with the same `CreatedAt` → ordered by `ListingId`; another member's favorites are not returned; a favorite whose listing is not in `FakeListingRepository` is not returned and not counted; three favorites with `Page` 2 and `PageSize` 2 → one item (the oldest), `Count` 1, `TotalCount` 3, `Page` 2, `PageSize` 2; `Page` 1 and `PageSize` 1 → the newest only; `PageSize` 100 → success; `Page` 0 → `Favorites.InvalidPage`; `PageSize` 0 and 101 → `Favorites.InvalidPageSize`; the default query (only `MemberId`) → `Page` 1, `PageSize` 20. The fakes are unchanged after every call.

Rules for this feature:
- Every failure test checks `ErrorType`, the exact `Error.Code` and the exact `Error.Message`.
- Never use real time: `Now` is fixed.

## Feature: Refresh token and logout (Carina)

Production code (written by hand, read it before generating):
- `Domain/Members/RefreshToken.cs`: `RefreshToken.Create(memberId, token, now)` stores only `Hash(token)` (SHA-256, 64 upper-case hex characters), never the token itself; `ExpiresAt = now + Lifetime` (7 days). `IsActive(now)` is true when `RevokedAt` is null and `now < ExpiresAt`. `Revoke(now)` sets `RevokedAt` only the first time. `RefreshToken.Invalid` is a `Validation` error with code `Auth.InvalidRefreshToken` and message `The refresh token is not valid.`
- `Domain/Members/IRefreshTokenRepository.cs`: `Add`, `GetByHashAsync`, `Update`.
- `Common/Auth/ITokenService.cs`: new method `CreateRefreshToken()`.
- `Features/Auth/Login/LoginHandler.cs`: the constructor now also takes `IRefreshTokenRepository`, `IUnitOfWork` and `TimeProvider`, after the three old parameters. On success it creates one refresh token, adds it and calls `CommitAsync` once. `LoginResponse` has a new field `RefreshToken`.
- `Features/Auth/Refresh/RefreshHandler.cs`, in this order: empty or whitespace token → `Invalid`; no token with that hash → `Invalid`; token not active (revoked or expired) → `Invalid`; member not found → `Invalid`; otherwise it revokes the old token, calls `Update`, adds a new token for the same member, creates the access token and calls `CommitAsync` once.
- `Features/Auth/Logout/LogoutHandler.cs`: empty token, unknown token or token not active → `Invalid`; otherwise `Revoke(now)`, `Update`, one `CommitAsync`, and it returns the token's `Id`.

Fakes (hand-written, in `Fakes/`):
- `FakeTokenService`: add `CreateRefreshToken()`, which returns `"refresh-1"`, `"refresh-2"`, ... from a counter, and a public `RefreshTokenCount`. Do not change `CreateToken`.
- New `FakeRefreshTokenRepository`: `Items` (`Dictionary<Guid, RefreshToken>` by `Id`); `Add` stores; `GetByHashAsync` returns the item with the same `TokenHash`, or null; `Update` stores and increments a public `UpdateCount`.

Update the existing tests (do not delete any):
- `Features/Auth/Login/LoginHandlerTests.cs`: every `new LoginHandler(...)` also gets `new FakeRefreshTokenRepository()`, `new FakeUnitOfWork()` and `new FixedTimeProvider(Now)` at the end, so the tests keep testing what they tested before.

Tests to add:
- `Domain/Members/RefreshTokenTests.cs` (new):
  - `Create` → `MemberId` and `CreatedAt` as given, `ExpiresAt` = `Now.AddDays(7)`, `RevokedAt` null, `Id` not empty, `TokenHash` = `RefreshToken.Hash(token)` and different from the token.
  - `Hash`: the same text gives the same hash; two different texts give different hashes; the hash matches `^[0-9A-F]{64}$`.
  - `IsActive`: true one second before `ExpiresAt`; false exactly at `ExpiresAt`; false after `Revoke`.
  - `Revoke` called twice: `RevokedAt` keeps the first time.
  - `RefreshToken.Invalid`: code, message and type.
- `LoginHandlerTests` (add to the same file):
  - valid credentials → `RefreshToken` in the response is `"refresh-1"`; the repository has exactly one token, with `MemberId` = the member's id, `TokenHash` = `RefreshToken.Hash("refresh-1")`, `CreatedAt` = `Now`, `ExpiresAt` = `Now.AddDays(7)`; `SaveCount` 1.
  - wrong password → no token stored, `RefreshTokenCount` 0, `SaveCount` 0.
- `Features/Auth/Refresh/RefreshHandlerTests.cs` (new):
  - active token → success: `Token` = `"token-{member.Id}"`, `ExpiresAt` = `FakeTokenService.ExpiresAt`, `RefreshToken` = `"refresh-1"`; the old token has `RevokedAt` = `Now`; the repository has 2 tokens, and the new one belongs to the same member, has `TokenHash` = `RefreshToken.Hash("refresh-1")` and is active; `UpdateCount` 1; `SaveCount` 1.
  - `""` and `"   "` (`[Theory]`) → `Invalid`, `SaveCount` 0.
  - unknown token → `Invalid`, repository unchanged, `SaveCount` 0.
  - revoked token → `Invalid`, no new token, `SaveCount` 0.
  - a token created exactly 7 days before `Now` → `Invalid` (it expires at that moment); a token created 7 days minus 1 second before `Now` → success.
  - a token of a member that is not in `FakeMemberRepository` → `Invalid`, the token is not revoked, `SaveCount` 0.
  - rotation: the Arrange uses the token once with the handler (success); the Act uses the same token again with the same handler and fakes → `Invalid`.
- `Features/Auth/Logout/LogoutHandlerTests.cs` (new):
  - active token → success, returns the token's `Id`, `RevokedAt` = `Now`, `UpdateCount` 1, `SaveCount` 1.
  - `""` and `"   "` (`[Theory]`) → `Invalid`, `SaveCount` 0.
  - unknown token → `Invalid`, `SaveCount` 0.
  - token already revoked → `Invalid`, `RevokedAt` unchanged, `SaveCount` 0.
  - expired token → `Invalid`, `SaveCount` 0.

Rules for this feature:
- Arrange: create tokens with `RefreshToken.Create(...)` and put them straight into `FakeRefreshTokenRepository.Items`. Never call `LoginHandler` to get a token for the refresh or logout tests.
- Every error assertion checks `Type`, `Code` and `Message`.
- Never use real time: `Now` is a fixed `DateTimeOffset`, given to `FixedTimeProvider`.
- Then run the tests with coverage and generate the report as this skill says: `Domain/` and the handlers stay at 100% for lines and branches.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Category suggestion (Anca)

Production code (read it before generating):
- `Common/Categories/ICategorySuggester.cs`: `CategorySuggestion Suggest(string title, string? description)`, where `CategorySuggestion(Category Category, double Confidence)`. The real implementation (`Infrastructure/ML/CategorySuggester.cs`) uses the ML model; unit tests never use it.
- `Features/Listings/SuggestCategory/SuggestCategoryQuery.cs` and `SuggestCategoryHandler.cs`: a query handler (no `IUnitOfWork`). Validation order: description longer than `Listing.MaxDescriptionLength` after trim `Listing.DescriptionTooLong`, empty title `Listing.TitleEmpty`, title longer than `Listing.MaxTitleLength` after trim `Listing.TitleTooLong` (the same codes and messages as `SuggestPrice`). Then it calls the suggester once with the **trimmed** title and the description unchanged, and returns `SuggestCategoryResponse(Category, Confidence)` with the suggester's values.

New fake in `Fakes/` (hand-written, no mocking library):
- `FakeCategorySuggester : ICategorySuggester`: returns the public property `Suggestion` (default `new CategorySuggestion(Category.Electronics, 0.87)`), counts calls in `CallCount`, and remembers `LastTitle` and `LastDescription`.

File: `Features/Listings/SuggestCategory/SuggestCategoryHandlerTests.cs`.

Tests to add:
- Valid query (title `"  Laptop Dell Latitude  "`, a description) → success, `Category` and `Confidence` equal the fake's `Suggestion`; `CallCount` 1; `LastTitle` is `"Laptop Dell Latitude"` (trimmed); the description is passed unchanged.
- The fake set to `new CategorySuggestion(Category.Notes, 0.5)` → the response has `Notes` and `0.5` (the handler does not pick its own values).
- Description `null` → success, `LastDescription` is `null`.
- Description of 1001 characters → `Listing.DescriptionTooLong`; exactly 1000 → success; 1000 characters with spaces around → success (the length is checked after trim).
- Title `""` and `"   "` (`[Theory]`) → `Listing.TitleEmpty`; 101 characters → `Listing.TitleTooLong`; exactly 100 → success; 100 characters with spaces around → success.
- Order of the checks: description too long **and** empty title → `Listing.DescriptionTooLong`.

Rules for this feature:
- In every failure test: `ErrorType.Validation`, the exact `Error.Code` **and** the exact `Error.Message` from the handler, and `CallCount` 0 (the model is never asked when the input is invalid).
- Build the expected messages for the length errors from `Listing.MaxDescriptionLength` and `Listing.MaxTitleLength`, the same way the handler does.
- Never use the real `CategorySuggester` or a `.zip` model in unit tests.

## Feature: Spam and moderation (Anca)

Production code (read it before generating):
- `Domain/Listings/Listing.cs`, new method `Hide()`: `Hidden` → `Listing.AlreadyHidden`; `Draft` or `Sold` → `Listing.CannotHide`; `Active` → `Hidden`, `Version` +1; `Reserved` → its active reservation becomes `Cancelled`, the listing `Hidden`, `Version` +1.
- `Domain/Reports/Report.cs`: `Report.Create(reporterId, listing, reason, createdAt)` checks, in this order: `Guid.Empty` → `Report.ReporterEmpty`; the reporter is the seller → `Report.OwnListing`; the listing is not `Active` or `Reserved` → `Report.ListingNotAvailable`; reason null, empty or blank → `Report.ReasonEmpty`; more than `Report.MaxReasonLength` (500) characters after trim → `Report.ReasonTooLong`. Otherwise it returns a report with a new `Id`, `listing.Id`, the reporter, the **trimmed** reason, `SpamProbability` null and `createdAt`. `Report.CreateAutomatic(listingId, spamProbability, createdAt)`: `ReporterId` null, `Reason` = `Report.AutomaticReason`, the probability. `IsAutomatic` is true only when `ReporterId` is null.
- `Domain/Reports/IReportRepository.cs`: `AddAsync` (false = duplicate Id), `ExistsAsync(reporterId, listingId)`, `GetAllAsync()`.
- `Domain/Favorites/Favorite.cs`: `Favorite.Create` now also refuses a `Hidden` listing with `Favorite.ListingNotAvailable`.
- `Features/Favorites/GetMyFavorites/GetMyFavoritesHandler.cs`: a favorite whose listing is `Hidden` is not returned and not counted in `TotalCount`.
- `Common/Moderation/ISpamDetector.cs`: `SpamCheck Check(string title, string? description, decimal price)`, with `SpamCheck(bool IsSpam, double Probability)`. The real `SpamDetector` uses the ML model; unit tests never use it.
- `Features/Listings/PublishListing/PublishListingHandler.cs` now takes `(IListingRepository, IUnitOfWork, ISpamDetector, IReportRepository, TimeProvider)`. After a successful `Publish()` it calls the detector **once** with the title, the description and `Price.Amount` of the listing; if `IsSpam` is true it adds `Report.CreateAutomatic(listing.Id, probability, now)`. Then `Update` and one `CommitAsync`, as before. On every failure the detector is not called.
- `Features/Moderation/ReportListing/`: `ReportListingCommand(ReporterId, ListingId, Reason)`. Order: 404 `Listing.NotFound`, 404 `Member.NotFound`, the errors of `Report.Create`, 409 `Report.AlreadyExists` (`ExistsAsync` is true), 409 `Report.Duplicate` (`AddAsync` returned false), then one `CommitAsync`. Returns `ReportListingResponse(Id, ListingId, CreatedAt)`.
- `Features/Moderation/GetReportedListings/`: `GetReportedListingsQuery(Page = 1, PageSize = 20)`, `MaxPageSize` 100. `Page` < 1 → `Moderation.InvalidPage`; `PageSize` < 1 or > 100 → `Moderation.InvalidPageSize`. One item per listing that has reports, is in the listing repository and is not `Hidden`: `ListingId`, `Title`, `SellerId`, `Status`, `ReportCount` (all its reports), `FlaggedAsSpam` (it has an automatic report), `SpamProbability` (of the automatic report, else null), `LastReportedAt` (newest `CreatedAt`), `Reasons` (newest first). Order: `ReportCount` descending, then `LastReportedAt` descending, then `ListingId`. Then paged; `Count` = items on the page, `TotalCount` = all items.
- `Features/Moderation/HideListing/`: `HideListingCommand(ListingId)`. Unknown listing → 404 `Listing.NotFound`; then the errors of `Hide()`; otherwise `Update`, one `CommitAsync`, and it returns the listing id.

New fakes in `Fakes/` (hand-written, no mocking library):
- `FakeSpamDetector : ISpamDetector`: returns the public property `Result` (default `new SpamCheck(false, 0.1)`), counts calls in `CallCount`, and remembers `LastTitle`, `LastDescription` and `LastPrice`.
- `FakeReportRepository : IReportRepository`, built like `FakeFavoriteRepository`: a `List<Report>` exposed as `Items`; `RejectAdd` (bool, default false: `AddAsync` returns false without storing); `ExistsAsync` and `GetAllAsync` read `Items`; `GetAllAsync` returns a snapshot (`ToList()`).

Files: `Domain/Reports/ReportTests.cs` (new); `Domain/Listings/ListingTests.cs` and `Domain/Favorites/FavoriteTests.cs` (add tests); `Features/Moderation/ReportListing/ReportListingHandlerTests.cs`, `Features/Moderation/GetReportedListings/GetReportedListingsHandlerTests.cs`, `Features/Moderation/HideListing/HideListingHandlerTests.cs` (new); `Features/Listings/PublishListing/PublishListingHandlerTests.cs` and `Features/Favorites/GetMyFavorites/GetMyFavoritesHandlerTests.cs` (change and add).

Change to the existing `PublishListingHandlerTests`: every `new PublishListingHandler(repository, unitOfWork)` becomes `new PublishListingHandler(repository, unitOfWork, spamDetector, reports, new FixedTimeProvider(Now))` with a `new FakeSpamDetector()` and a `new FakeReportRepository()`. Do not change what the existing tests assert; only add, in their failure tests, that `CallCount` is 0 and no report was added.

Arrange: a published listing is `Listing.Create(SellerId, ...).Value` then `Publish()`; a reserved one also `Reserve(OtherMemberId, Now)`; a sold one also `ConfirmSale(reservation.Id, Now)`. For `ReportListing` the reporter must exist in `FakeMemberRepository` (`Member.Create(...)`, use its `member.Id`). A user report in the fake is `Report.Create(reporterId, listing, "reason", createdAt).Value`, an automatic one `Report.CreateAutomatic(listing.Id, 0.9, createdAt)`, with `createdAt` chosen by the test (for example `Now.AddHours(-2)`) to control the order. `Now` is fixed.

Tests to add:
- `Listing.Hide`: active → success, `Hidden`, `Version` +1; reserved → `Hidden`, the reservation is `Cancelled`, `Version` +1 (only once); draft → `Listing.CannotHide`; sold → `Listing.CannotHide`; hidden → `Listing.AlreadyHidden`. On failure the status and `Version` do not change.
- `Report.Create`: a valid report (reason `"  Fake photos  "`) → success, new non-empty `Id`, `listing.Id`, the reporter, reason `"Fake photos"`, `SpamProbability` null, `IsAutomatic` false, `createdAt`; a reserved listing → success; each error above with the exact code and message (`Report.ListingNotAvailable` for a draft, a sold and a hidden listing); reason `null`, `""` and `"   "` → `Report.ReasonEmpty`; 500 characters → success; 501 → `Report.ReasonTooLong`; 500 characters with spaces around → success. Order: `Guid.Empty` reporter on a draft → `Report.ReporterEmpty`; the seller with an empty reason → `Report.OwnListing`. `Report.CreateAutomatic`: `ReporterId` null, `IsAutomatic` true, `Reason` equals `Report.AutomaticReason`, the probability and `createdAt`. Two calls give two different `Id`s.
- `Favorite.Create`: a hidden listing → `Favorite.ListingNotAvailable`.
- `GetMyFavoritesHandler`: a favorite of a hidden listing (published, then `Hide()`) is not returned and `TotalCount` does not count it, while a favorite of an active listing is returned.
- `PublishListingHandler`: the detector says not spam → success, `CallCount` 1, `LastTitle`, `LastDescription` and `LastPrice` are those of the listing, no report added, `SaveCount` 1; the detector says spam (`new SpamCheck(true, 0.97)`) → success, the listing is `Active`, exactly one report with `IsAutomatic` true, the listing id, `SpamProbability` 0.97 and `CreatedAt` = `Now`, `SaveCount` 1; unknown listing, not the owner and not a draft → `CallCount` 0 and no report.
- `ReportListingHandler`: success → the response has the `Id` of the report, the listing id and `Now`, one report in the fake with this reporter and the trimmed reason, `SaveCount` 1; unknown listing → NotFound `Listing.NotFound`; unknown member → NotFound `Member.NotFound`; both unknown → `Listing.NotFound`; the seller → `Report.OwnListing`; a draft → `Report.ListingNotAvailable`; empty reason → `Report.ReasonEmpty`; the member already reported this listing → Conflict `Report.AlreadyExists`, still one report; another member reporting the same listing → success (two reports); `RejectAdd = true` → Conflict `Report.Duplicate`. In every failure `SaveCount` 0 and nothing new in the fake.
- `GetReportedListingsHandler`: no reports → empty `Items`, `Count` 0, `TotalCount` 0; one listing with two user reports → `ReportCount` 2, `FlaggedAsSpam` false, `SpamProbability` null, `LastReportedAt` the newest, `Reasons` newest first, and every other field from the listing; a listing with an automatic report → `FlaggedAsSpam` true and its probability; a listing with more reports comes first; same `ReportCount` → newest `LastReportedAt` first; same count and same time → ordered by `ListingId`; the reports of a hidden listing are not returned and not counted; a report whose listing is not in `FakeListingRepository` is not returned and not counted; three reported listings with `Page` 2 and `PageSize` 2 → one item, `Count` 1, `TotalCount` 3; `PageSize` 100 → success; `Page` 0 → `Moderation.InvalidPage`; `PageSize` 0 and 101 → `Moderation.InvalidPageSize`; the default query → `Page` 1, `PageSize` 20. The fakes are unchanged after every call.
- `HideListingHandler`: an active listing → success, returns its id, the listing is `Hidden`, `UpdateCount` 1, `SaveCount` 1; unknown listing → NotFound `Listing.NotFound`; a hidden listing → `Listing.AlreadyHidden`; a draft → `Listing.CannotHide`. In every failure `UpdateCount` 0 and `SaveCount` 0.

Rules for this feature:
- Every failure test checks `ErrorType`, the exact `Error.Code` and the exact `Error.Message`. Build the length message from `Report.MaxReasonLength`. The message of `Report.Duplicate` contains the generated Id: use `.Match("A report with id '*' already exists.")`, as for `Favorite.Duplicate`.
- Never use the real `SpamDetector` or a `.zip` model in unit tests. Never use real time: `Now` is fixed.

## Feature: Seller reviews (Anca)

Production code (read it before generating):
- `Domain/Reviews/Review.cs`: `Review.Create(reviewerId, listing, rating, comment, createdAt)` checks, in this order: `Guid.Empty` → `Review.ReviewerEmpty`; the listing is not `Sold` → `Review.SaleNotCompleted`; the reviewer is not the member of the completed reservation (the buyer) → `Review.NotBuyer` (`ErrorType.Forbidden`, also for the seller); rating below `Review.MinRating` (1) or above `Review.MaxRating` (5) → `Review.InvalidRating`; comment longer than `Review.MaxCommentLength` (500) after trim → `Review.CommentTooLong`. Otherwise it returns a review with a new `Id`, `listing.Id`, `listing.SellerId`, the reviewer, the rating, the **trimmed** comment (null, empty or blank → `null`) and `createdAt`.
- `Domain/Reviews/IReviewRepository.cs`: `AddAsync` (false = duplicate Id), `ExistsForListingAsync(listingId)`, `GetBySellerAsync(sellerId)`.
- `Features/Reviews/AddReview/`: `AddReviewCommand(ReviewerId, ListingId, Rating, Comment)`. Order in the handler: 404 `Listing.NotFound`, 404 `Member.NotFound`, the errors of `Review.Create`, 409 `Review.AlreadyExists` (the listing already has a review), 409 `Review.Duplicate` (`AddAsync` returned false), then one `CommitAsync`. Returns `AddReviewResponse(Id, ListingId, SellerId, Rating, Comment, CreatedAt)`.
- `Features/Reviews/GetMemberReviews/`: `GetMemberReviewsQuery(MemberId, Page = 1, PageSize = 20)`, `MaxPageSize` 100. `Page` < 1 → `Reviews.InvalidPage`; `PageSize` < 1 or > 100 → `Reviews.InvalidPageSize` (both checked before the member); unknown member → 404 `Member.NotFound`. The reviews where the member is the seller, newest first (`CreatedAt` descending, then `Id`), then paged. `AverageRating` = the average of **all** their ratings (not only the page), rounded to two decimals (`MidpointRounding.AwayFromZero`), `null` when there are none; `ReviewCount` = all their reviews; `Count` = items on the page. Each item: `Id`, `ListingId`, `ReviewerId`, `Rating`, `Comment`, `CreatedAt`.

New fake `Fakes/FakeReviewRepository.cs`, built like `FakeFavoriteRepository`: a `List<Review>` exposed as `Items`; `RejectAdd` (bool, default false: `AddAsync` returns false without storing); `ExistsForListingAsync` and `GetBySellerAsync` read `Items`; `GetBySellerAsync` returns a snapshot (`ToList()`).

Files: `Domain/Reviews/ReviewTests.cs`, `Features/Reviews/AddReview/AddReviewHandlerTests.cs`, `Features/Reviews/GetMemberReviews/GetMemberReviewsHandlerTests.cs` (all new).

Arrange: a sold listing is `Listing.Create(SellerId, ...).Value`, then `Publish()`, then `var reservation = listing.Reserve(BuyerId, Now).Value`, then `listing.ConfirmSale(reservation.Id, Now)`. A reserved (not sold) listing stops after `Reserve`. For `AddReview` the reviewer must exist in `FakeMemberRepository`: create the buyer with `Member.Create(...)` and use its `member.Id` as the buyer of the reservation. For `GetMemberReviews` the seller must exist in `FakeMemberRepository`, and the reviews in the fake are `Review.Create(buyerId, soldListing, rating, comment, createdAt).Value` on listings of that seller, with `createdAt` chosen by the test (for example `Now.AddHours(-2)`) to control the order. Fixed, named ids: `SellerId`, `BuyerId`, `OtherMemberId`. `Now` is fixed and reaches the handler through `FixedTimeProvider`.

Tests to add:
- `Review.Create`: the buyer of a sold listing, rating 5, comment `"  Great seller  "` → success with a non-empty `Id`, `listing.Id`, `listing.SellerId`, the reviewer, 5, `"Great seller"` and `createdAt`; comment `null`, `""` and `"   "` → success with `Comment` null; rating 1 and 5 → success; rating 0 and 6 → `Review.InvalidRating`; comment of 500 characters → success; 501 → `Review.CommentTooLong`; 500 characters with spaces around → success; `Guid.Empty` → `Review.ReviewerEmpty`; a draft, an active and a reserved listing → `Review.SaleNotCompleted`; another member and the seller → `Review.NotBuyer` with `ErrorType.Forbidden`. Order: `Guid.Empty` on a draft → `Review.ReviewerEmpty`; another member with rating 0 → `Review.NotBuyer`; the buyer with rating 0 on a reserved listing → `Review.SaleNotCompleted`. Two calls give two different `Id`s.
- `AddReviewHandler`: success → the response has the `Id` of the review, the listing id, `SellerId`, the rating, the trimmed comment and `Now`; one review in the fake; `SaveCount` 1; unknown listing → NotFound `Listing.NotFound`; unknown member → NotFound `Member.NotFound`; both unknown → `Listing.NotFound`; not sold → `Review.SaleNotCompleted`; another member → Forbidden `Review.NotBuyer`; rating 6 → `Review.InvalidRating`; the listing already has a review → Conflict `Review.AlreadyExists`, still one review; `RejectAdd = true` → Conflict `Review.Duplicate`. In every failure `SaveCount` 0 and nothing new in the fake.
- `GetMemberReviewsHandler`: a member with no reviews → `AverageRating` null, `ReviewCount` 0, empty `Items`, `Count` 0; ratings 5 and 4 → `AverageRating` 4.5, `ReviewCount` 2, newest first, every field of the items checked; ratings 5, 4 and 4 → `AverageRating` 4.33 (two decimals); two reviews with the same `CreatedAt` → ordered by `Id`; reviews of another seller are not returned and not counted; three reviews with `Page` 2 and `PageSize` 2 → one item (the oldest), `Count` 1, but `ReviewCount` 3 and `AverageRating` over all three; `PageSize` 100 → success; `Page` 0 → `Reviews.InvalidPage`; `PageSize` 0 and 101 → `Reviews.InvalidPageSize`; unknown member → NotFound `Member.NotFound`; `Page` 0 for an unknown member → `Reviews.InvalidPage` (paging is checked first); the default query (only `MemberId`) → `Page` 1, `PageSize` 20. The fakes are unchanged after every call.

Rules for this feature:
- Every failure test checks `ErrorType`, the exact `Error.Code` and the exact `Error.Message`. Build the messages from `Review.MinRating`, `Review.MaxRating` and `Review.MaxCommentLength`, the same way the domain does. The message of `Review.Duplicate` contains the generated Id: use `.Match("A review with id '*' already exists.")`, as for `Favorite.Duplicate`.
- Never use real time: `Now` is fixed.

## Feature: Condition filter (Carina)

Production code: `Features/Listings/GetListings/GetListingsHandler.cs`, the new optional `Condition` filter of `GetListingsQuery`. `Condition` is the **last** parameter of `GetListingsQuery` (after `PageSize`), so existing positional calls keep their meaning; set it with a named argument (`Condition: Condition.Good`).

File: `Features/Listings/GetListings/GetListingsHandlerTests.cs` (add to it, keep every existing test).

Tests to add:
- three Active listings (New, Good, Worn), query with `Condition = Good` → only the Good one, `TotalCount` 1.
- `Category` and `Condition` together → only the listings that match both.
- no `Condition` → every Active listing comes back (unchanged behaviour).

Rules for this feature:
- The handler is a query handler: the repository content is unchanged after every call.
- Never use real time; every `createdAt` is a fixed `DateTimeOffset`.

## Feature: My profile (Carina)

Production code (written by hand, read it before generating):
- `Features/Members/GetMyProfile/GetMyProfileHandler.cs`: a query handler with only `IMemberRepository` (no `IUnitOfWork`). Unknown member → `NotFound` `Member.NotFound`; otherwise `GetMyProfileResponse.From(member)` with `Id`, `Name`, `Email` (the email value), `Role` (as text) and `CreatedAt`. There is no password field in the response.
- `Features/Members/UpdateMyProfile/UpdateMyProfileHandler.cs`: unknown member → `NotFound` `Member.NotFound`; otherwise `member.Update(command.Name, member.Email.Value)`, so only the name changes and the email stays the same; a validation error from `Update` is returned as it is; then `repository.Update` and one `CommitAsync`.

Files (new): `Features/Members/GetMyProfile/GetMyProfileHandlerTests.cs`, `Features/Members/UpdateMyProfile/UpdateMyProfileHandlerTests.cs`.

Arrange: `FakeMemberRepository`, `FakeUnitOfWork`, a fixed `Now`. Build members with `Member.Register(name, email, new FakePasswordHasher().Hash("secret12"), Now)` (or with `MemberRole.Admin` as the last argument for an Admin) and put them straight into `FakeMemberRepository.Items`.

Tests to add:
- GetMyProfile:
  - a stored Student → success with its `Id`, `Name`, `Email` (lower case), `Role` `"Student"` and `CreatedAt` = `Now`; the repository is unchanged.
  - a stored Admin → `Role` is `"Admin"`.
  - unknown id → `NotFound` `Member.NotFound`.
- UpdateMyProfile:
  - a valid new name → success, returns the member's `Id`; the stored member has the new (trimmed) name and the same email; `UpdateCount` 1; `SaveCount` 1.
  - a name of 1 character → `Validation` `Member.InvalidName`; the name is unchanged; `UpdateCount` 0; `SaveCount` 0.
  - unknown id → `NotFound` `Member.NotFound`; `SaveCount` 0.

Rules for this feature:
- Every error assertion checks `Type`, `Code` and `Message` (exact text from the production code).
- Never use real time.
- Then run the tests with coverage and generate the report as this skill says: `Domain/` and the handlers stay at 100% for lines and branches.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Public profile (Carina)

Production code (written by hand, read it before generating): `Features/Members/GetPublicProfile/GetPublicProfileHandler.cs`, a query handler with `IMemberRepository`, `IListingRepository` and `IReviewRepository` (no `IUnitOfWork`).
- Unknown member → `NotFound` `Member.NotFound`.
- Otherwise: only the listings with `SellerId` = the member's id and `Status` = `Active`, ordered by `CreatedAt` descending, then `Id` ascending, as `PublicListingItem(Id, Title, Price.Amount)`.
- Reviews come from `GetBySellerAsync`: `AverageRating` is null when there are none, otherwise `Math.Round(average, 2)`; `ReviewCount` is their number.
- The response has no email and no role.

File (new): `Features/Members/GetPublicProfile/GetPublicProfileHandlerTests.cs`.

Fakes: `FakeMemberRepository`, `FakeListingRepository`, and `FakeReviewRepository`. If `FakeReviewRepository` already exists in `Fakes/`, use it as it is; if not, add one in the same hand-written style (`Items` by `Id`, `GetBySellerAsync` returns the reviews with that `SellerId`).

Arrange (read `Listing.cs` and `Review.cs` for the exact signatures; fixed `Now` and fixed, named ids such as `SellerId`, `BuyerId`, `OtherSellerId`):
- Draft listing: `Listing.Create(...).Value`. Active: then `Publish()`. Sold: `Publish()`, `Reserve(BuyerId, Now)`, then `ConfirmSale(reservationId, Now)`.
- A review: `Review.Create(BuyerId, soldListing, rating, null, Now).Value` (the sold listing's completed reservation belongs to `BuyerId`).
- Give the listings different fixed `createdAt` values, so the expected order is known.

Tests to add:
- the member has 2 Active, 1 Draft and 1 Sold listing → only the 2 Active ones, newest first, with the right title and price.
- an Active listing of another seller is not included.
- no reviews → `AverageRating` null, `ReviewCount` 0.
- reviews with ratings 5 and 4 → `AverageRating` 4.5, `ReviewCount` 2.
- reviews with ratings 5, 4 and 4 → `AverageRating` 4.33 (rounded to 2 decimals).
- unknown id → `NotFound` `Member.NotFound`.
- In every test the repositories are unchanged after the call (it is a query).

Rules for this feature:
- Every error assertion checks `Type`, `Code` and `Message` (exact text from the production code).
- Never use real time.
- Then run the tests with coverage and generate the report as this skill says: `Domain/` and the handlers stay at 100% for lines and branches.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Minimum category confidence (Diana)

Production code: `Features/Listings/SuggestCategory/SuggestCategoryHandler.cs`, `MinConfidence` = 0.7; `SuggestCategoryResponse.Category` is now nullable.

File: `Features/Listings/SuggestCategory/SuggestCategoryHandlerTests.cs` (add to it). The fake suggester returns a configurable confidence.

Tests to add:
- confidence 0.9 → `Category` is the suggested one.
- confidence exactly 0.7 → `Category` is the suggested one.
- confidence 0.69 → `Category` is null, `Confidence` is still 0.69.
- If existing tests use a confidence below 0.7 and expect a category, raise the fake's confidence in them to 0.9; change nothing else.

## Feature: Maximum price (Diana)

Production code: `Domain/Listings/Money.cs`, `Money.MaxAmount` = 100000.

File: `Domain/Listings/MoneyTests.cs` (add to it).

Tests to add:
- exactly `Money.MaxAmount` → success.
- `Money.MaxAmount + 0.01m` → `Validation`, code `Money.TooHigh`, exact message from the code.
- `Listing.Create` with a price above the maximum → the same error.

## Feature: Price feedback loop (Sara)
Production code (written by hand, read it before generating):
- `Domain/Listings/SaleRecord.cs`: `SaleRecord.Create(...)` returns `Result<SaleRecord>`; prices must be > 0.
- `Features/Listings/ConfirmSale/ConfirmSaleHandler.cs`: new dependencies `ISaleRecordRepository`, `IPriceSuggester`, `ILogger<ConfirmSaleHandler>`. After a successful confirm sale it asks the suggester and adds a `SaleRecord` (same `CommitAsync`). If the suggester throws or returns a price <= 0, the sale still succeeds and no record is added.
- `Features/Admin/PriceAccuracy/PriceAccuracyHandler.cs` (query handler): count, MAE, MAPE, per category, last 10 newest first; with no records count 0 and null metrics.
  Existing tests: `Features/Listings/ConfirmSale/ConfirmSaleHandlerTests.cs` no longer compiles (the constructor has 6 parameters). Update every `new ConfirmSaleHandler(...)` to pass a `FakeSaleRecordRepository`, a fake price suggester and `NullLogger<ConfirmSaleHandler>.Instance`; change nothing else in those tests.
  Fakes: reuse the existing fake price suggester if there is one; otherwise add `FakePriceSuggester` (configurable price, or throws when asked) in the same hand-written style. Add `FakeSaleRecordRepository` (`Items`, `Add`, `GetAllAsync`).
  Tests to add:
- `SaleRecord.Create`: valid → success with all fields; suggested price 0 → validation error; sold price 0 → validation error (exact code and message from the code).
- ConfirmSale success with suggester returning 120 → one record with suggested 120, sold = listing price, the listing's category and condition; `SaveCount` 1.
- ConfirmSale success with suggester throwing → sale succeeds, no record, `SaveCount` 1.
- ConfirmSale success with suggester returning 0 → sale succeeds, no record.
- ConfirmSale failure (any existing failure case) → no record.
- PriceAccuracy: no records → count 0, metrics null; records (suggested 100/sold 80, suggested 50/sold 50) → count 2, MAE 10, MAPE 12.5; per category grouped; last records newest first, at most 10.
  Rules: every error checks type, code and exact message; fixed `Now`; Domain and handlers stay at 100% lines and branches.

## Feature: Change password (Carina)

Production code (written by hand, read it before generating):
- `Domain/Members/Member.cs`, `ChangePassword(newPasswordHash)`: an empty or whitespace hash → `Validation` `Member.PasswordRequired` ("A password is required."); otherwise it sets `PasswordHash` and returns the same member.
- `Features/Auth/ChangePassword/ChangePasswordHandler.cs`, in this order: member not found → `NotFound` `Member.NotFound`; `PasswordHash` null or `Verify` false → `Validation` `Auth.InvalidCredentials` ("The email or the password is wrong."); new password null, empty or shorter than `RegisterHandler.MinPasswordLength` (8) → `Validation` `Auth.WeakPassword`; `NewPassword` different from `ConfirmNewPassword` → `Validation` `Auth.PasswordsDoNotMatch`; otherwise `Hash(new)`, `ChangePassword`, then every active refresh token of the member (`IRefreshTokenRepository.GetActiveByMemberAsync(member.Id, now)`) is `Revoke(now)` and `refreshTokens.Update`, then `repository.Update`, one `CommitAsync` (the same commit as the new password), and it returns the member's `Id`. The constructor is `(IMemberRepository, IPasswordHasher, IRefreshTokenRepository, IUnitOfWork, TimeProvider)`; the existing tests get `new FakeRefreshTokenRepository()` and `new FixedTimeProvider(Now)` and keep every assertion.
- A successful change revokes every active refresh token of the member (`RevokedAt` = `Now`, `refreshTokens.UpdateCount` = number of active tokens); tokens of other members and tokens already revoked or expired are untouched. Every failure (unknown member, wrong current password, member without a password, weak password, confirmation different, empty hash from the hasher) revokes nothing (`RevokedAt` null, `refreshTokens.UpdateCount` 0) and commits nothing.

Files: `Domain/Members/MemberTests.cs` (add to it), `Features/Auth/ChangePassword/ChangePasswordHandlerTests.cs` (new). Use the existing `FakeMemberRepository`, `FakePasswordHasher` and `FakeUnitOfWork`; read them first to see how the fake hash is built and what they count.

Tests to add:
- `Member.ChangePassword`: a hash → stored, the same instance is returned; `""` and `"   "` (`[Theory]`) → `Member.PasswordRequired`, the hash is unchanged.
- success → `PasswordHash` is the fake hash of the new password, returns the member's `Id`, `UpdateCount` 1, `SaveCount` 1.
- wrong current password → `Auth.InvalidCredentials`; hash unchanged; `UpdateCount` 0; `SaveCount` 0.
- a member without a password (`Member.Create`) → `Auth.InvalidCredentials`.
- new password of 7 characters → `Auth.WeakPassword`; exactly 8 characters → success (the boundary); empty → `Auth.WeakPassword`.
- confirmation different → `Auth.PasswordsDoNotMatch`; `SaveCount` 0.
- unknown member → `NotFound` `Member.NotFound`; `SaveCount` 0.
- the `changed.IsFailure` branch of the handler: `FakePasswordHasher` never returns an empty hash, so add one small private class in `ChangePasswordHandlerTests.cs` that implements `IPasswordHasher`, whose `Hash` returns `""` and `Verify` returns `true` → `Validation` `Member.PasswordRequired` (from `Member.ChangePassword`); the hash is unchanged; `UpdateCount` 0; `SaveCount` 0. This extra hasher is allowed only for this test.

Rules for this feature:
- Every error assertion checks `Type`, `Code` and `Message` (exact text from the production code).
- Never use real time.
- Then run the tests with coverage and generate the report as this skill says: `Domain/` and the handlers stay at 100% for lines and branches.
- If a branch of `ChangePasswordHandler` or `Member.ChangePassword` still cannot be reached with these fakes, stop and report it; do not remove code from `src/`.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Validation thresholds (Anca)

Production code (read it before generating): the minimum confidence of the category suggestion is no longer a constant in the handler. `SuggestCategoryHandler(ICategorySuggester suggester, IOptions<CategorySuggestionOptions> options)` returns the category only when `suggestion.Confidence >= options.Value.MinConfidence`, otherwise `Category` null (the confidence is always returned). `CategorySuggestionOptions` is in `Common/Categories/`, property `MinConfidence` (default 0.6). `SuggestCategoryHandler.MinConfidence` does not exist any more.

File: `Features/Listings/SuggestCategory/SuggestCategoryHandlerTests.cs` (update it).

Changes to the existing tests (keep every test, its name and its assertions):
- Build the handler with `new SuggestCategoryHandler(suggester, Options.Create(new CategorySuggestionOptions { MinConfidence = 0.7 }))` in every test, through one private helper in the class, so the tests written for the 0.7 limit keep their meaning (0.9 and exactly 0.7 give the category, 0.69 gives null).

Tests to add:
- `MinConfidence` 0.6 and a suggestion with confidence 0.6 → the category is returned (the limit is inclusive); with confidence 0.59 → `Category` null and `Confidence` 0.59.
- `MinConfidence` 0.95 and confidence 0.9 → `Category` null: the handler uses the configured value, not a fixed one.
- Each of these checks that the fake suggester was called once with the trimmed title.

Rules for this feature:
- `Options.Create` comes from `Microsoft.Extensions.Options`; never mock `IOptions`.
- Never use real time.

## Feature: Similar listings (Anca)

Production code (read it before generating): `Features/Listings/GetSimilarListings/GetSimilarListingsHandler.cs`, a query handler with `IListingRepository` and `ISimilarListingsFinder` (`Common/Similarity/`, method `Similarities(ListingText target, IReadOnlyList<ListingText> candidates)` returning one similarity per candidate, in the same order). `GetSimilarListingsQuery.MaxResults` is 5.
- Unknown id → `NotFound` `Listing.NotFound` (message `Listing '<id>' was not found.`); the finder is not called.
- The target can have any status. The candidates are every `Active` listing except the target; when there is none, the result is an empty list and the finder is not called.
- The finder gets the target's title and description and the candidates' titles and descriptions. The items are ordered by similarity (highest first), equal similarities by `CreatedAt` (newest first) then by `Id`; at most 5; each item has id, title, category, condition, price and the similarity rounded to two decimals (`MidpointRounding.AwayFromZero`).

New fake: `Fakes/FakeSimilarListingsFinder.cs` implementing `ISimilarListingsFinder`: the test gives a similarity per candidate title (a dictionary; a title not in it gets 0); it records the call count, the last target and the last candidates.

File: `Features/Listings/GetSimilarListings/GetSimilarListingsHandlerTests.cs` (new).

Tests to add:
- unknown id → `NotFound` `Listing.NotFound` with the exact message; finder call count 0.
- the target is the only `Active` listing (the others are a draft, a reserved, a sold and a hidden listing) → success with an empty list; finder call count 0.
- with a draft target and three `Active` listings → success; the finder got the target's title and description and exactly the three `Active` listings (never the target, never a non-`Active` one).
- seven `Active` candidates with different similarities → five items, highest similarity first.
- two candidates with the same similarity and different `CreatedAt` → the newer first; same similarity and same `CreatedAt` → the smaller `Id` first.
- similarities 0.456 and 0.125 → 0.46 and 0.13 in the items; the item carries the candidate's id, title, category, condition and price.
- the repository content is unchanged after every call.

Rules for this feature:
- Never use real time: every `createdAt` is a fixed `DateTimeOffset`.
- Build hidden, reserved and sold listings through the domain methods (`Publish`, `Reserve`, `ConfirmSale`, `Hide`), like the other handler tests.

## Feature: Password reset (Sara)

Production code (written by hand, read it before generating):
- `Domain/Members/PasswordResetToken.cs`: the factory returns the token and the plain value once; only the SHA-256 hash is stored; the token is valid 30 minutes; `MarkUsed` makes it single use; an expired or already used token is rejected by `IsValid(now)`.
- `Features/Auth/ForgotPassword/ForgotPasswordHandler.cs`: unknown email → success (the same response as a known email), no email is sent, no token saved; known email → one token saved and one email sent whose body contains the plain token; if the handler invalidates old tokens, it does so before saving the new one.
- `Features/Auth/ResetPassword/ResetPasswordHandler.cs`: a valid token and a matching strong password → the member's hash is the fake hash of the new password, the token is used, `SaveCount` 1; an unknown, expired or already used token → `Validation` `Auth.InvalidResetToken`; a weak password → `Validation` (`Auth.WeakPassword`).
- `Infrastructure/Mailing/LoggingEmailSender.cs` and `Infrastructure/Mailing/SmtpEmailSender.cs`: only what can be tested without a real SMTP server (the logger message for `LoggingEmailSender`; for `SmtpEmailSender` only what reads from `IOptions<EmailOptions>` and the environment variables, never an actual `SendAsync` to a server).

Fakes: `FakePasswordResetTokenRepository` (new, same hand-written style, `Items` by `Id`, `AddAsync`, `GetByHashAsync`, `Update`, `GetActiveByMemberAsync` if the handler uses it; `UpdateCount`), `FakeEmailSender` (new: implements `IEmailSender` and records every sent email in a public `List<(string To, string Subject, string Body)> Sent`), the existing `FakeMemberRepository`, `FakeRefreshTokenRepository`, `FakePasswordHasher`, `FakeUnitOfWork`; fixed `Now` through `FixedTimeProvider`.

Files:
- `Domain/Members/PasswordResetTokenTests.cs` (new).
- `Features/Auth/ForgotPassword/ForgotPasswordHandlerTests.cs` (new).
- `Features/Auth/ResetPassword/ResetPasswordHandlerTests.cs` (new).
- `Infrastructure/Mailing/LoggingEmailSenderTests.cs` (new).
- `Infrastructure/Mailing/SmtpEmailSenderTests.cs` (new).

Tests to add:
- `PasswordResetToken`:
  - the stored hash is not the plain token and equals SHA-256 of it (hex, upper case).
  - `IsValid(now)` is true one second before 30 minutes, false exactly at 30 minutes, false after 30 minutes.
  - `MarkUsed(now)` sets `UsedAt`; a used token is rejected by `IsValid`; calling `MarkUsed` twice keeps the first time.
  - an expired token is rejected even when it has not been used; a used token is rejected even when it has not expired.
- `ForgotPasswordHandler`:
  - unknown email → the response is the same shape as for a known email; no email captured (`FakeEmailSender.Sent` is empty); no token saved; `SaveCount` 0.
  - known email → one token saved for this member, one email to that address whose body contains the plain token; `SaveCount` 1.
  - if the handler invalidates old tokens: an existing active token of the same member is marked used before the new one is saved; a token of another member is not touched. If the handler does not do this, omit these two tests.
- `ResetPasswordHandler`:
  - valid token and matching strong password → success; the member's `PasswordHash` is `FakePasswordHasher.Hash(new)`; the token is marked used; `UpdateCount` 1; `SaveCount` 1.
  - unknown token → `Validation` `Auth.InvalidResetToken` with the exact message, nothing changed, `SaveCount` 0.
  - expired token → `Validation` `Auth.InvalidResetToken` with the exact message, nothing changed, `SaveCount` 0.
  - already used token → `Validation` `Auth.InvalidResetToken` with the exact message, nothing changed, `SaveCount` 0.
  - weak password (shorter than `RegisterHandler.MinPasswordLength`, `[Theory]` with `""` and a 7-character value) → `Validation` with the exact code and message, nothing changed, `SaveCount` 0; a confirmation different from the new password → `Validation` `Auth.PasswordsDoNotMatch`, nothing changed, `SaveCount` 0.
- `LoggingEmailSender`: `SendAsync` writes one log entry at `Information` level whose message contains the `To` and the `Subject`, and never the `Body` (assert through a captured `ILogger<LoggingEmailSender>` or an `ITestOutputHelper`-style logger). No other side effect; `Task` completed.
- `SmtpEmailSender`: only what can be tested without a real server: `IOptions<EmailOptions>` with `Host` null → a `SendAsync` call throws (the constructor or the call rejects a missing host, depending on the production code — assert what the code actually does); when `Email__Username` is set, the credentials are read from the environment variables (through a small seam if `SmtpEmailSender` exposes one; otherwise this test is not written). Never open an SMTP connection and never write the port or the TLS flag to disk.

Rules for this feature:
- Every error assertion checks `Type`, `Code` and `Message` (exact text from the production code). Build the length and lifetime constants from the production code (`PasswordResetToken.Lifetime`, `RegisterHandler.MinPasswordLength`), not hard-coded values.
- Never use real time: `Now` is a fixed `DateTimeOffset`, given to `FixedTimeProvider`. The 30-minute boundary is `Now.Add(PasswordResetToken.Lifetime)` and `Now.Add(PasswordResetToken.Lifetime).AddSeconds(-1)`.
- Never send a real email and never open an SMTP connection: the handler tests use `FakeEmailSender` and the `SmtpEmailSender` tests stop at what the class does without a server.
- Then run the tests with coverage and generate the report as this skill says: `Domain/` and the handlers stay at 100% for lines and branches.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.


## Feature: Conversations (Anca)

Production code (read it before generating):
- `Domain/Conversations/Conversation.cs`:
    - `Conversation.Start(buyerId, listing, text, now)` checks, in this order: `Guid.Empty` → `Conversation.BuyerEmpty`; the buyer is the seller → `Conversation.OwnListing`; the listing is not `Active` or `Reserved` (draft, sold, hidden) → `Conversation.ListingNotAvailable`; then the errors of the first message (see `Send`). Otherwise a conversation with a new `Id`, `listing.Id`, `listing.SellerId`, the buyer, `CreatedAt` and `LastMessageAt` = `now`, and one message (number 1, from the buyer). The first three checks are in `Conversation.Open(buyerId, listing, now)`, which `Start` calls: the same errors in the same order, and on success a conversation with **no** message (both read marks 0); `MakeOffer` uses it.
    - `Send(senderId, text, now)` checks, in this order: the sender is neither the buyer nor the seller → `Conversation.NotParticipant` (`ErrorType.Forbidden`); the text is null, empty or blank → `Message.Empty`; longer than `Message.MaxTextLength` (1000) after trim → `Message.TooLong`. Otherwise it adds a message with a new `Id`, the conversation id, `Number` = count + 1, the sender, the **trimmed** text and `now`, sets `LastMessageAt` = `now` and returns the message. A failed `Send` changes nothing.
    - `IsParticipant(memberId)`; `OtherParticipant(memberId)`: the buyer for the seller, the seller for anyone else.
- `Domain/Conversations/IConversationRepository.cs`: `AddAsync`, `GetByIdAsync`, `GetByListingAndBuyerAsync(listingId, buyerId)`, `GetForMemberAsync(memberId)` (buyer or seller).
- `Features/Conversations/StartConversation/`: `StartConversationCommand(BuyerId, ListingId, Text)`. Order: 404 `Listing.NotFound`, 404 `Member.NotFound`; if the buyer already has a conversation about this listing, the message is sent in it (`Send` errors), otherwise `Conversation.Start` (its errors) and `AddAsync`; then one `CommitAsync`. Returns `MessageResponse(ConversationId, Id, Number, SenderId, Text, SentAt)`.
- `Features/Conversations/SendMessage/`: `SendMessageCommand(SenderId, ConversationId, Text)`. 404 `Conversation.NotFound`, then the `Send` errors, then one `CommitAsync`. Same `MessageResponse`.
- `Features/Conversations/GetConversation/`: `GetConversationQuery(MemberId, ConversationId)`. 404 `Conversation.NotFound`; not the buyer or the seller → Forbidden `Conversation.NotParticipant` (message `Only the buyer and the seller can read this conversation.`). Returns the id, listing id and title, seller id and name, buyer id and name, `CreatedAt` and the messages ordered by `Number`.
- `Features/Conversations/GetMyConversations/`: `GetMyConversationsQuery(MemberId)`. Every conversation where the member is the buyer or the seller; each item: id, listing id and title, the other member's id and name, the text, sender and time of the last message (highest `Number`; text and sender are null and `LastMessageIsSuspicious` false when an offer opened the conversation and nobody wrote yet), `LastMessageAt`, the message count; ordered by `LastMessageAt` descending, then by `Id`. `Count` = number of items. No conversation → empty list (the listing and member repositories are not needed).

New fake `Fakes/FakeConversationRepository.cs`: a `List<Conversation>` exposed as `Items`; `AddAsync` stores; the three reads look in `Items` (`GetForMemberAsync` returns a snapshot with `ToList()`).

Files: `Domain/Conversations/ConversationTests.cs`, `Features/Conversations/StartConversation/StartConversationHandlerTests.cs`, `Features/Conversations/SendMessage/SendMessageHandlerTests.cs`, `Features/Conversations/GetConversation/GetConversationHandlerTests.cs`, `Features/Conversations/GetMyConversations/GetMyConversationsHandlerTests.cs` (all new).

Arrange: fixed, named ids `SellerId`, `BuyerId`, `OtherMemberId`; a published listing is `Listing.Create(SellerId, ...).Value` then `Publish()`; reserved, sold and hidden through the domain methods (`Reserve`, `ConfirmSale`, `Hide`). For the handlers the members must exist in `FakeMemberRepository` (create them with `Member.Create(...)` and use their `Id`s) and the listings in `FakeListingRepository`. `Now` is fixed and reaches the handlers through `FixedTimeProvider`; for later messages call `Send` with `Now.AddMinutes(...)`.

Tests to add:
- `Conversation.Start`: an active listing and `"  Mai e disponibil?  "` → success with a non-empty `Id`, `listing.Id`, `SellerId`, the buyer, `CreatedAt` and `LastMessageAt` = `Now`, one message with number 1, the buyer, `"Mai e disponibil?"`, `Now` and the conversation id; a reserved listing → success; a draft, a sold and a hidden listing → `Conversation.ListingNotAvailable`; the seller → `Conversation.OwnListing`; `Guid.Empty` → `Conversation.BuyerEmpty`; text `null`, `""`, `"   "` → `Message.Empty`; 1000 characters → success; 1001 → `Message.TooLong`. Order: `Guid.Empty` on a draft → `Conversation.BuyerEmpty`; the seller on a draft → `Conversation.OwnListing`; empty text on a draft → `Conversation.ListingNotAvailable`.
- `Send`: the seller answers → number 2, `LastMessageAt` is the new time; the buyer again → number 3; another member → Forbidden `Conversation.NotParticipant`, still the same messages and `LastMessageAt`; empty and too long text → their errors, nothing added; another member with an empty text → `Conversation.NotParticipant`. `IsParticipant` true for the two, false for another member; `OtherParticipant` gives the buyer for the seller and the seller for the buyer.
- `StartConversationHandler`: no conversation yet → the response (conversation id of the stored conversation, number 1, the buyer, the trimmed text, `Now`), one conversation in the fake, `SaveCount` 1; the buyer already has one → the message is added to it (number 2), still one conversation, `SaveCount` 1; the existing conversation's listing is now sold → the message is still sent; unknown listing → `Listing.NotFound`; unknown member → `Member.NotFound`; both unknown → `Listing.NotFound`; the seller → `Conversation.OwnListing`; a draft → `Conversation.ListingNotAvailable`; empty text, new and existing conversation → `Message.Empty`. In every failure `SaveCount` 0 and nothing new in the fake.
- `SendMessageHandler`: the seller answers → the response (number 2, the seller, the trimmed text, `Now`), the message is in the stored conversation, `SaveCount` 1; unknown conversation → `Conversation.NotFound`; another member → Forbidden `Conversation.NotParticipant`; empty and too long → their errors. In every failure `SaveCount` 0 and no new message.
- `GetConversationHandler`: as the buyer and as the seller → every field, messages in number order (seed three messages); another member → Forbidden `Conversation.NotParticipant`; unknown → `Conversation.NotFound`. The fakes are unchanged after every call.
- `GetMyConversationsHandler`: a member with no conversation → empty list, `Count` 0; the seller with two conversations (two buyers, two listings) → both, the one with the latest message first, other member = the buyer, every field checked (last message text and sender, count); the buyer → other member = the seller; conversations of other members are not returned; two conversations with the same `LastMessageAt` → ordered by `Id`. The fakes are unchanged after every call.

Rules for this feature:
- Every failure test checks `ErrorType`, the exact `Error.Code` and the exact `Error.Message`; build the `Message.TooLong` message from `Message.MaxTextLength`.
- Never use real time: `Now` is fixed.

## Feature: Listing photos (Anca)

Production code (read it before generating):
- `Domain/Photos/PhotoFormat.cs`: `PhotoFormat.Detect(bytes)` → `PhotoFormat.Jpeg` (starts with `FF D8 FF`), `PhotoFormat.Png` (`89 50 4E 47 0D 0A 1A 0A`), `PhotoFormat.WebP` (`"RIFF"`, any 4 bytes, `"WEBP"`, so at least 12 bytes), otherwise `null`. Each format has `Extension` (`.jpg`, `.png`, `.webp`) and `ContentType` (`image/jpeg`, `image/png`, `image/webp`).
- `Domain/Photos/Photo.cs`: `Photo.Create(uploaderId, listing, existingCount, content, createdAt)` checks, in this order: the uploader is not the seller → `Photo.NotSeller` (`ErrorType.Forbidden`); `existingCount` ≥ `Photo.MaxPerListing` (5) → `Photo.LimitReached`; empty content → `Photo.Empty`; more than `Photo.MaxSizeBytes` (2 MB = 2 097 152 bytes) → `Photo.TooLarge`; unknown format → `Photo.InvalidFormat`. Otherwise a photo with a new `Id`, `listing.Id`, `FileName` = `<Id><extension>`, the format's `ContentType`, `SizeBytes` = content length and `createdAt`. Any listing status is accepted.
- `Common/Storage/IPhotoStorage.cs`: `SaveAsync(listingId, fileName, content)`, `OpenRead(listingId, fileName)` (null when missing), `Delete(listingId, fileName)`, `DeleteListing(listingId)`.
- `Features/Photos/UploadPhoto/`: `UploadPhotoCommand(UploaderId, ListingId, Content)`. 404 `Listing.NotFound`, then the errors of `Photo.Create` (with the listing's current photo count), then the file is saved, the photo added and one `CommitAsync`. Returns `PhotoResponse(Id, ListingId, Url = "/api/v1/photos/<Id>", ContentType, SizeBytes, CreatedAt)`.
- `Features/Photos/GetListingPhotos/`: 404 `Listing.NotFound`; the listing's photos ordered by `CreatedAt`, then `Id`; `Count`.
- `Features/Photos/GetPhotoFile/`: 404 `Photo.NotFound` when the photo is unknown **or** its file is missing in the storage; otherwise `PhotoFile(Content, ContentType)`.
- `Features/Photos/DeletePhoto/`: `DeletePhotoCommand(RequesterId, ListingId, PhotoId)`. 404 `Listing.NotFound`; not the seller → Forbidden `Photo.NotSeller`; unknown photo or a photo of another listing → 404 `Photo.NotFound`; then the photo is removed, one `CommitAsync`, then the file is deleted. Returns the photo id.
- `Features/Listings/DeleteListing/DeleteListingHandler.cs`: has a new third constructor parameter `IPhotoStorage`; after a successful delete (after `CommitAsync`) it calls `DeleteListing(listing.Id)`; on a failure it does not.

New fakes:
- `Fakes/FakePhotoRepository.cs`: a `List<Photo>` exposed as `Items`; `AddAsync` stores; the reads look in `Items` (`GetByListingAsync` returns a snapshot with `ToList()`); `Delete` removes.
- `Fakes/FakePhotoStorage.cs`: a dictionary `(listingId, fileName) → bytes` exposed as `Files`; `SaveAsync` stores, `OpenRead` returns a `MemoryStream` of the bytes or null, `Delete` removes the entry, `DeleteListing` removes every entry of the listing and records the id in `DeletedListings`.

Files: `Domain/Photos/PhotoFormatTests.cs`, `Domain/Photos/PhotoTests.cs`, `Features/Photos/UploadPhoto/UploadPhotoHandlerTests.cs`, `Features/Photos/GetListingPhotos/GetListingPhotosHandlerTests.cs`, `Features/Photos/GetPhotoFile/GetPhotoFileHandlerTests.cs`, `Features/Photos/DeletePhoto/DeletePhotoHandlerTests.cs` (all new); `Features/Listings/DeleteListing/DeleteListingHandlerTests.cs` (change, see below).

Arrange: fixed, named ids `SellerId`, `OtherMemberId`; a listing is `Listing.Create(SellerId, ...).Value`. Test images are byte arrays built from the signatures above followed by zeros (for example `[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, …]`); write them as `static readonly` fields. `Now` is fixed and reaches the handlers through `FixedTimeProvider`.

Tests to add:
- `PhotoFormat.Detect`: a JPEG, a PNG and a WebP start → the right format with its extension and content type; a GIF (`"GIF89a"`), random bytes, an empty array, only `"RIFF"` (4 bytes), `"RIFF"` + 4 bytes + `"WAVE"` → null; the first 2 bytes of a JPEG only → null.
- `Photo.Create`: the seller with a PNG and 0 photos → success with every field (`FileName` = `<Id>.png`, `image/png`, the length, `Now`); a JPEG → `.jpg`, a WebP → `.webp`; another member → Forbidden `Photo.NotSeller`; `existingCount` 4 → success, 5 → `Photo.LimitReached`; empty → `Photo.Empty`; exactly `MaxSizeBytes` bytes (PNG start) → success; one byte more → `Photo.TooLarge`; a GIF → `Photo.InvalidFormat`. Order: another member with 5 photos → `Photo.NotSeller`; the seller with 5 photos and empty content → `Photo.LimitReached`; empty content can never be checked for its format → `Photo.Empty`. Two calls give two different `Id`s.
- `UploadPhotoHandler`: success → the response (`Url` = `/api/v1/photos/<Id>`), one photo in the fake repository, the bytes in `FakePhotoStorage.Files` under `(listing.Id, FileName)`, `SaveCount` 1; the listing already has 5 photos in the fake → `Photo.LimitReached`; unknown listing → `Listing.NotFound`; another member → Forbidden `Photo.NotSeller`; a GIF → `Photo.InvalidFormat`. In every failure `SaveCount` 0, nothing in the repository and nothing in the storage.
- `GetListingPhotosHandler`: three photos with different `CreatedAt` (seed them in the wrong order) → in `CreatedAt` order with every field; the same `CreatedAt` → by `Id`; photos of another listing are not returned; a listing with no photo → empty list, `Count` 0; unknown listing → `Listing.NotFound`. The fakes are unchanged.
- `GetPhotoFileHandler`: a photo whose file is in the storage → the bytes (read the stream) and the content type; a photo whose file is not in the storage → `Photo.NotFound`; unknown id → `Photo.NotFound`.
- `DeletePhotoHandler`: the seller → success with the photo id, the photo removed from the repository and its file from the storage, `SaveCount` 1, the other photos and files untouched; another member → Forbidden `Photo.NotSeller`; unknown listing → `Listing.NotFound`; unknown photo → `Photo.NotFound`; a photo of another listing of the same seller → `Photo.NotFound`. In every failure `SaveCount` 0 and nothing removed.
- `DeleteListingHandlerTests` (change, keep every test and name): build the handler with a `FakePhotoStorage` as the third argument in every test; in the success test also check that `DeletedListings` contains the listing id; in every failure test check that `DeletedListings` is empty.

Rules for this feature:
- Every failure test checks `ErrorType`, the exact `Error.Code` and the exact `Error.Message`; build the messages from `Photo.MaxPerListing` and `Photo.MaxSizeBytes` the same way the domain does.
- Never use real time: `Now` is fixed.


## Feature: Full coverage (Carina)

Production code (read it before generating): `Features/Auth/ResetPassword/ResetPasswordHandler.cs`, the `changeResult.IsFailure` branch. After the token and the member are found, the handler calls `member.ChangePassword(passwordHasher.Hash(command.NewPassword))`; when it fails it returns the error right away, before `token.MarkUsed`, before the refresh tokens are revoked, before any `Update`, before `CommitAsync` and before the email.

File: `Features/Auth/ResetPassword/ResetPasswordHandlerTests.cs` (add to it, keep every existing test).

Arrange: `FakePasswordHasher` never returns an empty hash, so add one small private class in `ResetPasswordHandlerTests.cs` that implements `IPasswordHasher`, whose `Hash` returns `""` and `Verify` returns `true` (the same rule as the `EmptyHashPasswordHasher` of `ChangePasswordHandlerTests`). This extra hasher is allowed only for this test. Build the handler with `new ResetPasswordHandler(...)` directly, because the existing `BuildHandler` helper takes a `FakePasswordHasher`; do not change the helper. Seed a valid token, the member and one active refresh token of the member.

Test to add:
- valid token, matching strong password, hasher returns an empty hash → `Validation` `Member.PasswordRequired` ("A password is required.", from `Member.ChangePassword`); the member's `PasswordHash` is unchanged; the reset token is not marked used (`UsedAt` null); the refresh token is not revoked (`RevokedAt` null); `members.UpdateCount` 0, `tokens.UpdateCount` 0, `refreshTokens.UpdateCount` 0; `SaveCount` 0; no email sent.

Rules for this feature:
- Every error assertion checks `Type`, `Code` and `Message` (exact text from the production code).
- Never use real time.
- Then run the tests with coverage and generate the report as this skill says: `ResetPasswordHandler.cs` is at 100% for lines and branches.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

### Surviving mutants of issue #121 (Stryker run of 2026-11-22, 18 mutants)

Stryker (`dotnet stryker` in `tests/CampusMarket.UnitTests`) left 18 mutants alive (score 97.83%). The goal is 100%. Read the production code of every file below before writing a test and use its exact texts and values.

Rules for these mutants (they apply to every future test too):
- **Equivalent mutants.** Only when no test can kill a mutant (the changed value is never observable), mark it in `src/` with a comment on the line above: `// Stryker disable once <Mutator> : <reason>`, like `Listing.cs` and `Member.cs`. This comment is the only change allowed in `src/`. The new equivalent mutants:
  - `Domain/Conversations/Message.cs`, `Text = string.Empty` (String): the `internal` constructor always sets `Text`, and the private constructor is only used by EF Core, which overwrites it.
  - `Domain/Reviews/Review.cs`, `listing.Reservations.First(...)` (Linq, `First` vs `FirstOrDefault`): a `Sold` listing always has exactly one `Completed` reservation (`Listing.ConfirmSale`), so the predicate always matches.
  - `Domain/Photos/Photo.cs`, `FileName = string.Empty` and `ContentType = string.Empty` (String, 2 mutants, found after the merge with main, #120): `Photo.Create` always sets both (`FileName` = `<Id><extension>`, `ContentType` = the format's type), and the private constructor is only used by EF Core, which overwrites them. One comment above each property.
  - `Features/Listings/ExpireReservations/ExpireReservationsHandler.cs`, `r.Status == ReservationStatus.Active && r.IsExpired(now)` (Logical, `&&` → `||`, found after the merge with main, #111): `Reservation.IsExpired` already requires `Status == Active`, so the mutant is just `Status == Active`; a listing has at most one `Active` reservation (`Reserve` needs an `Active` listing and makes it `Reserved`), and the notification is written only when that reservation was expired, so both pick the same reservation.
  - `Features/Listings/GetListings/GetListingsHandler.cs`, `(query.Sort ?? "newest")` (String, `"newest"` → `""`, found after the merge with main, sorting): the switch has no `"newest"` arm, so `null`, `"newest"` and `""` all fall into the default arm (newest first), and `AllowedSorts` is checked before the fallback.
  - Before marking a mutant as equivalent, look for an input that behaves differently with the mutation (other statuses, older reservations, ties, the empty value); if one exists, write that test instead.
- **Boundaries of `< limit` checks.** For every `x < limit` (or `x > limit`) check, add a test with exactly the limit that succeeds; a value inside the limits that is far from it does not kill `<` → `<=`:
  - `ResetPasswordHandler`: a new password of exactly `RegisterHandler.MinPasswordLength` (8) characters → success.
  - `GetReportedListingsHandler` and `GetMemberReviewsHandler`: `PageSize` exactly 1 → success, `PageSize` 1 in the response.
  - `PhotoFormat.Detect` (`content.Length >= 12` for WebP): a WebP of exactly 12 bytes (`"RIFF"`, 4 size bytes, `"WEBP"`, nothing after) → `PhotoFormat.WebP`. The other WebP test images are longer, so they do not kill `>=` → `>`. Test name: `Given_WebPOfExactly12Bytes_When_Detecting_Then_ReturnsWebP` in `Domain/Photos/PhotoFormatTests.cs`.
- **Ordering with ties.** For every `OrderBy`/`ThenBy`, at least one test checks the exact order, and the tie-breaker (`ThenBy`) is tested with two items that have the same first key:
  - `PriceAccuracyHandler`: `PerCategory` comes back in `Category` order (records in `Electronics` and `Textbook` → `Textbook`, `Electronics`); two records with the same `SoldAt` → `LastRecords` ordered by the record `Id` descending.
  - `GetPublicProfileHandler`: two Active listings of the member with the same `CreatedAt` → ordered by `Id` ascending (`BeInAscendingOrder(i => i.Id)`).
  - Build the expected order from the ids in the test (`OrderBy`/`OrderByDescending` on the arranged objects), never from the handler's output.
- **`UpdateCount` on every updated fake.** A success test asserts `UpdateCount` on every fake repository the handler calls `Update` on (for example `ResetPasswordHandler`: `members.UpdateCount`, `tokens.UpdateCount`, `refreshTokens.UpdateCount` each 1). The fakes store the same instance, so a missing `Update` is only visible through the counter.
- **Emails: the full exact `Body`.** When a handler sends an email, the success test asserts `Body` with `.Be(...)` on the whole expected text (built with `Environment.NewLine` and the test's values, the same way the handler does), not only `Contain`/`NotContain`. This applies to `ForgotPasswordHandler` (the link is built from the plain token taken from the email) and `ResetPasswordHandler`.
- **Logs from `[LoggerMessage]`.** Add `Fakes/FakeLogger.cs`: `FakeLogger<T> : ILogger<T>`, hand-written, `IsEnabled` returns `true`, `BeginScope` returns `null`, `Log` stores the level and the message (`formatter(state, exception)`) in a public `List<(LogLevel Level, string Message)> Entries`. A handler that logs gets it instead of `NullLogger<T>.Instance` in the tests that check the log:
  - `ConfirmSaleHandler`, suggester throws → exactly one entry, `Warning`, message `"Price suggester threw while recording a sale; no SaleRecord saved for this confirmation."`.
  - `ConfirmSaleHandler`, suggester returns 0 → exactly one entry, `Warning`, message `$"Price suggester returned no usable suggestion (<= 0) for listing {listing.Id}; no SaleRecord saved."`.
  - A successful sale with a positive suggestion logs nothing (`Entries` empty).

Rules for these mutants:
- Keep every existing test and its name. In existing tests only add assertions (`UpdateCount`, the full `Body`); everything else is a new test.
- After the run, `dotnet test` passes, coverage of `Domain/` and the handlers stays 100%, and `dotnet stryker` in `tests/CampusMarket.UnitTests` reports 100%. If a mutant still survives, stop and report why; do not force it.

## Feature: Sorting (Diana)

Production code: `GetListingsHandler`, `GetListingsQuery.Sort` (null, "newest", "price_asc", "price_desc").

File: `Features/Listings/GetListings/GetListingsHandlerTests.cs` (add to it).

Tests to add:
- three Active listings priced 30, 10, 20 → `price_asc` gives 10, 20, 30; `price_desc` gives 30, 20, 10.
- `newest` and no sort → newest `CreatedAt` first (same as before).
- two listings with the same price → ordered by `Id` ascending.
- `Sort = "abc"` → `Validation` `Listings.InvalidSort`, exact message.

## Feature: Notifications (Sara)
Production code (read it before generating): `Domain/Notifications/Notification.cs` (Create returns Result, MarkAsRead idempotent), the notification lines added in `ReserveListingHandler`, `ConfirmSaleHandler`, `ExpireReservationsHandler`, and the handlers in `Features/Notifications/` (GetMyNotifications, MarkNotificationRead, MarkAllNotificationsRead).
Existing tests no longer compile (new constructor parameter): in `ReserveListingHandlerTests`, `ConfirmSaleHandlerTests` and `ExpireReservationsHandlerTests` pass a new `FakeNotificationRepository` (add it in `Fakes/`, same hand-written style: `Items`, `Add`, the query methods) wherever the handler is built; change nothing else in those tests.
Tests to add:
- `Notification.Create`: valid → all fields; invalid input → the exact error. `MarkAsRead` sets `ReadAt`; a second call keeps the first value.
- Reserve success → one notification for the seller, type ReservationCreated; reserve failure → none.
- Confirm sale success → one notification for the buyer, type ListingSold; failure → none.
- Expire → one notification per expired reservation, for its buyer; nothing to expire → none.
- GetMyNotifications: only mine, newest first, `unreadOnly` filter, `unreadCount`, paging.
- MarkNotificationRead: mine → read, `SaveCount` 1; unknown or someone else's → NotFound, `SaveCount` 0.
- MarkAllNotificationsRead: all my unread become read, others' unchanged.
  Rules: every error checks type, code and exact message; fixed `Now`; Domain and handlers stay at 100%.

## Feature: Admin categories (Carina)

Production code (written by hand, read it before generating):
- `Domain/Categories/ListingCategory.cs`: the admin settings of one of the 5 base categories (the `Category` enum). `Create(key, displayName, description = null, isActive = true)`: undefined key → NotFound `Category.NotFound`; then the text checks. Text checks, in this order: display name null, empty or blank → `Category.DisplayNameEmpty`; longer than `MaxDisplayNameLength` (100) after trim → `Category.DisplayNameTooLong`; description longer than `MaxDescriptionLength` (500) after trim → `Category.DescriptionTooLong`. Name and description are stored trimmed; an empty or blank description is stored as `null`. `Update(displayName, description, isActive, allCategories)`: the text checks, then deactivating the last active category (no other category in `allCategories` is active) → Conflict `Category.LastActive`; otherwise it changes the three values and returns the same instance. A failed `Update` changes nothing. `CheckAcceptsListings()`: `null` when active, otherwise the `Validation` error `Listing.CategoryInactive`.
- `Domain/Categories/ICategoryRepository.cs`: `GetAllAsync` (snapshot ordered by key), `GetByKeyAsync` (null when missing), `Update`.
- `Features/Categories/GetCategories/GetCategoriesHandler.cs`: query handler (no `IUnitOfWork`), returns every category as `GetCategoriesItem(Key, DisplayName, Description, IsActive)` and `Count`.
- `Features/Categories/UpdateCategory/UpdateCategoryHandler.cs`: `UpdateCategoryCommand(Category, DisplayName, Description, IsActive)`; `Category` is the key as text, matched by name only and case-insensitive (a number such as `"1"` is not a key). Order: unknown key or key not in the repository → NotFound `Category.NotFound`; `IsActive` null → `Validation` `Category.IsActiveRequired`; the errors of `Update`; then `repository.Update` and one `CommitAsync`; returns the key.
- `CreateListingHandler`, `UpdateListingHandler`, `PublishListingHandler`: a new **last** constructor parameter `ICategoryRepository`. Create: an inactive category → `Listing.CategoryInactive` before `Listing.Create`; a category not in the repository goes on to `Listing.Create` (`Listing.CategoryInvalid` for an undefined value, as before). Update: after 404 and 403, **only when the command changes the category**, an inactive target → `Listing.CategoryInactive`. Publish: after 404 and 403, **only for a draft**, an inactive category → `Listing.CategoryInactive` (a listing that is not a draft still gets `Listing.NotDraft`).

New fake `Fakes/FakeCategoryRepository.cs` (hand-written, no business logic):
- `Items`: a `Dictionary<Category, ListingCategory>` that starts with **all 5 categories active**, built with `ListingCategory.Create(key, displayName).Value` and the seed display names (`Manuale`, `Notițe`, `Electronice`, `Echipament de laborator`, `Altele`).
- `Deactivate(Category key)`: replaces the entry with `ListingCategory.Create(key, <same name>, null, isActive: false).Value`, so a test can make one category inactive without going through `Update`.
- `GetAllAsync` returns a snapshot ordered by key; `GetByKeyAsync` reads `Items` (null after `Items.Remove(key)`, the only way to reach the "not in the repository" branches); `Update` stores and increments a public `UpdateCount`.

Update the existing tests (do not delete any): in `CreateListingHandlerTests`, `UpdateListingHandlerTests` and `PublishListingHandlerTests` every `new ...Handler(...)` gets `new FakeCategoryRepository()` as the last argument. Only the constructor calls change: every existing publish, create and edit test keeps all its assertions.

Files (new): `Domain/Categories/ListingCategoryTests.cs`, `Features/Categories/UpdateCategory/UpdateCategoryHandlerTests.cs`, `Features/Categories/GetCategories/GetCategoriesHandlerTests.cs`; new tests in the three listing handler test files.

Tests to add:
- `ListingCategory`: `Create` valid (trimmed name and description, active by default), `isActive: false`, undefined key → `Category.NotFound`, blank description → `null`; display name `null`/`""`/`"   "` → `Category.DisplayNameEmpty`; exactly 100 characters → success, 101 → `Category.DisplayNameTooLong`; description of 500 → success, 501 → `Category.DescriptionTooLong`. `Update` changes the display name and the description (trimmed, same instance returned); each text error leaves the category unchanged; deactivate while another is active → inactive; reactivate → active; deactivating the last active one → Conflict `Category.LastActive`, still active and unchanged; an inactive category kept inactive while all the others are inactive → success (the rule is only about deactivating). `CheckAcceptsListings`: active → `null`, inactive → `Listing.CategoryInactive`.
- `UpdateCategoryHandler`: unknown key (`"Books"`, `"1"`) → `Category.NotFound`; a key removed from the fake → `Category.NotFound`; `IsActive` null → `Category.IsActiveRequired`; empty name → `Category.DisplayNameEmpty`; deactivating the last active one (the other 4 deactivated in the fake) → `Category.LastActive` and nothing saved; success (key in lower case) → values changed, returns the key, `UpdateCount` 1, `SaveCount` 1. In every failure `UpdateCount` 0, `SaveCount` 0, category unchanged.
- `GetCategoriesHandler`: the 5 categories in key order with display name, description and active flag, `Count` 5; an inactive one comes back with `IsActive` false; the fake is unchanged.
- `CreateListingHandler`: inactive category → `Listing.CategoryInactive`, nothing stored, `SaveCount` 0; undefined category → `Listing.CategoryInvalid` (the null branch).
- `UpdateListingHandler`: moving into an inactive category → `Listing.CategoryInactive`, listing unchanged, `UpdateCount` 0, `SaveCount` 0; moving into an active category → success; editing a listing that is already in an inactive category without changing the category → assert what the handler does (success, saved); moving to an undefined category → `Listing.CategoryInvalid`.
- `PublishListingHandler`: a draft in an inactive category → `Listing.CategoryInactive`, still `Draft`, `UpdateCount` 0, `SaveCount` 0, spam detector not called, no report; a draft whose category is not in the fake (`Items.Remove`) → published as before.

Rules for this feature:
- Every error assertion checks `Type`, `Code` and `Message` (exact text from the production code; build the length messages from `ListingCategory.MaxDisplayNameLength` and `ListingCategory.MaxDescriptionLength`).
- Never use real time.
- Then run the tests with coverage and generate the report as this skill says: every file in `Domain/Categories/`, the handlers in `Features/Categories/` and the three listing handlers are at 100% for lines and branches.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: My listings (Diana)

Production code (read it before generating):
- `Features/Members/GetMyListings/GetMyListingsQuery.cs`: `GetMyListingsQuery(Guid MemberId)`.
- `Features/Members/GetMyListings/GetMyListingsHandler.cs`: a query handler (no `IUnitOfWork`) with only `IListingRepository`. It reads `GetAllAsync`, keeps the listings whose `SellerId` is `MemberId`, in **every** status, orders by `CreatedAt` descending then `Id` ascending, and returns `GetMyListingsResponse(Items, Count)`. It never fails: the result is always a success.
- `Features/Members/GetMyListings/GetMyListingsResponse.cs`: `MyListingItem(Id, SellerId, Title, Category, Condition, Price, Status, CreatedAt)`, built by `MyListingItem.From(listing)`; `Price` is the `Amount` (a `decimal`).

File: `Features/Members/GetMyListings/GetMyListingsHandlerTests.cs` (new).

Arrange: use `FakeListingRepository` only (no time provider, no unit of work). Fixed, named ids: `MemberId`, `OtherMemberId`. A listing is `Listing.Create(sellerId, title, Category.Textbook, Condition.Good, price, createdAt).Value`, seeded straight into `FakeListingRepository.Items`. Reach every status in the domain before seeding: `Draft` is the new listing; `Active` after `Publish()`; `Reserved` after `Publish()` then `Reserve(BuyerId, createdAt)`; `Sold` after `Reserve` then `ConfirmSale(reservation.Id, createdAt)`; `Hidden` after `Publish()` then `Hide()`. A private static helper builds a listing in a given status; no `if` or loop in the tests, so use one helper per status or a `switch` expression inside the helper.

Tests to add:
- Only the member's listings: two listings of `MemberId` and one of `OtherMemberId` → `Items` has exactly the two ids, `Count` 2.
- Every status: one listing of the member in each of `Draft`, `Active`, `Reserved`, `Sold` and `Hidden` → all five come back, `Count` 5, and the `Status` of each item matches its listing.
- Order: three listings with three different `CreatedAt` (`Now`, `Now.AddHours(1)`, `Now.AddHours(2)`), seeded oldest first → returned newest first (check the ids with `Equal`).
- Tie: two listings with the same `CreatedAt` → ordered by `Id` ascending (`BeInAscendingOrder(i => i.Id)`).
- No listings for the member (the repository has only another member's listing) → success, empty `Items`, `Count` 0.
- Empty repository → success, empty `Items`, `Count` 0.
- Item content: one listing → `Id`, `SellerId`, `Title`, `Category`, `Condition`, `Price` (the amount), `Status` and `CreatedAt` all match the listing.

Rules for this feature:
- The handler is a query handler: in every test assert that the repository still has the same items after the call (same count, `UpdateCount` 0).
- Never use real time: every `createdAt` is a fixed `DateTimeOffset`.
- The handler has no failure branch: never invent an error test for it.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Generated images (Anca)

Production code (read it before generating):
- `Domain/Photos/Photo.cs`: new `IsGenerated`. New `CheckCanGenerate(listing, existingCount)` returns `null` when the listing can get a generated image, `Photo.ListingNotActive` (Validation) when its status is not `Active`, `Photo.ListingHasPhotos` (Conflict) when `existingCount > 0`. New `CreateGenerated(listing, existingCount, content, format, createdAt)`: the same two checks, then the size checks (`Photo.Empty` for 0 bytes, `Photo.TooLarge` above `MaxSizeBytes`), then a photo with `IsGenerated` true, `FileName` `{id}{format.Extension}`, `ContentType` from `format`, `SizeBytes`, `CreatedAt`. The size checks moved into a private `CheckSize` shared with `Create`; `Create` behaves exactly as before and its existing tests must still pass unchanged.
- `Domain/Photos/PhotoFormat.cs`: new `PhotoFormat.Svg` (`.svg`, `image/svg+xml`). `Detect` still never returns it (an SVG upload stays refused).
- `Features/Photos/GenerateListingImage/GenerateListingImageHandler.cs` (new command handler): listing not found → `Listing.NotFound`; `CheckCanGenerate` fails → that error, and the generator is **not** called; otherwise it reads the category (`ICategoryRepository.GetByKeyAsync`) and calls `IImageGenerator.GenerateAsync` with `ImagePrompt(Title, Description, Category, CategoryName)`, where `CategoryName` is the category's `DisplayName`, or `listing.Category.ToString()` when the repository has no row; `CreateGenerated` fails (empty or too large image) → that error, nothing saved; success → the file saved through `IPhotoStorage` (listing id, file name, the generator's bytes), the photo added, one commit, `PhotoResponse` with `IsGenerated` true.
- `Features/Photos/UploadPhoto/UploadPhotoHandler.cs` (changed): it now reads `GetByListingAsync`; generated photos do not count towards the limit (`existingCount` = real photos only). On success the generated photos are deleted from the repository before the commit and their files deleted from the storage after it. On failure nothing is deleted.
- `Features/Photos/PhotoResponse.cs`: new last field `IsGenerated`.

Files: `Domain/Photos/PhotoTests.cs` and `Domain/Photos/PhotoFormatTests.cs` (add the new tests, keep the old ones), `Features/Photos/GenerateListingImage/GenerateListingImageHandlerTests.cs` (new), `Features/Photos/UploadPhoto/UploadPhotoHandlerTests.cs` (add the new tests, keep the old ones).

Fakes: reuse `FakeListingRepository`, `FakePhotoRepository`, `FakePhotoStorage`, `FakeCategoryRepository`, `FakeUnitOfWork`, `FixedTimeProvider`. Add `Fakes/FakeImageGenerator.cs`: returns a fixed `GeneratedImage` set by the test (by default a small SVG byte array and `PhotoFormat.Svg`), records every `ImagePrompt` it got (`Prompts` list), so a test can check it was or was not called and with what.

Arrange: an `Active` listing is `Listing.Create(...).Value` then `Publish()`; a generated photo to seed is `Photo.CreateGenerated(activeListing, 0, bytes, PhotoFormat.Svg, now).Value`.

Tests to add:
- `Photo.CheckCanGenerate`: Active and 0 photos → null; Draft → `Photo.ListingNotActive` (Validation); Active with 1 photo → `Photo.ListingHasPhotos` (Conflict).
- `Photo.CreateGenerated`: success → every field (`IsGenerated` true, the format's content type and extension, size, time); Draft → `Photo.ListingNotActive`; existing photo → `Photo.ListingHasPhotos`; empty bytes → `Photo.Empty`; `MaxSizeBytes + 1` bytes → `Photo.TooLarge`; exactly `MaxSizeBytes` → success.
- `PhotoFormat.Svg`: extension and content type; `Detect` of an SVG text (`"<svg ..."` bytes) → null.
- `GenerateListingImageHandler`: unknown listing → `Listing.NotFound`, generator not called, nothing saved; Draft listing → `Photo.ListingNotActive`, generator not called; listing with a photo → `Photo.ListingHasPhotos`, generator not called; success → the prompt has the listing's title, description, category and the category's display name, the photo is saved with `IsGenerated` true, the storage has the generator's bytes under the photo's file name, one commit, the response matches; no category row in the repository → `CategoryName` is the enum name; the generator returns 0 bytes → `Photo.Empty`, nothing saved, no commit.
- `UploadPhotoHandler`: a listing with one generated photo, the seller uploads a PNG → success, the repository has only the new photo, the generated photo's file is gone from the storage and the new file is there, one commit; a listing with 5 real photos and 1 generated → `Photo.LimitReached` and the generated photo and its file are still there; a listing with 4 real photos and 1 generated → success (the generated one does not count), 5 real photos left.

Rules for this feature:
- Never use real time; never touch the disk (only the fakes).
- The existing tests of `Photo.Create`, `PhotoFormat` and `UploadPhotoHandler` keep all their assertions; only add tests, and only change an existing test if it no longer compiles (for example `PhotoResponse` got a new field).
- Then run the tests with coverage as this skill says: `Domain/Photos/Photo.cs`, `Domain/Photos/PhotoFormat.cs`, `GenerateListingImageHandler.cs` and `UploadPhotoHandler.cs` are at 100% for lines and branches.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Observability (Sara)
Production code (read it first): `Infrastructure/Observability/MetricsRegistry.cs` (`MetricsRegistry`, `EndpointBucket`, `PredictionBucket`), `MetricsSnapshot.cs` and `CampusMarketMeters.cs`.
- `MetricsRegistry(CampusMarketMeters meters, TimeProvider timeProvider, int reservoirCapacity = EndpointBucket.DefaultReservoirSize)` (1024). `RecordRequest(route, method, statusCode, durationMs)` counts per route and status; status >= 500 is an error. `MeasurePrediction(model, predict)` times the call with `timeProvider.GetTimestamp()` / `GetElapsedTime` (also when `predict` throws) and returns its value. `Snapshot()` orders routes and models by name (ordinal); `AverageMs` and `P95Ms` are rounded to 2 decimals; p95 is `samples[Math.Clamp(ceil(0.95 * n) - 1, 0, n - 1)]` over the reservoir.
- `EndpointBucket` and `PredictionBucket` are `internal` (visible through `InternalsVisibleTo`): a bucket is only created on the first record, so the empty state (`Requests`/`Count` 0, `AverageMs` and `P95Ms` null) is tested on a new bucket directly.

Why it is in the unit target although it is in `Infrastructure/`: it is pure in-memory logic with no database, HTTP or file access; every branch can be reached with a fake clock. This is the only exception to the `Infrastructure/` exclusion; `MetricsMiddleware`, `MetricsRouteExtensions` and `CampusMarketMeters` stay excluded.

New fake `Fakes/ManualTimeProvider.cs` (hand-written): `TimestampFrequency` = `TimeSpan.TicksPerSecond`, `GetTimestamp()` returns a counter that moves only with `Advance(TimeSpan)`. The `predict` lambda of a test calls `Advance`, so the measured duration is exact. Never use `Microsoft.Extensions.TimeProvider.Testing`.

File: `Infrastructure/Observability/MetricsRegistryTests.cs` (same folders as `src/`). Each test builds its own `using var meters = new CampusMarketMeters();`.

Tests to add:
- nothing recorded → `Endpoints` and `MlPredictions` empty; a new `EndpointBucket` → `Requests` 0, `Errors` 0, `AverageMs` and `P95Ms` null, no status codes; a new `PredictionBucket` → `Count` 0, `AverageMs` null.
- requests on two routes → one item per route in name order, `Requests` and `StatusCodes` (keys `"200"`, `"404"`, ...) per route.
- status 500 and 503 (`[Theory]`) → `Errors` 1; 200, 404 and 499 → `Errors` 0.
- durations 10, 20, ..., 100 ms recorded in a shuffled order → `AverageMs` 55, `P95Ms` 100; one request of 12.345 ms → `AverageMs` and `P95Ms` 12.35 (rounded to 2 decimals).
- capacity 3 and four requests (100, 10, 20, 30) → `Requests` 4 and `AverageMs` 40 over all four, `P95Ms` 30 over the kept values (the oldest, 100, was replaced).
- predictions of two models with durations from `ManualTimeProvider` → per model `Count` and `AverageMs`, in model name order; `MeasurePrediction` returns the value of `predict`; a `predict` that throws → the exception goes through and the call is still recorded.

Rules for this feature:
- Durations come only from `ManualTimeProvider` or are passed as numbers to `RecordRequest`: no real time, no `Stopwatch`, no `Thread.Sleep`, no `Task.Delay`.
- The "reservoir full" branch is tested with a small positive capacity (3); never pass 0 (the index is taken modulo the capacity).
- The endpoint `GET /api/v1/admin/metrics` and `MetricsMiddleware` are tested by the integration-testing skill, not here.
- `MetricsRegistry.cs` is in the coverage filter of this skill and must be at 100% lines and branches; `Domain/` and the handlers stay at 100%.

## Feature: Price text features (Diana)

Production code (read it before generating):
- `Infrastructure/ML/PriceTextFeatures.cs`: a static, pure class (no ML.NET, no API types). `Extract(string? title, string? description)` returns `PriceTextFeatures.Values(string Brand, float StorageGb, float CpuTier, float IsNewOrSealed)`. The same file is compiled into the training project as a linked file, so these tests also protect training. It reads `title + " " + description` after lowercasing and removing diacritics (`Normalize`, `internal`, visible through `InternalsVisibleTo`).
  - `Brand`: the first brand in the text (title first). One-word terms and two-word terms (`"audio technica"`, `"western digital"`) are looked up, two words first. A product line maps to its maker (`thinkpad` → `lenovo`, `macbook` → `apple`). No brand → `PriceTextFeatures.NoBrand` (`"none"`). `PriceTextFeatures.Brands` is the sorted, distinct list of the brands the model can see.
  - `StorageGb`: the **largest** number followed by `gb` or `tb`; `tb` counts as 1024 GB; a space before the unit is allowed (`512 GB`), a decimal part too (`1,5 TB` and `1.5 TB`); 0 when there is none. The number must not be glued to a letter or digit on the left, and the unit must not be followed by a letter or digit.
  - `CpuTier`: `i3`, `i5`, `i7`, `i9` and `Ryzen 3/5/7/9` (with or without a space) give 3, 5, 7 or 9; the highest one in the text wins; 0 when there is none. `i5` must not match inside another word, and `Ryzen 55` is not a tier.
  - `IsNewOrSealed`: 1 when `sigilat`, `nou`, `new` or `sealed` appears as a **whole word**, otherwise 0. Case and diacritics do not matter, and both Romanian forms of `ș`/`ț` (comma below and cedilla) fold to plain `s`/`t`.
- `Infrastructure/ML/PriceSuggester.cs`: `Suggest(...)` calls `PriceTextFeatures.Extract(title, description)` and fills `PriceInput.Brand`, `StorageGb`, `CpuTier`, `IsNewOrSealed` next to `Title`, `Description` (`null` becomes `""`), `Category` and `Condition`, then asks the pool. The result is `Math.Max(1, Math.Round(score, MidpointRounding.AwayFromZero))`.

Where the tests go and how they are named:
- `Infrastructure/ML/PriceTextFeaturesTests.cs` in `tests/CampusMarket.UnitTests` (same folders as `src/`), method names `Given_<state>_When_<action>_Then_<expected>`. Like `MetricsRegistry`, this file is the second exception to the `Infrastructure/` exclusion: it is pure logic, every branch is reachable without files, a database or a clock. Add `+*PriceTextFeatures.cs` to the `-filefilters` of the report; it must be at 100% lines and branches.
- `PriceSuggesterTests.cs` in `tests/CampusMarket.ML.Tests` (new). `PriceSuggester` needs a real `PredictionEnginePool<PriceInput, PricePrediction>` and a `MetricsRegistry`, so it cannot be a unit test with a fake, and it is not in the unit coverage report. Follow the naming of the other files of that project (a sentence, as in `SimilarListingsTests`), not `Given_When_Then`.

Tests to add in `PriceTextFeaturesTests` (use `[Theory]` with `[InlineData]` for the variants of one feature):
- Brand: a title with a known brand (`"Laptop Dell Latitude"` → `dell`); a product line (`"ThinkPad T480"` → `lenovo`, `"MacBook Air"` → `apple`); a two-word brand (`"Casti Audio Technica"` → `audio technica`); upper case and mixed case → same brand; no brand → `"none"`; two brands in the text → the first one wins; a brand only in the description → found; a brand as part of a longer word (`"dellicious"`) → `"none"`; every entry of `Brands` is lowercase and `"none"` is not in `Brands`.
- StorageGb: `"16GB"` → 16; `"512 GB"` → 512; `"1TB"` → 1024; `"2 TB"` → 2048; `"1,5 TB"` and `"1.5 TB"` → 1536; `"16GB RAM 512GB SSD"` → 512 (the largest, not the first); `"256GB"` in the title and `"1TB"` in the description → 1024; a number without the unit (`"Dell 15 inch 2020"`) → 0; the unit without a number (`"GB"`) → 0; the unit glued to a letter or digit (`"512GBs"`, `"x512GB"`) → 0.
- CpuTier: `"i3"`, `"i5"`, `"i7"`, `"i9"` → 3, 5, 7, 9 (also `"Core i7-8550U"`); `"Ryzen 5 3600"` and `"ryzen7"` → 5 and 7; `"i5 and i7"` → 7 (the highest); `"i2"`, `"i11"`, `"wifi5"` and `"Ryzen 55"` → 0; no processor → 0.
- IsNewOrSealed: each of `sigilat`, `nou`, `new`, `sealed` → 1; `"NOU"`, `"Sigilat"` → 1; the diacritic forms `"ȘIGILAT"` and `"ŞIGILAT"` (comma below and cedilla) and `"sigilat"` → 1 each; a word that only contains one of them (`"noua"`, `"nouă"`, `"renovat"`, `"newton"`, `"unsealed"`, `"anou"`) → 0; the word next to punctuation (`"Nou, in cutie"`, `"(sealed)"`, `"nou!"`) → 1; no such word → 0.
- Title and description are both read: the same feature in the title only, in the description only, and in both gives the same value; a brand in the title and another in the description → the title's brand; `StorageGb` takes the largest across both.
- Edge cases: `null` description, `""` description, `null` title and `""` title → success with `Brand` `"none"` and the three numbers 0; `Extract(null, null)` does not throw; whitespace only → all defaults.
- `Normalize`: `"ȘȚĂÂÎ şţ"` → `"staai st"` (both forms of `ș`/`ț` give `s`/`t`), and the result is lowercase. Test it only through `Extract` if `Normalize` is not visible.

Tests to add in `PriceSuggesterTests` (ML.Tests):
- Build the pool without a `.zip` file: register `AddPredictionEnginePool<PriceInput, PricePrediction>()` in a new `ServiceCollection` and give it an in-memory `ModelLoader` subclass (written in the test file) that returns a model made with a one-step ML.NET pipeline over `PriceInput`, so the score is a value copied from the column under test. Use four such models, one per column: `StorageGb` and `CpuTier` and `IsNewOrSealed` through an `Expression` (for example `x * 100 + 10`, so that 0 and 1 give different scores and are not hidden by the clamp to 1); `Brand` through a `MapValue` from brand to a number. `MetricsRegistry` is built with `new CampusMarketMeters()` and a `TimeProvider`.
- `Suggest("Laptop Lenovo ThinkPad i7 512GB sigilat", null, ...)` → the four columns reach the model as `lenovo`, 512, 7 and 1 (one assertion per column, so a swapped column is caught).
- A title with no feature (`"Scaun birou"`) → `none`, 0, 0, 0.
- The features come from the title **and** the description: the brand in the title and `"1TB"` in the description → both are filled.
- `description` `null` → no exception and the columns are filled from the title.
- The prediction is rounded away from zero (a score of 100.5 → 101) and never below 1 (a score of 0 or a negative one → 1).

Rules for this feature:
- Never use the real `price-regression.zip` in these tests, and never change `PriceTextFeatures.cs` to make a test pass. A test that finds a wrong value is reported, not fixed in production.
- Expected values are written as literals in the test (`1024f`, `"audio technica"`), never computed with the same code under test. Compare floats with `Should().Be(...)` on exact values: all of them are exact in `float`.
- Characters outside ASCII (`ș`, `ş`, `ț`, `ţ`, `ă`) are written as `\u` escapes in the test source (`"șigilat"` comma below, `"şigilat"` cedilla), so the file encoding cannot change the test.
- A new brand added to the list in `PriceTextFeatures.cs` needs one `[InlineData]` row; changing a rule (the `TB` factor, the CPU tiers) changes the model input, so the price model must be retrained (`docs/ml/price.md`).

## Feature: Demo seed (Diana)

Production code (read it before generating): `Infrastructure/Persistence/Seed/DemoListings.cs`, the static demo catalog. `BuildListings(List<Guid> sellerIds, DateTimeOffset now)` builds the 60 demo listings through the domain (`Listing.Create`, `Publish`, then `Reserve` and `ConfirmSale` for the Reserved and Sold ones). `BuildMembers(...)` is covered by the integration tests.

Why unit tests: Sonar adds the unit and the integration coverage together, and the integration tests start the real app, where the seller ids are always distinct and never empty. Three branches of `BuildListings` can only be reached by calling it directly with unusual ids: the empty-list check, the `continue` when `Listing.Create` fails, and the `return` when `Reserve` fails.

Where the tests go and how they are named:
- `Infrastructure/Persistence/Seed/DemoListingsTests.cs` in `tests/CampusMarket.UnitTests` (same folders as `src/`), method names `Given_<state>_When_<action>_Then_<expected>`. It is the third exception to the `Infrastructure/` exclusion, with `MetricsRegistry` and `PriceTextFeatures`: add `+*DemoListings.cs` to the `-filefilters` of the report, and keep it at 100% lines and branches.

Tests to add (one `[Fact]` each, a fixed `Now`, never `DateTimeOffset.UtcNow`):
- An empty `sellerIds` list → `ArgumentException` with `ParamName` `"sellerIds"`.
- A list with only `Guid.Empty` → `Listing.Create` fails for every template (`Listing.SellerEmpty`), so the result is empty.
- The same id twice (`[id, id]`) → the buyer is the seller, `Reserve` fails (`Reservation.OwnListing`), so the result has `DemoListings.ListingCount` listings and every one is `Active`.

Rules for this feature:
- Never change `DemoListings.cs` to make a test pass, and do not duplicate the integration checks (database content, paging) here.
- Use `DemoListings.ListingCount` for the expected count, never the literal 60.
- Do not add a unit test for `BuildMembers`: its failure branch (empty hash) is already covered by the integration tests with `EmptyHashPasswordHasher`.

## Feature: Price feedback export (Carina)

Production code (written by hand, read it before generating):
- `Features/Admin/PriceFeedback/PriceFeedbackHandler.cs`: a query handler (no `IUnitOfWork`) with `ISaleRecordRepository` and `IListingRepository`. It returns `PriceFeedbackResponse(RowCount, Csv)` and never fails. The CSV starts with `PriceFeedbackQuery.Header` (`Title,Description,Category,Condition,Price,IsSpam,TemplateId`, the same header as `ml/data/external.csv`), lines end with `\n` (LF). One row per `SaleRecord`, ordered by `SoldAt` then `Id`: `Title` and `Description` from the **listing** (the description `null` becomes `""`), `Category` and `Condition` from the **record** (the values at the time of the sale), `Price` = `SoldPrice`, `IsSpam` = `false`, `TemplateId` = `PriceFeedbackQuery.TemplateId` (`feedback`). A record whose listing is no longer in the repository is skipped and not counted in `RowCount`.
- Text fields (`Title`, `Description`, `TemplateId`) are always in double quotes and an embedded `"` is doubled; commas and new lines stay inside the quotes. `Price` uses the invariant culture and the format `0.##`: `100` for whole lei, `99.5` for a fractional price, never a thousands separator.
- `ml/CampusMarket.ML.Training/Evaluation/FeedbackEvaluation.cs`: `Run(mlContext, feedbackCsvPath, modelsDir)` does nothing when the file is missing; otherwise it loads the CSV with quoting and multiline values, drops the spam rows, prints `Feedback rows: 0, nothing to evaluate.` when none is left, or loads `price-regression.zip` from `modelsDir` and prints a table with `n`, MAE and R².

File: `Features/Admin/PriceFeedback/PriceFeedbackHandlerTests.cs` (new). ML tests: `tests/CampusMarket.ML.Tests/FeedbackEvaluationTests.cs` (new), named like the other files of that project (a sentence, not `Given_When_Then`).

Fakes: the existing `FakeSaleRecordRepository` and `FakeListingRepository`, used as they are. A listing is `Listing.Create(SellerId, title, category, condition, price, Now, description).Value` seeded straight into `FakeListingRepository.Items`; a record is `SaleRecord.Create(listing.Id, category, condition, suggested, sold, soldAt).Value` added to `FakeSaleRecordRepository.Items`. A deleted listing is a record whose `ListingId` is not in `FakeListingRepository.Items`.

Tests to add (`PriceFeedbackHandler`):
- no sales → success, `Csv` is exactly the header followed by `\n`, `RowCount` 0.
- the first line of `Csv` equals `PriceFeedbackQuery.Header` and the literal `"Title,Description,Category,Condition,Price,IsSpam,TemplateId"` (so a change of the constant is caught).
- one sale → `Csv` is exactly the header and one row: the listing's title and description, the record's category and condition (give the record a category and condition **different** from the listing's, so a swap is caught), `SoldPrice` (not `SuggestedPrice` and not the listing price), `false`, `"feedback"`; `RowCount` 1.
- a listing without a description → `""` in the description column.
- a record whose listing no longer exists → skipped: only the other rows, `RowCount` counts only them; with only such records → only the header, `RowCount` 0.
- escaping: a title with `"`, a title with a comma, a description with a new line → each written exactly as the expected quoted text (`"Laptop 15"" Dell"`, `"Casti, sigilate"`, `"Linia 1\nLinia 2"`).
- order: records seeded in the wrong order → rows by `SoldAt`; two records with the same `SoldAt` → ordered by the record `Id` (build the expected order from the arranged ids).
- culture: `99.5` and `1234.5` sold prices written as `99.5` and `1234.5` while `CultureInfo.CurrentCulture` and `CurrentUICulture` are `ro-RO` (where the default would be `99,5`); a whole price `100` is written as `100`.
- the repositories are unchanged after every call (same items, `UpdateCount` 0).

Tests to add (`FeedbackEvaluation`, ML.Tests):
- the CSV file does not exist → no exception and nothing is written to the console.
- a small CSV written to a temporary folder (header from `PriceFeedbackQuery.Header`, 3 rows, one description with a new line inside quotes, one row with a quote doubled, one spam row) with the real `ml/models` folder → no exception; the output contains `Feedback evaluation`, the table header `| n | MAE (lei) | R² |` and a row starting with `| 2 |` (the spam row is not counted), so the multiline row was read as one row.
- a CSV with only the header → `Feedback rows: 0, nothing to evaluate.`

Rules for this feature:
- Culture-independent: the tests must pass on a Romanian Windows. Set the culture in the test with a small private `IDisposable` class in the test file that saves `CultureInfo.CurrentCulture` and `CurrentUICulture`, sets `ro-RO` and restores both in `Dispose` (`using var _ = new CultureScope("ro-RO");`); never change the culture without restoring it. Expected prices are literals with a dot (`"99.5"`), never built with `ToString()` of the current culture.
- Expected CSV text is a literal string (with `\n`, never `Environment.NewLine`: the handler writes LF on every OS).
- The handler is a query: no unit of work, assert the repositories are unchanged.
- The ML tests that capture the console use `Console.SetOut` with a `StringWriter` and restore the old writer (an `IDisposable` in the test class); the class is in an xUnit collection with `DisableParallelization = true`, so no other test writes into the captured output. Temporary files go under `Path.GetTempPath()` in a new folder that the test deletes; never write into `ml/data/`.
- Never change `src/` or `ml/` to make a test pass; if the code behaves differently from this list, stop and report it.
- Then run the tests with coverage as this skill says: `PriceFeedbackHandler.cs` is at 100% for lines and branches; `Domain/` and the handlers stay at 100%.

## Feature: Publish with photos and draft (Diana)

Production code (read it before generating; commit 9371271):
- `Domain/Listings/Listing.cs`: `RequireClassification(Category?, Condition?)` returns `Listing.CategoryRequired` (category null, checked first) or `Listing.ConditionRequired` (condition null), both `Validation`; and `IsVisibleTo(Guid? requesterId, bool isAdmin)`: true unless the listing is `Draft`, in which case only an Admin or the seller sees it (a `null` requester never).
- `Features/Listings/CreateListing/CreateListingHandler.cs`, `UpdateListing/UpdateListingHandler.cs`, `SuggestPrice/SuggestPriceHandler.cs`: `Category` and `Condition` of the command/query are now nullable and go through `RequireClassification` before the category lookup, the validation and the price rules; in `UpdateListingHandler` this comes after the not found (`Listing.NotFound`) and not owner (`Listing.NotOwner`) checks, which run first.
- `Features/Listings/GetListingById/GetListingByIdHandler.cs` and `Features/Photos/GetListingPhotos/GetListingPhotosHandler.cs`: the query carries `RequesterId` (nullable) and `IsAdmin`; a missing listing, or a draft not visible to the requester, gives `Listing.NotFound` (NotFound). `GetListingPhotos` orders by `Position`, then `CreatedAt`.
- `Features/Photos/ReorderPhotos/ReorderPhotosHandler.cs`: `ReorderPhotosCommand(RequesterId, IsAdmin, ListingId, PhotoIds)`. Order of the checks: listing missing, or draft not visible → `Listing.NotFound`; requester is not the seller (an Admin too) → `Photo.NotSeller` (`Forbidden`); `PhotoIds` is not exactly the set of photo ids of the listing (wrong count, repeated, unknown or missing id) → `Photo.OrderMismatch` (`Validation`), nothing saved. On success: `Photo.MoveTo(i)` and `photos.Update` for each id, one `CommitAsync`, and the response lists the photos in the new order.
- `Features/Photos/UploadPhoto/UploadPhotoHandler.cs`: the new photo gets `Position` = max `Position` of the non-generated photos + 1 (0 when there are none; generated photos are ignored). `storage.SaveAsync` throwing (anything but `OperationCanceledException`) → `Photo.StorageFailed` (`Validation`).

Files (add to the existing test classes, never a second class for the same handler): `Domain/Listings/ListingTests.cs`, `Features/Listings/CreateListing/CreateListingHandlerTests.cs`, `UpdateListing/UpdateListingHandlerTests.cs`, `SuggestPrice/SuggestPriceHandlerTests.cs`, `GetListingById/GetListingByIdHandlerTests.cs`, `Features/Photos/GetListingPhotos/GetListingPhotosHandlerTests.cs`, `Features/Photos/UploadPhoto/UploadPhotoHandlerTests.cs`, and `Features/Photos/ReorderPhotos/ReorderPhotosHandlerTests.cs` (new). In `FakePhotoRepository` count `Update` in `UpdateCount`; the storage fake must be able to throw.

Tests to add:
- `RequireClassification`: both set → success with the values; category null → `Listing.CategoryRequired`; condition null → `Listing.ConditionRequired`; both null → `Listing.CategoryRequired` (category first).
- `IsVisibleTo`: `Draft` seller → true; `Draft` other member → false; `Draft` anonymous (`null`) → false; `Draft` Admin → true; `Active` anonymous → true.
- CreateListing, UpdateListing, SuggestPrice: null category → `Listing.CategoryRequired`; null condition → `Listing.ConditionRequired`; nothing is saved (`AddCount` and `UpdateCount` 0, no commit).
- GetListingById and GetListingPhotos: a `Draft` is returned to its seller and to an Admin; for another member and for an anonymous requester → `Listing.NotFound` (NotFound). An `Active` listing is returned to anyone. GetListingPhotos: photos come back in `Position` order, ties by `CreatedAt` (seed them out of order).
- ReorderPhotos: success (three photos, ids reversed) → each photo has its new `Position`, the response is in the new order, `UpdateCount` 3, one commit; the seller of a `Draft` can reorder; unknown listing → `Listing.NotFound`; a `Draft` of another member → `Listing.NotFound`; another member (and an Admin who is not the seller) on an `Active` listing → `Photo.NotSeller`, nothing saved; `PhotoIds` with a missing id, with an unknown id, with a repeated id, and an empty list on a listing with photos → each `Photo.OrderMismatch`, positions unchanged, no commit; an empty list on a listing without photos → success, empty `Items`.
- UploadPhoto: first photo → `Position` 0; with photos at 0 and 1 → the new one gets 2; with a gap (0 and 5) → 6; a generated photo is ignored in the computation; storage throws `IOException` → `Photo.StorageFailed`, the photo is not added and not committed; storage throws `OperationCanceledException` → it is not turned into `Photo.StorageFailed` (assert that the exception propagates).

Rules for this feature:
- Use fixed ids (`SellerId`, `OtherMemberId`, `AdminId`) and a fixed `DateTimeOffset`; never real time.
- Every failure test asserts the error code and the `ErrorType`, and that the repositories and the unit of work were not changed.
- Query handlers (`GetListingById`, `GetListingPhotos`) never commit.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Search by meaning (Anca)

Production code (read it before generating):
- `Common/Search/SearchText.cs`: `Fold(text)` → lower case (invariant) and without diacritics: `"Căști"` → `"casti"`, `"ȘTIINȚIFIC"` → `"stiintific"`; both forms of ș/ț (comma `ș` U+0219 and cedilla `ş` U+015F) become `s`/`t`; other characters stay (`"Laptop-15"` → `"laptop-15"`).
- `Common/Search/SemanticSelectionRules.cs`: `SemanticSelectionRules(MinSimilarity, MaxDistanceFromBest, MaxResults)`, `Default` = `(0.36, 0.15, 10)`. `Common/Search/SemanticMatchSelection.cs`: `Select(scored, rules)`: drops the matches under `MinSimilarity` (equal is kept), orders by `Similarity` descending then `ListingId`, keeps only the ones with `Similarity >= best - MaxDistanceFromBest` (equal is kept), then at most `MaxResults`. Nothing left → empty list.
- `Features/Listings/GetListings/SearchMatch.cs`: `SearchMatch { Text, Meaning }`; `Features/Listings/GetListings/ListingSearch.cs`: `MinLengthForMeaning` = 3. `Rank(candidates, search, meaning)`: first the candidates whose folded title contains the folded, trimmed search (newest `CreatedAt` first, then `Id`) as `Text`; then the `meaning` matches in their given order as `Meaning`, skipping the ones already found by text and the ids that are not among the candidates.
- `Features/Listings/GetListings/GetListingsHandler.cs` (changed): constructor `(IListingRepository, ISemanticSearch)`. `GetListingsQuery.AllowedSorts` is now `relevance, newest, price_asc, price_desc`; an unknown sort → `Listings.InvalidSort` with the message `Sort must be relevance, newest, price_asc or price_desc.`. Without a search (null, empty or spaces) nothing changes: every filtered Active listing, newest first, `Match` null, and `ISemanticSearch` is not called. With a search (trimmed): `ISemanticSearch.FindAsync(trimmed search)` is called only when the trimmed search has at least 3 characters, then `ListingSearch.Rank` on the filtered listings (status Active, category, condition, price range); sort null or `relevance` keeps that order, `newest` orders all of them by `CreatedAt` desc, `price_asc`/`price_desc` by price (ties by `Id`). `TotalCount` counts text and meaning matches; paging comes after the sort. Each item has `Match` (`Text`/`Meaning`), null without a search.
- `Features/Listings/GetListings/GetListingsResponse.cs`: `GetListingsItem` has a new last field `Match` (`SearchMatch?`, default null); `From(listing, match = null)`.
- `Infrastructure/Search/ListingEmbedding.cs`: `Create(listingId, embedding, model, textHash, now)` and `Replace(embedding, model, textHash, now)` set every field (`Embedding` is a `Pgvector.Vector` of the array); `HashOf(title, description)` = lowercase hex SHA-256 of `"{title}\n{description}"` (UTF-8), 64 characters, the same for the same text, different when the title or the description changes, and `null` description is the same as `""`.
- `Infrastructure/Search/QueryEmbeddingCache.cs`: `GetOrAdd(query, embed)`: the key is the query in lower case with the spaces collapsed (`"  Laptop   Dell "` → `"laptop dell"`); `embed` is called with the key, only the first time for a key; another key calls it again.
- `Infrastructure/Search/SemanticSearchOptions.cs`: defaults `Enabled` true, `ModelPath` `ml-models/semantic-search`, `Threads` 1, the three numbers of `SemanticSelectionRules.Default`; `Rules` builds the record from the three properties; `FullModelPath` is `Path.Combine(AppContext.BaseDirectory, ModelPath)` (an absolute `ModelPath` stays as it is).

Files: `Common/Search/SearchTextTests.cs` (new), `Common/Search/SemanticMatchSelectionTests.cs` (new), `Features/Listings/GetListings/ListingSearchTests.cs` (new), `Features/Listings/GetListings/GetListingsHandlerTests.cs` (existing: pass the new fake to every `new GetListingsHandler(...)` and update the expected `InvalidSort` message; keep every other assertion; add the new tests in the same class), `Infrastructure/Search/ListingEmbeddingTests.cs`, `Infrastructure/Search/QueryEmbeddingCacheTests.cs`, `Infrastructure/Search/SemanticSearchOptionsTests.cs` (new).

Fakes: add `Fakes/FakeSemanticSearch.cs` implementing `ISemanticSearch`: returns the `Matches` list set by the test (empty by default) and records every query it got (`Queries`). Reuse `FakeListingRepository`.

Tests to add:
- `Fold`: the examples above; an empty string stays empty.
- `Select`: under the minimum dropped, exactly the minimum kept; order by similarity then id (two equal similarities); the distance from the best (a match exactly `best - MaxDistanceFromBest` kept, one just below dropped); `MaxResults` cuts after ordering; all under the minimum → empty; empty input → empty.
- `Rank`: a title match with different case and diacritics (`"Casti wireless"` for search `"Căști"`) is `Text`; text matches newest first; a meaning match that is also a text match appears once, as `Text`; a meaning match whose id is not a candidate is dropped; meaning matches keep the order given; no match at all → empty.
- `GetListingsHandler`: a search of 2 characters does not call the fake (`Queries` empty) but still finds by title; a search of 3+ characters calls it once with the trimmed search; a listing returned by the fake comes after the title matches with `Match` `Meaning`; a meaning match that is `Draft`, `Hidden`, `Reserved` or outside the category/condition/price filters is not returned; `sort=relevance` and no sort give the same order; `sort=newest`, `price_asc`, `price_desc` reorder text and meaning matches together; `TotalCount` and paging count both kinds; without a search the fake is not called and `Match` is null on every item.
- `ListingEmbedding`, `QueryEmbeddingCache`, `SemanticSearchOptions`: the behaviour listed above.
- `AddCampusMarketSearch` (`Infrastructure/Search/SearchServiceCollectionExtensionsTests.cs`, on a plain `ServiceCollection` with an in-memory `IConfiguration`): `SemanticSearch:Enabled` true and `ModelPath` a temp folder with three **empty** files `model_q4.onnx`, `model_q4.onnx_data`, `tokenizer.model` → one `ITextEmbedder` descriptor, Singleton, `ImplementationType` `GemmaTextEmbedder` (never resolve it); one file missing → no `ITextEmbedder`; `Enabled` false with the three files → no `ITextEmbedder`; without an embedder the scoped `ISemanticSearch` resolves to `NoSemanticSearch` and finds nothing; `ListingIndexSignal` and `QueryEmbeddingCache` are singletons; one `IHostedService` is `ListingIndexService`. This is the only test that may create files, only under `Path.GetTempPath()`, deleted at the end.

Rules for this feature:
- Use fixed ids and a fixed `DateTimeOffset`; never real time; never load the real model or touch the disk except the temp folder above (`GemmaTextEmbedder`, `ListingIndexer`, `SemanticListingSearch` and `ListingIndexService` are covered by the integration tests and by `ML.Tests`).
- Then run the tests with coverage as this skill says: `SearchText.cs`, `SemanticMatchSelection.cs`, `SemanticSelectionRules.cs`, `ListingSearch.cs`, `GetListingsHandler.cs`, `ListingEmbedding.cs`, `QueryEmbeddingCache.cs`, `SemanticSearchOptions.cs` and `SearchServiceCollectionExtensions.cs` are at 100% for lines and branches (only the `SemanticListingSearch` branch of the `ISemanticSearch` factory may stay uncovered here: it needs the database and is covered by the integration tests).
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Listing expiry (Diana)

Production code (read it before generating; commit fa16910):
- `Domain/Listings/Listing.cs`: `Publish(expiresAt)` sets `ExpiresAt` (and `Version` + 1); `Expire(currentTime)` returns `true` only for an `Active` listing with `ExpiresAt` not null and `ExpiresAt <= currentTime`: it becomes `Expired`, `Version` + 1; otherwise `false`, nothing changes (Draft, Reserved, Sold, Hidden never expire). `Renew(expiresAt)`: an `Expired` listing becomes `Active` with the new `ExpiresAt`; any other status gives `Listing.NotExpired` (`Validation`, "Only an expired listing can be renewed.").
- `Features/Listings/ExpireListings/ExpireListingsHandler.cs`: `ExpireListingsCommand()` (a system job). Gets every listing and calls `Expire(now)` with the `TimeProvider`; for each expired one: `repository.Update` and a `Notification` (`NotificationType.ListingExpired`, to the seller, text `Your listing {Title} expired`, related id = listing id). No expired listing: returns 0, no commit. Otherwise one `CommitAsync`, and only after it one email per seller (`IEmailSender`, link `{FrontendOptions.BaseUrl}/my/listings`). A seller not found: no email. An email that throws (anything but `OperationCanceledException`) is swallowed: the expiry stays committed and the other emails are still sent. Returns the number expired.
- `Features/Listings/RenewListing/RenewListingHandler.cs`: `RenewListingCommand(Id, RequesterId)`. Order of the checks: missing listing gives `Listing.NotFound`; requester is not the seller (an Admin too) gives `Listing.NotOwner` (`Forbidden`); an `Expired` listing in an inactive category gives the error of `CheckAcceptsListings()`; then `Renew(now + ListingOptions.ExpiryDays)`, so any other status gives `Listing.NotExpired` (the category is not checked for it). Success: `Update`, one commit, returns the id.

Files: `Domain/Listings/ListingTests.cs` (add), `Features/Listings/ExpireListings/ExpireListingsHandlerTests.cs` and `Features/Listings/RenewListing/RenewListingHandlerTests.cs` (new); update `PublishListingHandlerTests` for the new `ExpiresAt`. Fakes: a fake `TimeProvider` (fixed `Now`, can be moved), a fake `IEmailSender` that records messages and can throw, a notification repository fake that counts `Add`, the member and category fakes, `IOptions<ListingOptions>` with `ExpiryDays` 30.

Tests to add:
- `Publish`: `ExpiresAt` equals the given value, `Version` + 1.
- `Expire`: `Active` at `ExpiresAt` minus 1 second gives `false`, unchanged; at exactly `ExpiresAt` gives `true`, `Expired`, `Version` + 1; `Draft`, `Reserved`, `Sold`, `Hidden` and `Expired` past `ExpiresAt` (`[Theory]`) give `false`, status and `Version` unchanged; a second call returns `false`.
- `Renew`: `Expired` becomes `Active` with the new `ExpiresAt` (different from the old one), `Version` + 1; `Draft`, `Active`, `Reserved`, `Sold`, `Hidden` (`[Theory]`) give `Listing.NotExpired` with the exact message, nothing changed.
- ExpireListings: no listings: 0, `SaveCount` 0, no email. One `Active` past `ExpiresAt`, one `Active` not yet expired, one `Reserved` and one `Draft` past `ExpiresAt`: result 1, only that one is `Expired`, `UpdateCount` 1, one notification (type, seller id, text, listing id), one commit, one email to the seller (address, subject, the body contains the title and the link). Two expired: 2, one commit, two notifications, two emails. The clock comes from the fake `TimeProvider` (move it to cross `ExpiresAt`). The email sender throws: the result is still 1, the listing is `Expired`, the commit happened and the notification was added; with two sellers and the first email throwing, the second email is still sent. A seller that does not exist: expiry committed, no email, no exception. The email is sent after the commit (record the order in the fakes).
- RenewListing: success: listing `Active`, `ExpiresAt` = `Now` + 30 days, `Version` + 1, `UpdateCount` 1, one commit, returns the id. Unknown id: `Listing.NotFound`. Another member and an Admin: `Listing.NotOwner`. An `Active` listing (owner): `Listing.NotExpired`. An `Expired` listing in a deactivated category: the category error, listing still `Expired`. An `Active` listing in a deactivated category: `Listing.NotExpired` (not the category error). Every failure: nothing saved.

Rules for this feature:
- Use fixed ids (`SellerId`, `OtherMemberId`, `AdminId`) and a fixed `DateTimeOffset`; never real time.
- Every failure test asserts `ErrorType`, the exact `Error.Code` and `Error.Message`, and that the repositories and the unit of work were not changed.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Review notification and reviewed flag (Diana)

Production code (read it before generating): `Features/Reviews/AddReview/AddReviewHandler.cs` (new `INotificationRepository` parameter), `Domain/Notifications/NotificationType.cs` (new `ReviewReceived`), `Domain/Reviews/IReviewRepository.cs` (new `GetReviewedListingIdsAsync(reviewerId)`), `Features/Members/GetMyReservations/` (new `IReviewRepository` parameter, new last field `Reviewed` in `MyReservationItem`).

Fakes: `FakeReviewRepository` already has `GetReviewedListingIdsAsync` (the listing ids of the reviews of that reviewer); `FakeNotificationRepository` already exists. Pass both to the handlers.

Tests to add:
- `AddReviewHandler`, success: exactly one notification added, with `Type` `ReviewReceived`, recipient = the listing's `SellerId` (not the reviewer), `ListingId` = the listing id, `CreatedAt` = the review's `CreatedAt`, unread, and the text `"{reviewer name} rated {listing title} {rating}/5"` built from the seeded member and listing (for example `"Ana rated Calculus book 4/5"`). The review and the notification are saved with one commit.
- `AddReviewHandler`, every failure (`Listing.NotFound`, `Member.NotFound`, `Review.SaleNotCompleted`, `Review.InvalidRating`, `Review.CommentTooLong`, `Review.NotBuyer`, `Review.AlreadyExists`): no notification added, no review added, no commit.
- `GetMyReservationsHandler`: a completed (sold) reservation of the member without a review → `Reviewed` false; after seeding `Review.Create(...)` for that listing in the fake → `Reviewed` true; a reservation of the member on a listing that is only reserved, expired or cancelled → `Reviewed` false; a review written by another member for a listing does not set `Reviewed` for this member; a reviewed and a not reviewed reservation of the member in the same response get the right flag each. Other members' reservations are still not returned.

Rules for this feature:
- Use fixed ids and a fixed `DateTimeOffset`; never real time.
- Every failure test asserts `ErrorType`, the exact `Error.Code` and `Error.Message`, and that nothing was changed.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Price offers (Diana)

Production code (read it before generating; commit be13bc7):
- `Domain/Offers/Offer.cs` (`OfferStatus`: `Pending`, `Accepted`, `Rejected`, `Countered`, `Withdrawn`). `Offer.Make(listing, buyerId, amount, now)`: empty buyer gives `Offer.BuyerEmpty`; the seller as buyer gives `Offer.OwnListing`; a listing that is not `Active` gives `Offer.ListingNotActive`; amount <= 0 gives `Offer.AmountInvalid`; amount > `Money.MaxAmount` gives `Offer.AmountTooHigh` (all `Validation`). Success: `Pending`, `ProposedById` = buyer, `ParentOfferId` null, `RespondedAt` null, `CreatedAt` = now. `RecipientId` = the side that did not propose the offer.
- `CheckCanAnswer(memberId)` (used by `Accept`, `Reject`, `Counter`): not buyer or seller gives `Offer.NotParticipant` (`Forbidden`); the proposer gives `Offer.NotRecipient` (`Forbidden`); status not `Pending` gives `Offer.NotPending` (`Validation`).
- `Accept(memberId, listing, now)`: after the answer check, a listing that is not `Active` (or another listing) gives `Offer.ListingNotActive`; otherwise `listing.Reserve(BuyerId, now, Money.Create(Amount))`: the listing becomes `Reserved`, the reservation has `MemberId` = buyer and `AgreedPrice` = the amount; the offer becomes `Accepted`, `RespondedAt` = now. `Reject` sets `Rejected` and `RespondedAt`. `Counter(memberId, listing, amount, now)`: the answer check, then the listing and amount checks of `Make`; the old offer becomes `Countered` (`RespondedAt` = now) and a new `Pending` offer is returned: same listing, buyer and seller, `ProposedById` = the member, `ParentOfferId` = the old id. `Withdraw(memberId, now)`: not the buyer gives `Offer.NotBuyer` (`Forbidden`, a participant) or `Offer.NotParticipant` (a stranger); an offer proposed by the seller gives `Offer.NotOwnOffer` (`Validation`); not `Pending` gives `Offer.NotPending`; success `Withdrawn`. `CloseBecauseListingReserved(now)`: `Pending` becomes `Rejected` and returns `true`; any other status returns `false`, unchanged.
- `Domain/Listings/Reservation.cs`: `AgreedPrice` (null without an offer); `PriceFor(listing)` = `AgreedPrice` or `listing.Price.Amount`. `Listing.Reserve(buyerId, now, agreedPrice = null)` without a price leaves `AgreedPrice` null.
- `Features/Offers/MakeOffer/MakeOfferHandler.cs`: `Listing.NotFound`, then `Member.NotFound`, then the `Offer.Make` errors, then `Offer.AlreadyPending` (`Conflict`) when `HasPendingAsync(listing, buyer)` (from either side). When no conversation exists for the listing and buyer, one is opened with `Conversation.Open`, **without** a message (the offer is shown in the conversation by itself); otherwise the existing one is used. Adds the offer and one `OfferReceived` notification to the seller (`"{buyer name} offered {amount} lei for {title}"`), one commit; returns the conversation id and the offer.
- `CounterOfferHandler`: `Offer.NotFound`, the `Counter` errors, adds the new offer and one `OfferCountered` notification to the new offer's `RecipientId` (`"{name} countered with {amount} lei for {title}"`), one commit. `RejectOfferHandler`: `Offer.NotFound`, the `Reject` errors, one `OfferRejected` notification to `ProposedById` (`"{name} rejected your offer of {amount} lei for {title}"`), one commit. `WithdrawOfferHandler`: `Offer.NotFound`, the `Withdraw` errors, one commit, no notification.
- `AcceptOfferHandler`: `Offer.NotFound`, `CheckCanAnswer`, then the buyer's `Active` reservations over all listings: 3 or more gives `Offer.BuyerReservationLimit` (`Validation`; `ReserveListingHandler.MaxActiveReservations` = 3); then `Accept`. Notifications (`OfferAccepted`): `"{accepting member} accepted your offer of {amount} lei for {title}"` to `ProposedById` and `"You accepted the offer of {amount} lei for {title}"` to the accepting member. Every other `Pending` offer on the listing is rejected (`CloseBecauseListingReserved`) and its buyer gets an `OfferRejected` notification (`"The offer of {amount} lei for {title} was closed: the listing was reserved by another buyer"`); the accepted one and non-`Pending` ones are not touched. One commit. Returns the offer and the reservation (`AgreedPrice`, `Status` `Active`).
- `Features/Listings/ConfirmSale/ConfirmSaleHandler.cs`: the sale record gets `reservation.PriceFor(listing)` as `soldPrice` (the agreed price, or the listing price without an offer). `GetConversationHandler` returns `Offers` (`GetForConversationAsync(listingId, buyerId)`, the oldest first) after the messages; `GetMyReservationsHandler` returns `AgreedPrice`.

Files: `Domain/Offers/OfferTests.cs` (new), `Domain/Listings/ListingTests.cs` and `ReservationTests.cs` (add), `Features/Offers/<Slice>/<Slice>HandlerTests.cs` (new, five slices), `ConfirmSaleHandlerTests`, `GetConversationHandlerTests`, `GetMyReservationsHandlerTests` (add). Fakes: `FakeOfferRepository` already exists (check that `HasPending` and `GetPendingForListing` only count `Pending`); the listing, member, conversation and notification fakes, a fixed `TimeProvider`.

Tests to add:
- `Offer.Make`: success (all fields); `Offer.BuyerEmpty`, `Offer.OwnListing`, `Offer.ListingNotActive` (`[Theory]` over `Draft`, `Reserved`, `Sold`, `Hidden`, `Expired`), `Offer.AmountInvalid` (0, -1), `Offer.AmountTooHigh` (`Money.MaxAmount` + 0.01); `MaxAmount` itself is accepted.
- `Accept`, `Reject`, `Counter`: success by the recipient; the proposer gives `Offer.NotRecipient`; a stranger `Offer.NotParticipant`; every non-`Pending` status (`[Theory]`) `Offer.NotPending`; the seller's counter-offer can be accepted by the buyer, not by the seller. `Accept` on a listing that is not `Active` gives `Offer.ListingNotActive`, the offer stays `Pending`, the listing unchanged. `Counter` chain: buyer offer, seller counter, buyer counter to the counter (`ParentOfferId` chain, `ProposedById` alternates), the amount rules apply to the counter. Every failure changes nothing (status, `RespondedAt`).
- `Withdraw`: the buyer on his own `Pending` offer succeeds; the seller `Offer.NotBuyer`; a stranger `Offer.NotParticipant`; the buyer on the seller's counter-offer `Offer.NotOwnOffer`; a non-`Pending` offer `Offer.NotPending`. `CloseBecauseListingReserved`: both results.
- `Reserve` with an agreed price: `AgreedPrice` set, `PriceFor` returns it; without: null and the listing price. The 3-reservation limit is checked in `AcceptOfferHandler`, not in `Reserve`.
- `MakeOfferHandler`: success without a conversation: a conversation exists with **no** message, `CreatedAt` and `LastMessageAt` = `Now`, one offer, one `OfferReceived` notification (recipient the seller, exact text, listing id), one commit; with an existing conversation: no second one, no new message; failure order (`Listing.NotFound`, `Member.NotFound`, domain errors, `Offer.AlreadyPending` for a Pending offer of this buyer, also a seller counter); a Pending offer of another buyer or a non-`Pending` offer of this buyer does not block. Every failure: no offer, no conversation, no notification, no commit.
- `CounterOfferHandler`, `RejectOfferHandler`, `WithdrawOfferHandler`: success (statuses, new offer added, the notification type, recipient and exact text, one commit; withdraw: no notification at all); `Offer.NotFound` and every domain error: nothing added, no notification, no commit.
- `AcceptOfferHandler`: success: offer `Accepted`, listing `Reserved`, one reservation of the buyer with `AgreedPrice`, two `OfferAccepted` notifications (texts above, recipients), one commit, the response; two other buyers' `Pending` offers on the listing become `Rejected` with `RespondedAt` and each gets `OfferRejected`; a `Rejected` or `Withdrawn` offer of another buyer is untouched and gets no notification; accepted by the buyer on a seller counter-offer: the notification for the seller says the buyer's name. The buyer with 2 active reservations succeeds; with 3 `Offer.BuyerReservationLimit` (an `Expired` or `Cancelled` reservation does not count; reservations on other listings do), nothing changed, no commit. `Offer.NotFound`, `Offer.NotRecipient`, `Offer.NotParticipant`, `Offer.NotPending`, `Offer.ListingNotActive`: nothing saved.
- `ConfirmSaleHandler`: reservation with `AgreedPrice` 80 on a listing priced 100: the sale record has `soldPrice` 80; a reservation without it: 100. `GetConversationHandler`: `Offers` contains the offers of that listing and buyer only, the oldest first, mapped fields; none when there are none. `GetMyReservationsHandler`: `AgreedPrice` shown, null without an offer.

Rules for this feature:
- Use fixed ids (`SellerId`, `BuyerId`, `OtherBuyerId`, `StrangerId`) and a fixed `DateTimeOffset`; never real time. Build offers through `Offer.Make` and listings through the domain (`Publish`), never by reflection.
- Every failure test asserts `ErrorType`, the exact `Error.Code` and `Error.Message`, and that the repositories and the unit of work were not changed.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Member blocking (Diana)

Production code (read it before generating; branch feature/member-blocking, not committed yet):
- `Domain/Blocks/MemberBlock.cs`: `Create(blockerId, blockedId, createdAt)`: the same id twice gives `Block.Self` (`Validation`); otherwise `Id` is new, `BlockerId`, `BlockedId` and `CreatedAt` are the arguments. `MemberBlock.BlockedError()` is `Member.Blocked`, `Forbidden`, message "This member has blocked you.". `IMemberBlockRepository`: `Add`, `GetAsync(blocker, blocked)`, `IsBlockedAsync(blocker, blocked)`, `GetByBlockerAsync` (newest first), `GetBlockedIdsAsync`, `Delete`. The block is one way: only `IsBlockedAsync(recipient, actor)` stops the actor.
- `Domain/Offers/Offer.cs`: `CloseBecauseBlocked(now)`: a `Pending` offer becomes `Rejected` with `RespondedAt` = now and returns true; any other status returns false and nothing changes. `IOfferRepository.GetPendingBetweenAsync(a, b)`: the `Pending` offers on any listing where one is the buyer and the other the seller, in either direction.
- `Features/Blocks/BlockMember/BlockMemberHandler.cs`: `Block.Self` first (nothing loaded), then `Member.NotFound` for the blocked member (`NotFound`); when the block already exists it returns the blocked id with no change and no commit (idempotent); otherwise adds the block, calls `CloseBecauseBlocked` on every `GetPendingBetweenAsync` offer (no notification is added), one commit; returns the blocked id. `UnblockMemberHandler`: removes the block and commits once; no block (or an unknown member) returns the id with no change and no commit. `GetMyBlockedHandler`: the caller's blocks only, newest first, `MemberId`, `Name`, `BlockedAt`; empty list when none.
- `Member.Blocked` is checked right after the listing and the member are loaded (and before the domain rules) with `IsBlockedAsync(listing.SellerId, buyerId)` in `MakeOfferHandler`, `StartConversationHandler` and `ReserveListingHandler`; in `CounterOfferHandler` with `IsBlockedAsync(offer.ProposedById, memberId)`, only when `CheckCanAnswer(memberId)` is null; in `SendMessageHandler` with `IsBlockedAsync(conversation.OtherParticipant(senderId), senderId)`, only when the sender is a participant (a stranger still gets `Conversation.NotParticipant`). The endpoints answer 403 for it.
- `GetListingsHandler` (`query.ViewerId`), `GetSimilarListingsHandler` (`query.ViewerId`) and `GetMyFavoritesHandler` leave out the listings whose `SellerId` the viewer blocked; `ViewerId` null (anonymous) leaves everything in; `totalCount` does not count the hidden ones.

Files: `Domain/Blocks/MemberBlockTests.cs` (new), `Domain/Offers/OfferTests.cs` (add `CloseBecauseBlocked`), `Features/Blocks/<Slice>/<Slice>HandlerTests.cs` (new, three slices), and add to the tests of `MakeOfferHandler`, `CounterOfferHandler`, `StartConversationHandler`, `SendMessageHandler`, `ReserveListingHandler`, `GetListingsHandler`, `GetSimilarListingsHandler`, `GetMyFavoritesHandler`. Fakes: `FakeMemberBlockRepository` exists (its `Items` list is public), `FakeOfferRepository.GetPendingBetweenAsync` exists (check that it only counts `Pending` and both directions).

Tests to add:
- `MemberBlock.Create`: success (all fields, `Id` not empty); `Block.Self` (`Validation`). `BlockedError()`: code, type `Forbidden`, message.
- `CloseBecauseBlocked`: `Pending` gives true, `Rejected`, `RespondedAt` = now; `[Theory]` over `Accepted`, `Rejected`, `Countered`, `Withdrawn`: false, status and `RespondedAt` unchanged.
- `BlockMemberHandler`: success: one block added with the right ids and time, one commit, returns the blocked id; `Block.Self`: nothing added, no commit, the member repository not asked; `Member.NotFound`: nothing added, no commit; blocking twice: still one block, the second call succeeds with no commit; pending offers: the offers between the two (blocker as buyer or as seller, on two listings) become `Rejected`, an offer already `Accepted` or `Countered` and an offer between the blocker and a third member are untouched, and no notification is added to `FakeNotificationRepository`.
- `UnblockMemberHandler`: success removes only that block (another block of the same blocker and a block of the other member on the blocker stay), one commit; no block: succeeds, no commit; unknown member: succeeds. `GetMyBlockedHandler`: newest first, names, only the caller's blocks (not the ones where the caller is the blocked), empty list.
- `Member.Blocked` (`Forbidden`, message) in `MakeOfferHandler`, `StartConversationHandler` (new and existing conversation) and `ReserveListingHandler` when the seller blocked the buyer: nothing added, no notification, no commit. The same call works when nobody is blocked, when the BUYER blocked the seller (one way) and when a third member is blocked. `CounterOfferHandler`: the member who answers gets `Member.Blocked` when the proposer of the offer blocked him; the offer stays `Pending`, no new offer, no notification, no commit; the proposer's own block on the answering member does not stop the counter. `SendMessageHandler`: the sender blocked by the other participant gets `Member.Blocked` with no message added; the blocker can still write; a stranger gets `Conversation.NotParticipant` (not `Member.Blocked`).
- `GetListingsHandler`: with `ViewerId` the listings of the blocked seller are missing from `Items` and from `totalCount`, other sellers stay; without `ViewerId` all stay; a block made by someone else changes nothing. `GetSimilarListingsHandler`: the blocked seller's listing is never a candidate (also when it is the closest). `GetMyFavoritesHandler`: a favorite of a blocked seller's listing is left out and not counted; the favorite is still in the fake repository.

Rules for this feature:
- Use fixed ids (`SellerId`, `BuyerId`, `OtherBuyerId`, `StrangerId`) and a fixed `DateTimeOffset`; never real time. Build listings and offers through the domain, blocks through `MemberBlock.Create`, never by reflection.
- Check `Error.Code`, `Error.Type` and `Error.Message`, and that the repositories, the notifications and the unit of work were not changed on every failure.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Listing statistics (Diana)

Production code (read it before generating; branch feature/listing-stats, not committed yet):
- `Domain/Views/ListingView.cs`: `KeyOf(memberId, visitorId)`: a member id gives `m:<id as N, no dashes>` (the member wins when both are given), otherwise `v:<visitor id as N>`. `Create(listingId, viewerKey, now)`: `Id` is new, `ListingId`, `ViewerKey` and `CreatedAt` are the arguments, `Day` is the UTC date of `now` (a `now` with a +02:00 offset just after midnight gives the previous UTC day). `ViewerMissingError()` is `View.ViewerMissing`, `Validation`. `IListingViewRepository`: `TryAddAsync(view)` (true when the view is new), `GetViewDaysAsync`, `GetFavoriteTimesAsync`, `GetMessageTimesAsync`, `GetOfferTimesAsync`.
- `Features/Views/RecordView/RecordViewHandler.cs`: no member id and no visitor id: `View.ViewerMissing`, nothing loaded; unknown listing: `Listing.NotFound` (`NotFound`); the seller's own view, a `Draft` listing and a `Hidden` listing return `false` and never call `TryAddAsync`; `Active`, `Reserved`, `Sold` and `Expired` listings add the view with `TryAddAsync` and return its answer (true when new, false when the viewer already viewed the listing that day). The key comes from `KeyOf`; the time is `TimeProvider`.
- `Features/Views/GetListingStats/GetListingStatsHandler.cs`: `Days` outside 1-365 gives `Stats.InvalidDays` (`Validation`), checked before anything is loaded; unknown listing `Listing.NotFound`; a requester who is neither the seller nor an Admin gets `Listing.NotOwner` (`Forbidden`), the seller and an Admin (any id) get the data. The period ends today (UTC) and has `Days` entries, the oldest first (`From` = today - (Days - 1), `To` = today); each entry has the four counts of that UTC day, zero when there is nothing; `Totals` is the sum of `Daily`. The repositories are asked from `From` at 00:00 UTC; favorites, messages and offers are grouped by the UTC day of their time.

Files: `Domain/Views/ListingViewTests.cs` (new), `Features/Views/RecordView/RecordViewHandlerTests.cs` (new), `Features/Views/GetListingStats/GetListingStatsHandlerTests.cs` (new). Fakes by hand: a fake `IListingViewRepository` that keeps the views it was given in a set of (listing, key, day) and returns the lists you seed for the four getters (and records the `from` it received), the existing fake listing repository, a fixed `TimeProvider`.

Tests to add:
- `ListingView`: `KeyOf` with a member id, with a visitor id, with both (the member wins); `Create` success (all fields, `Id` not empty, `Day`); `Create` with a time whose UTC day differs from the day at its own offset; `ViewerMissingError()` code and type.
- `RecordViewHandler`: a visitor view of an `Active` listing is added with the key `v:<id>` and returns true; a member view uses `m:<id>`; the same viewer twice on the same day: the second returns false and only one view is kept; the same viewer the next day (move the clock) is counted again; two different viewers on the same listing both count; the seller (as member) on their own listing: false and nothing added, also with a visitor id; `[Theory]` over `Draft` and `Hidden`: false and nothing added; `[Theory]` over `Reserved`, `Sold`, `Expired`: counted; `View.ViewerMissing` (nothing loaded, nothing added); `Listing.NotFound` (nothing added). Check `Error.Code`, `Error.Type` and `Error.Message` on every failure.
- `GetListingStatsHandler`: `[Theory]` `Days` 0, -1 and 366: `Stats.InvalidDays`, the listing repository not asked; `Days` 1 and 365 are accepted; `Listing.NotFound`; `Listing.NotOwner` for a third member; the seller and an Admin (an id that is not the seller) succeed; with no data: `Daily` has `Days` entries, all zeros, the dates in order from `From` to `To` (today last), `Totals` all zero; with data: views, favorites, messages and offers on different days land on the right day and in the right count, two events on the same day add up, `Totals` equals the sum of `Daily`; an event at 23:30 at the offset -02:00 (already the next day in UTC) is counted on its UTC day; the fake received `From` = today - (Days - 1) (the times as 00:00 UTC of that day); the four counts do not mix (a message is never an offer).

Rules for this feature:
- Use fixed ids (`SellerId`, `BuyerId`, `AdminId`, `StrangerId`, `VisitorId`) and a fixed `DateTimeOffset`; never real time. Build listings through the domain (`Publish` for `Active`, then `Reserve`, `ConfirmSale`, `Expire` or the hide method for the other statuses), never by reflection.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Spam in messages (Anca)

Production code (branch feature/message-spam, not committed yet; read it before generating):
- `Common/Moderation/IMessageSpamDetector.cs`: `Check(text)` → `MessageSpamCheck(Verdict, Probability)`; `MessageSpamVerdict { Clean, Suspicious, Blocked }`.
- `Domain/Conversations/Message.cs`: new `SpamProbability` (`double?`, null until checked) and `IsSuspicious` (`bool`, false until checked); `RecordSpamCheck(probability, isSuspicious)` sets both.
- `Features/Conversations/MessageSpamGuard.cs`: `BlockedError()` → `Error.Validation("Message.Spam", "The message looks like a scam (money or card data asked for, or a suspicious link) and was not sent.")`. `Check(detector, message)`: calls `detector.Check(message.Text)` once (the trimmed text the domain saved); `Blocked` → failure with that error and the message is not changed (`SpamProbability` stays null); `Suspicious` → `RecordSpamCheck(probability, true)` and success with the same message; `Clean` → `RecordSpamCheck(probability, false)` and success.
- `Features/Conversations/SendMessage/SendMessageHandler.cs` (changed): constructor `(IConversationRepository, IMemberBlockRepository, IMessageSpamDetector, IUnitOfWork, TimeProvider)`. After `conversation.Send` succeeds, `MessageSpamGuard.Check`; blocked → the `Message.Spam` failure and `CommitAsync` is NOT called; otherwise commit and the `MessageResponse` with `IsSuspicious`. The detector is not called when the conversation is missing, the sender is blocked, the sender is not a participant, or the text is empty/too long (those errors come first, unchanged).
- `Features/Conversations/StartConversation/StartConversationHandler.cs` (changed): constructor `(IListingRepository, IMemberRepository, IConversationRepository, IMemberBlockRepository, IMessageSpamDetector, IUnitOfWork, TimeProvider)`. New conversation: `Conversation.Start`, then the guard; blocked → `Message.Spam`, the conversation is NOT added to the repository and nothing is committed. Existing conversation: `Send` then the guard; blocked → `Message.Spam`, no commit. Earlier errors (listing/member not found, blocked member, own listing, listing not available, empty/too long text) come first and do not call the detector.
- `MessageResponse` and `GetConversation`'s `ConversationMessage` have a new last field `IsSuspicious`; `GetMyConversations`' `MyConversationItem` has `LastMessageIsSuspicious` right after `LastMessageSenderId` (from the last message).
- `Infrastructure/ML/MessageSpamRules.cs`: `Matches(text)`, text folded to lower case without diacritics and e-mail addresses removed first. True for: a link (`http://`, `https://`, `www.`, a word ending in `.ro .com .net .org .info .biz .xyz .io .me .ly .online .site .link .top`, e.g. `bit.ly/x`); a spelled link (`bani-rapizi punct ro`); `cvv`/`cvc`, `cifre din spate`, `codul de pe spate`; a code from an SMS or the bank (`codul primit prin SMS`, `banca iti trimite un cod`); money in advance (`trimite 150 lei avans`, `plata in avans`, `plata inainte`, `platesti acum`); the phrases `bani rapid`, `bani usor`, `profit garantat`, `castig garantat`, `castigi zilnic`, `fara risc`, `bitcoin`, `crypto`, `credit rapid`, `imprumut rapid`, `card cadou`, `carduri cadou`, `gift card`, `bonus la prima depunere`, `datele cardului`, `numarul cardului`, `data expirarii`, `poza cu cardul`, `enter your card`, `card details`, `datele de logare`. False for normal chat: `Suna-ma la 0745 123 456`, `Am WhatsApp, scrie-mi acolo`, `ana.pop@student.uaic.ro`, `Codul de la interfon e 23`, `Nu cer avans, platesti cand il vezi`, `Merge si 60 de lei?`.

Files: `Domain/Conversations/MessageSpamTests.cs` (new, `RecordSpamCheck` and the defaults), `Features/Conversations/MessageSpamGuardTests.cs` (new), `Infrastructure/ML/MessageSpamRulesTests.cs` (new), `Features/Conversations/SendMessage/SendMessageHandlerSpamTests.cs` and `Features/Conversations/StartConversation/StartConversationHandlerSpamTests.cs` (new). Existing files: `SendMessageHandlerTests.cs`, `SendMessageHandlerBlockedTests.cs`, `StartConversationHandlerTests.cs`, `StartConversationHandlerBlockedTests.cs` only get the new fake in their `new …Handler(...)` calls, and any test that builds a `MessageResponse`/`ConversationMessage`/`MyConversationItem` by hand gets the new field; keep every assertion. The `GetConversation`/`GetMyConversations` handler tests get one new test each: a suspicious message (`RecordSpamCheck(0.7, true)` on the seeded message) comes back with `IsSuspicious`/`LastMessageIsSuspicious` true, a normal one false.

Fakes: add `Fakes/FakeMessageSpamDetector.cs` implementing `IMessageSpamDetector`: returns `Result` (default `new(MessageSpamVerdict.Clean, 0.05)`), counts the calls (`CallCount`) and keeps the last text (`LastText`). Reuse `FakeConversationRepository`, `FakeUnitOfWork` (its commit count proves nothing was saved), `FakeMemberBlockRepository`.

Tests to add:
- `Message`: a new message has `SpamProbability` null and `IsSuspicious` false; `RecordSpamCheck(0.42, true)` sets both; a second call replaces them.
- Guard: the three verdicts as above; the detector gets exactly the message text; blocked leaves the message unchanged; the error has code `Message.Spam`, type `Validation` and the message above.
- Rules: every true and false example above as `[Theory]` rows, plus diacritics and capitals (`"Câștig GARANTAT"` true), an e-mail next to a link (`"scrie pe ana@x.ro sau intra pe www.oferta.ro"` true) and an e-mail alone (false).
- Send and Start handlers: `Clean` → 201 path, `IsSuspicious` false, the saved message has the probability, one commit; `Suspicious` → success with `IsSuspicious` true, saved with the probability; `Blocked` → `Message.Spam`, zero commits, and for Start with no conversation the repository has no conversation, for Start/Send with an existing one the response is the error (the in-memory message does not matter: nothing is committed); the detector gets the trimmed text (`"  Buna  "` → `"Buna"`); for each earlier error (not found, blocked member, not participant, empty text, too long) the detector `CallCount` stays 0.

Rules for this feature:
- Fixed ids and a fixed `DateTimeOffset`; never the real model (`MessageSpamDetector` with its `PredictionEnginePool` and the options validation are covered by the integration tests).
- Then run the tests with coverage as this skill says: `Message.cs`, `MessageSpamGuard.cs`, `MessageSpamRules.cs`, `SendMessageHandler.cs`, `StartConversationHandler.cs`, `MessageResponse.cs`, `GetConversationResponse.cs`, `GetMyConversationsHandler.cs` are at 100% for lines and branches.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Training labels (Carina)

Production code (written by hand, read it before generating; commits 8997ea1 and fb3597c):
- `Domain/TrainingExamples/TrainingExample.cs`: one labelled example per listing and kind (`TrainingExampleKind.Spam` or `Category`). `ForSpamDecision(listing, isSpam, adminId, createdAt)`: label `SpamLabel` (`"spam"`) or `NotSpamLabel` (`"not spam"`), `Source` `Report`. `ForCategoryChoice(listing, suggestedCategory, sellerId, createdAt)`: label = the **chosen** category (`listing.Category.ToString()`), `Source` `SellerChoice`. Both copy `listing.Title` and `listing.Description`, set a new `Id`, `CreatedBy`, `CreatedAt` and `UpdatedAt` null. `RelabelSpam` / `RelabelCategory(listing, ..., by, updatedAt)` change `Label`, `Title`, `Description`, `CreatedBy` and set `UpdatedAt`; `Id`, `Kind`, `Source` and `CreatedAt` stay. `ParseSuggestedCategory(value)`: only an exact category name, trimmed, case-insensitive; numbers (`"3"`) and lists (`"Textbook,Notes"`) give null.
- Errors, all `Validation`, in this order: category only: `TrainingExample.SuggestionInvalid` (missing or not a category name), then `TrainingExample.SameAsSuggested` (the seller kept the suggestion); then `TrainingExample.ListingEmpty`, `TrainingExample.CreatedByEmpty`, then the text errors of `Listing.ValidateText`. Relabel first checks `TrainingExample.KindMismatch` (other kind **or** other listing; the message names the kind: `"... not the spam example ..."` / `"... not the category example ..."`). A failed relabel changes nothing.
- `Domain/Reports/Report.cs`: new `Resolution` (`Pending` at creation, for user and automatic reports), `ResolvedAt` (null while pending), `IsPending`; `Confirm(resolvedAt)` and `Dismiss(resolvedAt)` work once, any second resolution gives `Report.AlreadyResolved` and keeps the first one. `IReportRepository.GetPendingByListingAsync(listingId)`: only the `Pending` reports of that listing.
- `Features/Moderation/HideListing/HideListingHandler.cs`: `HideListingCommand(ListingId, AdminId)`; constructor `(IListingRepository, IReportRepository, ITrainingExampleRepository, IUnitOfWork, TimeProvider)`. After `Hide()` succeeds: when the listing has pending reports, each is `Confirm(now)` and one `"spam"` example is recorded; without pending reports the listing is hidden as before with **no** example. Then `Update` and one commit.
- `Features/Moderation/DismissReports/DismissReportsHandler.cs`: `DismissReportsCommand(ListingId, AdminId)`. Order: 404 `Listing.NotFound`, `Report.NoPendingReports` (`Validation`, also when the listing only has resolved reports), then every pending report `Dismiss(now)`, one `"not spam"` example, one commit; the listing itself is not changed (no `Update`).
- `Features/Moderation/SpamTrainingExample.cs` (shared by both): an existing spam example of the listing is **relabelled** (never a second one); otherwise a new one is added only when `ForSpamDecision` succeeds (an empty `AdminId` records nothing, the request still succeeds).
- `Features/Moderation/GetReportedListings/GetReportedListingsHandler.cs`: only `Pending` reports count; a listing whose reports are all resolved is not returned.
- `CreateListingHandler` (new last parameter `ITrainingExampleRepository`) and `UpdateListingHandler` (new parameters `ITrainingExampleRepository, TimeProvider` after `ICategoryRepository`); both commands have a new last field `SuggestedCategory` (`string?`). Create: after `AddAsync` succeeds, `ForCategoryChoice` and `Add` only on success. Update: after `UpdateDetails` succeeds and only when `RequesterId == listing.SellerId` (an Admin edit records nothing): an existing category example is relabelled (a failed relabel keeps it unchanged), otherwise a new one is added on success. A missing, invalid or same-as-chosen suggestion never fails the request.
- `Features/Admin/TrainingExamples/TrainingExamplesHandler.cs`: query handler with only `ITrainingExampleRepository`. `Count` = all examples; `PerLabel` = one `TrainingExampleCount(Kind, Label, Count)` per kind and label, ordered by `Kind` (`Spam` first) then `Label` (ordinal); `Latest` = at most `TrainingExamplesQuery.LatestCount` (20) items, `LastChangedAt` = `UpdatedAt ?? CreatedAt`, newest `LastChangedAt` first, then `Id` ascending.

Fakes (hand-written, in `Fakes/`):
- `FakeTrainingExampleRepository : ITrainingExampleRepository`: a `List<TrainingExample>` exposed as `Items`, `Add` stores and counts in `AddCount`, `GetAsync(listingId, kind)` reads `Items` (null when missing), `GetAllAsync` returns a snapshot. Seed existing examples straight into `Items` (not through `Add`), so `AddCount` 0 proves a relabel.
- `FakeReportRepository`: add `GetPendingByListingAsync`, which returns the `Items` of that listing with `IsPending` true, as a snapshot.

Update the existing tests (keep every test and assertion): `CreateListingHandlerTests`, `UpdateListingHandlerTests` and `HideListingHandlerTests` only get the new constructor arguments (`new FakeTrainingExampleRepository()`, `new FixedTimeProvider(Now)`, `new FakeReportRepository()`) and `new HideListingCommand(listingId, AdminId)`.

Files: `Domain/TrainingExamples/TrainingExampleTests.cs` (new), `Domain/Reports/ReportTests.cs` (add), `Features/Moderation/HideListing/HideListingHandlerTests.cs` (add), `Features/Moderation/DismissReports/DismissReportsHandlerTests.cs` (new), `Features/Moderation/GetReportedListings/GetReportedListingsHandlerTests.cs` (add), `Features/Listings/CreateListing/CreateListingHandlerTests.cs` and `UpdateListing/UpdateListingHandlerTests.cs` (add), `Features/Admin/TrainingExamples/TrainingExamplesHandlerTests.cs` (new).

Which events create, relabel or skip an example:

| Event | Example |
|---|---|
| Hide with pending reports, no spam example yet | create `"spam"` |
| Hide with pending reports, spam example exists | relabel to `"spam"` (still one) |
| Hide without pending reports (none, or all resolved) | none |
| Dismiss with pending reports, no spam example yet | create `"not spam"` |
| Dismiss with pending reports, spam example exists | relabel to `"not spam"` (still one) |
| Hide or dismiss with `AdminId` `Guid.Empty` | none (reports still resolved) |
| Any failure of hide or dismiss (404, `Listing.AlreadyHidden`, `Report.NoPendingReports`, ...) | none, reports stay `Pending`, no commit |
| Create/update by the seller, suggestion missing, not a category name or same as chosen | none, request succeeds |
| Create/update by the seller, suggestion is another category | create, label = the chosen category |
| Update by the seller, category example exists | relabel (a failing relabel, e.g. suggestion now equal to the choice, keeps the old label) |
| Update by an Admin who is not the seller | none, an existing example is not touched |
| Create/update that fails (validation, `RejectAdd`, 404, 403) | none |

Tests to add:
- `TrainingExample`: `ForSpamDecision` (every field, `"spam"` and `"not spam"`, null description, two different `Id`s); `ForCategoryChoice` (every field, label = chosen category, suggestion in another case or with spaces); every error with exact code and message: `SuggestionInvalid` (`[Theory]` null, `""`, `"   "`, `"Books"`, `"3"`, `"Textbook,Notes"`), `SameAsSuggested`, `CreatedByEmpty`, `ListingEmpty`, and the order (`SuggestionInvalid` before `CreatedByEmpty`, `ListingEmpty` before `CreatedByEmpty`); `RelabelSpam` / `RelabelCategory`: success (new label, title, description, `CreatedBy`, `UpdatedAt`; same `Id`, `CreatedAt`, `Source`), `KindMismatch` for the other kind and for another listing, `CreatedByEmpty`, `SuggestionInvalid`, `SameAsSuggested` — every failure leaves `Label`, `CreatedBy` and `UpdatedAt` unchanged; `ParseSuggestedCategory` for every category and the non-names.
- `Report`: new reports are `Pending` with `ResolvedAt` null; `Confirm` and `Dismiss` set the resolution and `ResolvedAt` and return the same instance; confirm after dismiss, dismiss after confirm and confirm twice → `Report.AlreadyResolved`, first resolution and time kept.
- `HideListingHandler`: pending user and automatic reports → both `Confirmed` with `ResolvedAt` = `Now` (from the `FixedTimeProvider`), one `"spam"` example with every field; no reports → hidden, `Items` empty, `AddCount` 0; only resolved reports → no example, resolutions unchanged; a pending report of another listing stays `Pending`; existing `"not spam"` example → the same instance relabelled to `"spam"`, `AddCount` 0, `UpdatedAt` = `Now`; an existing category example does not count (a separate spam example is added); `AdminId` empty → no example; a failure (already hidden) → reports still `Pending`, no example, no commit.
- `DismissReportsHandler`: success → every pending report `Dismissed` with `ResolvedAt` = `Now`, one `"not spam"` example, `SaveCount` 1, returns the listing id; the listing unchanged (`Status`, `Version`, `UpdateCount` 0); only the pending reports of that listing change; existing spam example relabelled, not duplicated; `AdminId` empty → no example; 404 `Listing.NotFound` (exact message); no reports and only resolved reports → `Report.NoPendingReports`. Every failure: no example, `SaveCount` 0, reports unchanged.
- `GetReportedListingsHandler`: a listing with only resolved reports is not returned; pending and dismissed reports on one listing → `ReportCount`, `Reasons`, `FlaggedAsSpam` and `LastReportedAt` from the pending ones only; a resolved listing next to a pending one → only the pending one, `TotalCount` 1.
- `CreateListingHandler` / `UpdateListingHandler`: every row of the table above that applies, with the example's fields checked on creation; the second edit is done in the Arrange with the same handler and a `MovableTimeProvider`, so `UpdatedAt` differs from `CreatedAt`.
- `TrainingExamplesHandler`: no examples → `Count` 0 and empty lists; both kinds and labels seeded out of order → `PerLabel` equals the exact ordered list; one item → every field; a relabelled example → `LastChangedAt` = `UpdatedAt` and it comes first; `LatestCount` + 1 examples → the newest 20 (expected order built from the arranged examples); exactly 20 → all of them; same time → by `Id`. The fake is unchanged after every call.

Rules for this feature:
- No personal data in examples: only the listing text and ids; `CreatedBy` is a member id. Assert `CreatedBy` is the id from the command, and that `TrainingExample` has no `Name`/`Email`-like property (a `private static readonly string[]` with the names, CA1861).
- `TrainingExample.ListingEmpty` cannot be reached with `Listing.Create` (it always gives a new `Id`). The only allowed way is `RuntimeHelpers.GetUninitializedObject(typeof(Listing))` in one private helper of `TrainingExampleTests` (an object whose constructor never ran, `Id` = `Guid.Empty`), used only for the `ListingEmpty` tests. Nowhere else.
- The `created.IsSuccess` false branch of `SpamTrainingExample` is reached only with `AdminId` = `Guid.Empty`; test it in both handlers.
- Every error assertion checks `Type`, `Code` and `Message` (exact text from the production code). Never use real time: `ResolvedAt`, `CreatedAt` and `UpdatedAt` come from `FixedTimeProvider`/`MovableTimeProvider`.
- Then run the tests with coverage as this skill says: `TrainingExample.cs`, `Report.cs`, `HideListingHandler.cs`, `DismissReportsHandler.cs`, `GetReportedListingsHandler.cs`, `CreateListingHandler.cs`, `UpdateListingHandler.cs` and `TrainingExamplesHandler.cs` are at 100% for lines and branches, and `dotnet stryker` stays at 100%.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Unread messages (Anca)

Production code (branch feature/unread-messages, not committed yet; read it before generating):
- `Domain/Conversations/Conversation.cs`: new `BuyerLastReadNumber` and `SellerLastReadNumber` (`int`, 0 = nothing seen), the `Number` of the last message each side has seen. `Send(senderId, ...)` that succeeds also sets the sender's mark to the new message's `Number` (so `Start` leaves the buyer at 1 and the seller at 0); a failed `Send` changes no mark. `UnreadCountFor(memberId)`: the messages whose `SenderId` is not the member and whose `Number` is above the member's mark (own messages never count; a stranger is treated like the buyer side, but no handler calls it for a stranger). `MarkReadBy(memberId)`: a non-participant → `Error.Forbidden("Conversation.NotParticipant", "Only the buyer and the seller can read this conversation.")`, nothing changes; otherwise returns the unread count it had and, only when it was above 0, sets the member's mark to the highest `Number`; the other side's mark never changes.
- `Features/Conversations/MarkConversationRead/MarkConversationReadHandler.cs`: `MarkConversationReadCommand(MemberId, ConversationId) : ICommand<int>`, constructor `(IConversationRepository, IUnitOfWork)`. Missing → `Error.NotFound("Conversation.NotFound", "Conversation '<id>' was not found.")`; not a participant → the `NotParticipant` error above; both without commit. Success → the number of messages that were unread; `CommitAsync` once when it is above 0, not at all when it is 0.
- `Features/Conversations/GetUnreadMessages/GetUnreadMessagesHandler.cs`: `GetUnreadMessagesQuery(MemberId)`, constructor `(IConversationRepository)`. `GetUnreadMessagesResponse(UnreadMessages, UnreadConversations)`: the sum of `UnreadCountFor` over the member's conversations, and how many have it above 0. No conversations → `(0, 0)`. Conversations of other members do not count.
- `GetMyConversationsHandler`: `MyConversationItem` has a new last field `UnreadCount` (= `UnreadCountFor` of the reader). `GetConversationHandler`: `GetConversationResponse` has a new last field `UnreadCount` for the reader; reading does NOT mark anything (no commit, the mark stays).

Files: `Domain/Conversations/ConversationReadTests.cs` (new), `Features/Conversations/MarkConversationRead/MarkConversationReadHandlerTests.cs` (new), `Features/Conversations/GetUnreadMessages/GetUnreadMessagesHandlerTests.cs` (new). Existing `GetConversationHandlerTests.cs` and `GetMyConversationsHandlerTests.cs`: every `GetConversationResponse`/`MyConversationItem` built by hand gets the new field (its real value in that test), keep every assertion; add the tests below. Reuse `FakeConversationRepository` and `FakeUnitOfWork`; no new fake.

Tests to add:
- `Conversation`: after `Start` the buyer mark is 1, the seller 0, `UnreadCountFor(seller)` 1, `UnreadCountFor(buyer)` 0; after the seller answers, seller mark 2 and 0 unread, buyer 1 unread; three buyer messages in a row → seller 3 unread; `MarkReadBy(seller)` returns 3, seller mark = last `Number`, buyer mark unchanged, then 0 unread; a second `MarkReadBy` returns 0 and changes nothing; a stranger → `NotParticipant` (type, code, message), both marks unchanged; a failed `Send` (empty text, too long, stranger) leaves the marks; a new message after `MarkReadBy` makes 1 unread again.
- `MarkConversationReadHandler`: unread → returns the count, the seeded conversation is marked, one commit; nothing unread → 0, zero commits; not found and stranger → the errors, zero commits, marks unchanged.
- `GetUnreadMessagesHandler`: none → (0, 0); two conversations with 2 and 1 unread and one fully read → (3, 2); a conversation of two other members does not count; the member's own messages do not count, as buyer and as seller.
- `GetMyConversationsHandler` / `GetConversationHandler`: `UnreadCount` for the seller and for the buyer of the same conversation; `GetConversation` leaves the marks unchanged and does not commit (no `IUnitOfWork` in its constructor: check that the mark is the same before and after).

Rules for this feature:
- Fixed ids and a fixed `DateTimeOffset`; build conversations only through `Conversation.Start` and `Send`.
- Then run the tests with coverage as this skill says: `Conversation.cs`, `MarkConversationReadHandler.cs`, `GetUnreadMessagesHandler.cs`, `GetMyConversationsHandler.cs`, `GetConversationHandler.cs` are at 100% for lines and branches.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Photo processing (Anca)

Production code (branch feature/photo-processing, not committed yet; read it before generating): `Domain/Photos/Photo.cs`, `Domain/Photos/ProcessedPhoto.cs`, `Common/Images/IPhotoProcessor.cs`, `Common/Storage/IPhotoStorage.cs`, `Infrastructure/Images/SkiaPhotoProcessor.cs`, `Infrastructure/Storage/LocalPhotoStorage.cs`, `Features/Photos/` (`UploadPhoto`, `DeletePhoto`, `GetPhotoFile`, `GenerateListingImage`, `PhotoResponse.cs`), `Features/Listings/DeleteListing/DeleteListingHandler.cs`.
- `Photo.MaxSizeBytes` is now 10 MB (`10 * 1024 * 1024` = 10 485 760), for uploads and generated images; the `Photo.TooLarge` message is `"A photo must be at most 10 MB."`.
- The old `Photo.Create(uploaderId, listing, existingCount, content, createdAt, position)` is gone. `Photo.CheckUpload(uploaderId, listing, existingCount, content)` returns `Error?` in this order: not the seller → `Forbidden` `Photo.NotSeller`; `existingCount >= 5` → `Photo.LimitReached`; empty → `Photo.Empty`; over 10 MB → `Photo.TooLarge`; not JPEG/PNG/WebP by the first bytes → `Photo.InvalidFormat`; otherwise null. `Photo.Create(listing, ProcessedPhoto processed, createdAt, position = 0)` cannot fail: new `Id`, `FileName` `<id>.webp`, `ThumbnailFileName` `<id>.thumb.webp`, `ContentType` `image/webp`, `SizeBytes` = `processed.Image.Length`, `IsGenerated` false. `CreateGenerated` is unchanged and leaves `ThumbnailFileName` null.
- `IPhotoProcessor.Process(byte[]) : Result<ProcessedPhoto>`; `ProcessedPhoto(byte[] Image, byte[] Thumbnail)`.
- `IPhotoStorage` is async now: `SaveAsync(listingId, fileName, content, contentType, ct)`, `Task<Stream?> OpenReadAsync(listingId, fileName, ct)`, `DeleteAsync(listingId, fileName, ct)`, `DeleteListingAsync(listingId, ct)`.
- `UploadPhotoHandler` constructor `(IListingRepository, IPhotoRepository, IPhotoProcessor, IPhotoStorage, IUnitOfWork, TimeProvider)`. Order: listing missing → `Listing.NotFound`; `CheckUpload` error (the generated photos do not count in `existingCount`) → that error; `Process` failure → that error; then `Photo.Create` at the position after the highest position of the real photos (0 when none), then two saves: the image as `FileName` and the thumbnail as `ThumbnailFileName`, both with content type `image/webp` and the processed bytes (never the uploaded bytes); a save that throws (anything but `OperationCanceledException`) → `Validation` `Photo.StorageFailed` and no commit; then the generated photos are removed from the repository, the photo is added, one commit, and the generated files are deleted. The processor is not called when an earlier check fails; nothing is saved when the processor fails.
- `DeletePhotoHandler`: after the commit deletes `FileName` and, when not null, `ThumbnailFileName`. `DeleteListingHandler`: `DeleteListingAsync` after the commit. `GenerateListingImageHandler`: `SaveAsync` with the photo's `ContentType`.
- `GetPhotoFileQuery(PhotoId, Thumbnail = false)`. `GetPhotoFileHandler`: `Thumbnail` true → opens `ThumbnailFileName`, or `FileName` when it is null; false → `FileName`. A missing row or a missing file → `NotFound` `Photo.NotFound`. The content type is always the photo's `ContentType`.
- `PhotoResponse` has a new field `ThumbnailUrl` right after `Url`: `/api/v1/photos/{id}/thumbnail` when `ThumbnailFileName` is set, otherwise the same as `Url`.
- `SkiaPhotoProcessor` (SkiaSharp 3.119.4): `SKCodec.Create` null → `Photo.InvalidFormat` (message `"Only JPEG, PNG and WebP images are allowed."`); width × height above `MaxPixels` (40 000 000) → `Validation` `Photo.TooManyPixels` (`"A photo can have at most 40 megapixels."`), checked from the header before decoding; pixels that cannot be read → `Photo.InvalidFormat`. Otherwise the image is turned upright by its EXIF orientation and made at most `MaxImageSide` (1600) on its longer side, and the thumbnail at most `MaxThumbnailSide` (400). Neither is ever enlarged, each side is at least 1 pixel, and both are WebP (quality 80 and 75) with no EXIF. `internal static SKMatrix OriginMatrix(origin, w, h)` maps the stored pixels to the upright picture.

Files: `Domain/Photos/PhotoTests.cs` (rewrite the tests of the old `Create` for `CheckUpload` and the new `Create`; keep the `CreateGenerated`, `CheckCanGenerate` and `MoveTo` tests), `Infrastructure/Images/SkiaPhotoProcessorTests.cs` (new), and the existing handler tests `UploadPhotoHandlerTests`, `DeletePhotoHandlerTests`, `GetPhotoFileHandlerTests`, `GetListingPhotosHandlerTests`, `ReorderPhotosHandlerTests`, `GenerateListingImageHandlerTests`, `DeleteListingHandlerTests`. In those, change only what no longer compiles (photos built with the new factory, the async storage, the new field). Keep every assertion that is still true; change only the ones the new behaviour changes on purpose (e.g. `image/png` → `image/webp`).

Fakes:
- `Fakes/FakePhotoStorage.cs`: the new async interface; keep `Files`, `DeletedListings` and `ThrowOnSave`; add `ContentTypes` (`Dictionary<(Guid ListingId, string FileName), string>`) filled by `SaveAsync`.
- New `Fakes/FakePhotoProcessor.cs` implementing `IPhotoProcessor`: `Result` (default success with `Image` `[1, 2, 3, 4]` and `Thumbnail` `[9, 9]`), `CallCount`, `LastContent`.

The test images for `SkiaPhotoProcessorTests` are made in the test with SkiaSharp (it comes with the API project): a bitmap filled with one colour, with a different colour in one corner, encoded as JPEG/PNG/WebP. To give a JPEG an EXIF block, insert an APP1 segment right after its first two bytes (`FF D8`), byte for byte:
- `FF E1`, then the length `00 3A` (58, big-endian, counts itself), then `"Exif\0\0"`;
- the TIFF header, little-endian: `"II"`, `2A 00`, `08 00 00 00`;
- IFD0 with 2 entries (`02 00`): Model `10 01`, type ASCII `02 00`, count `0C 00 00 00`, offset `26 00 00 00`; Orientation `12 01`, type SHORT `03 00`, count `01 00 00 00`, value `NN 00 00 00`;
- the next IFD `00 00 00 00`, then `"Pixel 9 Pro\0"` (12 bytes).

Put this in one small helper in the test file.

Tests to add:
- `Photo`: every `CheckUpload` error (type, code, message) and their order (a stranger with 5 photos → `NotSeller`; the seller with 5 and an empty file → `LimitReached`), exactly 10 485 760 bytes → null, one more → `TooLarge`, a GIF start → `InvalidFormat`, JPEG/PNG/WebP starts → null. `Create`: every field above, the position passed and the default 0, two calls → different ids.
- `PhotoResponse.From`: `ThumbnailUrl` for a processed photo and for a generated one (the same as `Url`).
- `SkiaPhotoProcessor`, sizes and formats:
  - a 4000×3000 JPEG → image 1600×1200, thumbnail 400×300, both decode as WebP (`SKCodec.EncodedFormat` `Webp`);
  - a 3000×4000 PNG → 1200×1600 and 300×400;
  - a 300×200 PNG → 300×200 for both (not enlarged);
  - a 3000×2 PNG → thumbnail 400×1;
  - a WebP input works too.
- `SkiaPhotoProcessor`, orientation: a `[Theory]` over the 8 orientations, using the EXIF helper on a 40×20 JPEG with a red top-left corner. Orientations 1, 2, 3, 4 give 40×20; 5, 6, 7, 8 give 20×40. The red corner ends where that orientation puts it: 1 top-left, 2 top-right, 3 bottom-right, 4 bottom-left, 5 top-left, 6 top-right, 7 bottom-right, 8 bottom-left (check the pixel colour, with a tolerance). The output bytes contain neither `"Exif"` nor `"Pixel 9 Pro"`.
- `SkiaPhotoProcessor`, errors:
  - `FF D8 FF` + garbage → `Photo.InvalidFormat`;
  - an 8000×5001 `Gray8` PNG → `Photo.TooManyPixels` (type, code, message);
  - an image whose pixels cannot be decoded → `Photo.InvalidFormat`: a small PNG with the first two bytes of its IDAT data (the zlib header) flipped gives `ErrorInInput` every time. A JPEG with corrupt scan data does not work for this: libjpeg still returns `Success`.
- `OriginMatrix`: for the 8 values, it maps the corner points as described (direct checks with `MapPoint`).
- `UploadPhotoHandler`:
  - Success: the processor got the uploaded bytes once; two files were saved with the processed bytes and `image/webp`; the row has `ThumbnailFileName` and `SizeBytes` 4; the response has `ThumbnailUrl`; one commit. With a generated photo present, it is removed (row and file) and the new photo is at position 0.
  - Listing not found, and each `CheckUpload` error: processor `CallCount` 0, nothing saved, no commit.
  - Processor failure (`Photo.InvalidFormat`, `Photo.TooManyPixels`) → that error, nothing saved, no commit.
  - `ThrowOnSave` → `Photo.StorageFailed`, no row, no commit; `OperationCanceledException` is not caught.
- `GetPhotoFileHandler`: thumbnail requested and the photo has one → its bytes; requested but the photo has none (generated) → the image; not requested → the image; thumbnail file missing → `Photo.NotFound`; unknown id → `Photo.NotFound`.
- `DeletePhotoHandler`: a processed photo → both files gone; a generated one → its file gone and nothing else touched. `DeleteListingHandler`: `DeletedListings` has the id after a success, not after a failure.

Rules for this feature:
- Fixed ids and a fixed `DateTimeOffset`; never write files to disk in the unit tests.
- Then run the tests with coverage as this skill says: `Photo.cs` and every photo handler at 100% for lines and branches. Also run coverlet once with `SkiaPhotoProcessor.cs` included and report its line and branch coverage (it is in Infrastructure, so it is not in the normal report).
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Member reports and suspension (Carina)

Production code (written by hand, read it before generating; commits 24cf533 and 6f8ea95):
- `Domain/Members/Member.cs`: `SuspendedAt`, `SuspendedUntil` (null = permanent), `SuspensionReason`, `SuspendedById`; `IsSuspended(now)` is true when `SuspendedAt` is set and (`SuspendedUntil` is null or `now < SuspendedUntil`), so a temporary suspension ends by itself at `SuspendedUntil` (at that exact moment the member is no longer suspended). `Suspend(adminId, reason, until, now)` checks, in this order: `adminId == Id` → Forbidden `Suspension.Self`; an Admin → Forbidden `Member.CannotSuspendAdmin`; `IsSuspended(now)` → Conflict `Member.AlreadySuspended`; reason null, empty or blank → `Suspension.ReasonEmpty`; longer than `MaxSuspensionReasonLength` (500) after trim → `Suspension.ReasonTooLong`; `until <= now` → `Suspension.UntilInPast`; `until > now + MaxSuspensionLength` (365 days) → `Suspension.TooLong`. Success stores the four fields (reason trimmed) and returns the same instance; a failure changes nothing. `LiftSuspension(now)`: not suspended at `now` (never, or a temporary one already over) → Conflict `Member.NotSuspended`; otherwise the four fields become null. `AccountSuspendedError()`: Forbidden `Auth.AccountSuspended` (`Member.AccountSuspendedCode`), message `This account is suspended until yyyy-MM-dd HH:mm UTC.` (invariant culture, in UTC) or `This account is suspended permanently.`.
- `Domain/Members/IMemberRepository.cs`: `GetSuspendedIdsAsync(now)`; `MemberRepositoryExtensions.IsSuspendedAsync(members, memberId, now)` is built on it.
- `Domain/Reports/MemberReport.cs`: `Create(reporterId, reportedMemberId, reason, conversation, createdAt)` checks, in this order: `Guid.Empty` reporter → `MemberReport.ReporterEmpty`; reporter = reported → `MemberReport.Self`; reason null, empty or blank → `MemberReport.ReasonEmpty`; longer than `Report.MaxReasonLength` (500) after trim → `MemberReport.ReasonTooLong`; a conversation that is not between the two (`IsParticipant` of both) → `MemberReport.ConversationInvalid` (`ConversationInvalidError()`). Success: new `Id`, the trimmed reason, `ConversationId` = the conversation's id or null, `Resolution` `Pending`, `ResolvedAt` and `ResolvedById` null. `Confirm(adminId, at)` / `Dismiss(adminId, at)` work once; a second resolution → `Report.AlreadyResolved` and the first one is kept. `IMemberReportRepository`: `Add`, `HasPendingAsync(reporter, reported)`, `GetAllPendingAsync`, `GetPendingByMemberAsync(reported)`.
- `Domain/Offers/Offer.cs`: `CloseBecauseMemberSuspended(now)`: `Pending` → `Rejected`, `RespondedAt` = now, returns true; any other status → false, unchanged. `IOfferRepository.GetPendingForMemberAsync(memberId)`: the `Pending` offers where the member is the buyer or the seller.
- `Common/Auth/ISuspensionCheck.cs`: `IsSuspendedAsync(memberId)`, `Invalidate()`. `Common/Events/ILiveEvents.cs`: new `Disconnect(memberId)`.
- `Features/Moderation/ReportMember/ReportMemberHandler.cs`, in this order: the reported member missing → NotFound `Member.NotFound` (message with the reported id); the reporter missing → `Member.NotFound` (message with the reporter id); an unknown `ConversationId` → `MemberReport.ConversationInvalid` (the same answer as for someone else's conversation); the errors of `MemberReport.Create`; `HasPendingAsync` true → Conflict `MemberReport.AlreadyExists`; then `Add`, one commit, `ReportMemberResponse(Id, ReportedMemberId, CreatedAt)`.
- `Features/Moderation/GetReportedMembers/GetReportedMembersHandler.cs`: query handler (no unit of work) with `IMemberReportRepository`, `IMemberRepository`, `IListingRepository`, `TimeProvider`. `Page` < 1 → `Moderation.InvalidPage`; `PageSize` < 1 or > 100 → `Moderation.InvalidPageSize`. One item per reported member that exists, from the pending reports only: `MemberId`, `Name`, `Email`, `ReportCount`, `LastReportedAt` (newest), `HiddenListingsCount` (their `Hidden` listings), `IsSuspended` (at `now`), `SuspendedUntil` (only while suspended, otherwise null), `Reports` newest first (then `Id`). Order: `ReportCount` descending, `LastReportedAt` descending, `MemberId`. After them (fix a306993) come the members suspended at `now` who have **no** pending report, with `ReportCount` 0, `Reports` empty and `LastReportedAt` null (so an Admin can still lift the suspension), the most recently suspended first (`SuspendedAt` descending), then `MemberId`; a member whose temporary suspension is over and who has no pending report is not listed, and a suspended member with pending reports appears once, in the first group. Then paged over both groups: `Count`, `TotalCount` (both groups), `Page`, `PageSize`.
- `Features/Moderation/DismissMemberReports/DismissMemberReportsHandler.cs`: `Member.NotFound`; no pending report → Validation `Report.NoPendingReports` ("The member has no pending reports."); otherwise every pending report `Dismiss(AdminId, now)`, one commit, returns the member id; the member is not changed.
- `Features/Moderation/SuspendMember/SuspendMemberHandler.cs`: `Member.NotFound`; the errors of `Suspend`; then, in one commit: the pending reports `Confirm`; every active refresh token `Revoke(now)` and `Update`; for every listing with an `Active` reservation where the member is the seller or the buyer: `CancelReservation`, `listings.Update` and a `ReservationCancelled` notification to the other side (`Your reservation for {title} was cancelled: the seller is no longer available` to the buyer, `The reservation of {title} was cancelled: the buyer is no longer available` to the seller); every offer of `GetPendingForMemberAsync` that `CloseBecauseMemberSuspended` closes gives an `OfferRejected` notification to the other side (`The offer of {amount} lei for {title} was closed: the other member is no longer available`, the amount as `0.##`). `members.Update` once. After the commit: `ISuspensionCheck.Invalidate()`, `ILiveEvents.Disconnect(member.Id)`, then the email (`SuspensionEmails`); an email that throws (anything but `OperationCanceledException`) is only logged as `Warning` `Suspension email for member {id} could not be sent.`. Listings and conversations are not changed otherwise.
- `Features/Moderation/LiftSuspension/LiftSuspensionHandler.cs`: `Member.NotFound`; `Member.NotSuspended`; then `Update`, one commit, `Invalidate()`, the email with the link `{FrontendOptions.BaseUrl without the last '/'}/my/listings`; a failing email is logged as `Warning` `Suspension lifted email for member {id} could not be sent.`.
- `Features/Moderation/SuspensionEmails.cs` (`internal`): `SuspendedSubject`, `LiftedSubject`; each body is the Romanian text, a blank line, `----------`, a blank line, the English text and a final new line, built with `Environment.NewLine`; `SuspendedBody(member, reason)` gets the trimmed reason from the handler (never null) and a temporary suspension shows `SuspendedUntil` in `RomaniaZone` (`Europe/Bucharest`) as `dd.MM.yyyy HH:mm`; the `internal` overload `SuspendedBody(member, reason, zone)` with `zone` null shows it in UTC with ` UTC` after it (the server without time zone data).
- `LoginHandler`: after the correct password, a suspended member → `AccountSuspendedError()` (Forbidden), no access token, no refresh token, no commit; a wrong password of a suspended member is still `Auth.InvalidCredentials`. `RefreshHandler`: a suspended member with an active token → the token is revoked (`Update`, one commit), no new token, `Auth.AccountSuspended`.
- `SendMessageHandler` (new `IMemberRepository` after `IMemberBlockRepository`): when the sender is a participant and the other participant is suspended → Conflict `Conversation.MemberSuspended` ("This member is not available at the moment."), nothing sent, no commit, the spam detector is not called; a stranger still gets `Conversation.NotParticipant`.
- The listings of a seller suspended at `now`: `GetListingsHandler`, `GetSimilarListingsHandler` (a target of a suspended seller → `Listing.NotFound`; never a candidate) and `GetMyFavoritesHandler` (left out, not counted) leave them out; `ExpireListingsHandler` expires them with the notification but sends no email; `GetListingByIdHandler` and `GetListingPhotosHandler` → `Listing.NotFound` except for an Admin; `GetPublicProfileHandler` → `Member.NotFound` except with `IsAdmin: true`; `AddFavoriteHandler`, `ReserveListingHandler`, `MakeOfferHandler`, `StartConversationHandler`, `ReportListingHandler` → `Listing.NotFound` (before the member check); `AcceptOfferHandler` and `CounterOfferHandler` → `Listing.NotFound` with the listing id; `RecordViewHandler` → `false`, nothing added.

Fakes (hand-written, in `Fakes/`):
- `FakeMemberRepository.GetSuspendedIdsAsync(now)`: the ids of the `Items` with `IsSuspended(now)`, like `EfMemberRepository`.
- `FakeOfferRepository.GetPendingForMemberAsync`: filters on the **stored** status, like the other `Pending` queries; buyer or seller.
- New `FakeMemberReportRepository : IMemberReportRepository`: `Items` (`List<MemberReport>`), `Add`, the three reads over `Items` (only `IsPending`, snapshots).
- New `FakeSuspensionCheck : ISuspensionCheck`: `SuspendedIds` (a set the test fills) and `InvalidateCount`.
- New `FakeLiveEvents : ILiveEvents`: records the `Disconnected` member ids and the published events; `SubscribeAsync` yields nothing.
- `FakeEmailSender`: a public `Exception? ThrowOnSend`; when set, `SendAsync` throws it and records nothing.
- A suspended member is built through the domain: `member.Suspend(AdminId, "reason", until, now)` with the test's fixed time, then stored in `FakeMemberRepository.Items`. A temporary suspension that is over is `Suspend(..., until: Now.AddHours(1), Now)` with the handler's clock at `Now.AddHours(1)` or later.

Update the existing tests (keep every test and assertion): only the new constructor arguments (`new FakeMemberRepository()`, `new FixedTimeProvider(Now)`) in the tests of `GetListings`, `GetSimilarListings`, `GetListingById`, `GetListingPhotos`, `GetPublicProfile`, `GetMyFavorites`, `RecordView` and `SendMessage`.

Files: `Domain/Members/MemberSuspensionTests.cs`, `Domain/Reports/MemberReportTests.cs`, `Domain/Offers/OfferSuspendedTests.cs`, `Features/Moderation/<Slice>/<Slice>HandlerTests.cs` (five slices), `Features/Moderation/SuspensionEmailsTests.cs`, and one `<Handler>SuspendedTests.cs` next to the tests of every changed handler (like the `*BlockedTests.cs` files).

Tests to add:
- `Member`: temporary and permanent `Suspend` (every field, trimmed reason, same instance); every error with exact type, code and message, and the order (self before admin, admin before already suspended, already suspended before the reason, the reason before `until`); `until` exactly `now + 365 days` → success, one second more → `Suspension.TooLong`; `until == now` → `Suspension.UntilInPast`; a reason of 500 → success, 501 → `Suspension.ReasonTooLong`, 500 with spaces around → success; `IsSuspended` one second before `SuspendedUntil` true, at it false, permanent always true, never suspended false; a temporary suspension that is over can be suspended again; `LiftSuspension` clears the four fields; `Member.NotSuspended` for a member never suspended and for an ended suspension; `AccountSuspendedError` in both forms (an `until` with a non-zero offset is shown in UTC).
- `MemberReport`: `Create` with and without a conversation (every field), each error and the order, the 500/501 boundary, a conversation of the reporter with a third member and one of two other members → `ConversationInvalid`; `Confirm`, `Dismiss`, a second resolution → `Report.AlreadyResolved`, the first one kept.
- `Offer.CloseBecauseMemberSuspended`: `Pending` → true; `[Theory]` over the other statuses → false, unchanged.
- Each new handler: success, every error in its order, nothing saved on failure (commit count, repository items, notifications, emails, `InvalidateCount`, `Disconnected`).
- `SuspendMember`: every effect above, on both sides (seller and buyer), with the exact notification texts (one offer of `99.50m` → `99.5`); a reservation between two other members, a cancelled reservation and an offer already closed in memory but still `Pending` in the store are untouched or give no notification; tokens of another member are untouched; the email (`To`, subject, full body); `FakeLogger` `Warning` when it throws and no log on success; nothing is called on failure.
- `SuspensionEmails`: the full bodies, temporary (a winter and a summer date: +2 and +3 hours in Bucharest) and permanent; the Romanian text before the separator and the English one after it; no token, no reporter, no report text; the lifted body with the link.
- Every listing filter above: the suspended seller is left out or gets the error with the exact message; the same request works after the suspension ended (clock past `SuspendedUntil`) and for another seller; the Admin exceptions.

Rules for this feature:
- Every error assertion checks `Type`, `Code` and `Message` (exact text from the production code; build the length messages from `Member.MaxSuspensionReasonLength`, `Report.MaxReasonLength` and `Member.MaxSuspensionLength`).
- Never use real time: suspension dates, `ResolvedAt` and `RespondedAt` come from the fixed `Now` and the `FixedTimeProvider`/`MovableTimeProvider` of the handler.
- The expected email texts are literals in the test (Romanian with `\u` escapes for `ă`, `â`, `î`, `ș`, `ț`), never built with `SuspensionEmails`.
- `SuspendMemberHandler` takes the title of a closed offer from the loaded listings with a `string.Empty` fallback: one test seeds a `Pending` offer whose listing is **not** in `FakeListingRepository` and asserts the exact message with the empty title (`"The offer of 120 lei for  was closed: ..."`), otherwise the String mutant of the fallback survives.
- Then run the tests with coverage as this skill says: every new or changed file in `Domain/` and every changed handler at 100% lines and branches, and `dotnet stryker` stays at 100%. A branch that no input can reach is reported, never forced. `SuspensionEmails.cs` is outside the report but stays at 100% lines and branches: the UTC fallback is tested with `SuspendedBody(member, reason, null)` (an end with a non-zero offset is shown in UTC), and a custom `TimeZoneInfo` shows the zone is the one passed in; never change the machine's time zone in a test.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Pickup points on the map (Sara)

Production code (branch feature/pickup-points, not committed yet; read it before generating):
- `Domain/PickupPoints/PickupPointKind.cs`: `enum PickupPointKind { Dorm, Faculty, Library, Other }`.
- `Domain/PickupPoints/PickupPoint.cs`: an admin-managed public place on campus. `Create(name, kind, latitude, longitude, createdAt, isActive = true)` and `Update(name, kind, latitude, longitude, isActive)` share a private `Validate` in this exact order: undefined `kind` → `PickupPoint.KindInvalid` ("Unknown pickup point kind."); name null, empty or blank → `PickupPoint.NameEmpty` ("Name must not be empty."); longer than `MaxNameLength` (100) after trim → `PickupPoint.NameTooLong` ("Name must have at most 100 characters."); `latitude` `NaN`, infinity, `< -90` or `> 90` → `PickupPoint.LatitudeInvalid` ("Latitude must be between -90 and 90."); `longitude` `NaN`, infinity, `< -180` or `> 180` → `PickupPoint.LongitudeInvalid` ("Longitude must be between -180 and 180."). All failures are `Validation`. Success: `Create` returns a new `Id`, the trimmed `Name`, the `Kind`, the coordinates, `IsActive` (default `true`), `CreatedAt` = the argument; `Update` writes the five fields on the same instance and returns it. A failed `Update` changes nothing. `CheckAcceptsListings()` returns `null` when active, otherwise `Validation` `PickupPoint.Inactive` with the message `"The pickup point '{Name}' is not active, a listing cannot be put in it."`. `NotFound(id)` is `NotFound` `PickupPoint.NotFound` with message `"Pickup point '{id}' was not found."`.
- `Domain/PickupPoints/IPickupPointRepository.cs`: `GetAllAsync(activeOnly)` (snapshot ordered by `Name`), `GetByIdAsync(id)` (null when missing), `AddAsync(point)` (false = duplicate `Id`), `Update(point)`.
- `Domain/Listings/Listing.cs`: new optional `PickupPointId` (`Guid?`). `Listing.Create(... , pickupPointId = null)` sets it; `Listing.UpdateDetails(... , pickupPointId = null)` writes it on every call (so sending `null` clears the location). A `Sold` listing refuses `UpdateDetails` first with `Listing.Sold`, before the pickup point is touched.
- `Features/PickupPoints/GetPickupPoints/`: `GetPickupPointsQuery(IncludeInactive)` (query handler, no unit of work). The handler calls `GetAllAsync(activeOnly: !IncludeInactive)` and maps each point to `GetPickupPointsItem(Id, Name, Kind, Latitude, Longitude, IsActive)`; `Count` = the number of items. Never fails.
- `Features/PickupPoints/CreatePickupPoint/`: `CreatePickupPointCommand(Name, Kind, Latitude, Longitude, IsActive)`. Order: `Kind` null → `Validation` `PickupPoint.KindRequired` ("Kind is required."); the errors of `PickupPoint.Create` (name, coordinates); then `AddAsync` returning false → `Conflict` `PickupPoint.Duplicate` with message `$"A pickup point with id '{point.Id}' already exists."`; then one `CommitAsync`. Returns `CreatePickupPointResponse` built with every field.
- `Features/PickupPoints/UpdatePickupPoint/`: `UpdatePickupPointCommand(Id, Name, Kind, Latitude, Longitude, IsActive)`. Order: `Kind` null → `Validation` `PickupPoint.KindRequired`; `IsActive` null → `Validation` `PickupPoint.IsActiveRequired` ("isActive is required."); unknown id → `NotFound` `PickupPoint.NotFound`; then the `Update` errors; then `repository.Update` and one `CommitAsync`, and it returns the id.
- `Features/Listings/CreateListing/CreateListingHandler.cs`: new constructor parameter `IPickupPointRepository`, between `ICategoryRepository` and `ITrainingExampleRepository`. After the category check, when `PickupPointId` is not null: unknown id → `PickupPoint.NotFound`; the point `CheckAcceptsListings()` is `Inactive` → that error. The point id is passed through to `Listing.Create`. No validation when `PickupPointId` is null (the point is optional).
- `Features/Listings/UpdateListing/UpdateListingHandler.cs`: new constructor parameter `IPickupPointRepository`, between `ICategoryRepository` and `ITrainingExampleRepository`. After the category check and only when `PickupPointId` is not null and `PickupPointId != listing.PickupPointId` (same rule as the category: keeping the existing one, even inactive, is allowed): unknown id → `PickupPoint.NotFound`; inactive → `PickupPoint.Inactive`. The id is passed through to `listing.UpdateDetails`, so sending `null` clears the location on the listing without any lookup.
- `Features/Listings/GetListings/GetListingsQuery.cs`: new optional `PickupPointId` (`Guid?`, last parameter). The handler keeps only the listings with that `PickupPointId` when it is set; the "closest" sort stays on the client (no coordinates reach the server).
- `Features/Listings/GetListings/GetListingsResponse.cs`: `GetListingsItem` has a new `PickupPointId` (`Guid?`) right before `Match`.
- `Features/Listings/GetListingById/GetListingByIdResponse.cs`: new last field `PickupPointId` (`Guid?`).

New fake `Fakes/FakePickupPointRepository.cs` (hand-written, no business logic):
- `Items`: `Dictionary<Guid, PickupPoint>` by `Id`; starts empty.
- `UpdateCount`: incremented in `Update`.
- `Seed(name = "Library", kind = PickupPointKind.Library, latitude = 45.75, longitude = 21.23, isActive = true)`: builds a point with `PickupPoint.Create` (fixed `CreatedAt` = 2026-01-01 UTC), stores it in `Items`, returns its `Id` so tests can reference it.
- `GetAllAsync(activeOnly, ct)`: `activeOnly` true → filter on `IsActive` true; a snapshot ordered by `Name`.
- `GetByIdAsync(id, ct)`: null when missing.
- `AddAsync(point, ct)`: false when `Items.ContainsKey(point.Id)`, otherwise stores and returns true.
- `Update(point)`: stores by `Id` and increments `UpdateCount`.

Update the existing tests (keep every test and assertion): `CreateListingHandlerTests` and `UpdateListingHandlerTests` only get the new `new FakePickupPointRepository()` argument in every `new ...Handler(...)` call (between the category fake and the training-examples fake); `GetListingByIdTests` (integration) sends `null` as the new last field of `GetListingByIdResponse`; any `GetListingsItem` built by hand in another test gets the new `PickupPointId` field (`null` for listings that have none).

Files (new): `Domain/PickupPoints/PickupPointTests.cs`, `Features/PickupPoints/CreatePickupPoint/CreatePickupPointHandlerTests.cs`, `Features/PickupPoints/UpdatePickupPoint/UpdatePickupPointHandlerTests.cs`, `Features/PickupPoints/GetPickupPoints/GetPickupPointsHandlerTests.cs`; add tests in `CreateListingHandlerTests` and `UpdateListingHandlerTests` for the pickup-point branches.

Arrange: fixed `Now` (`new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero)`), fixed named ids (`SellerId`, `OtherMemberId`). Build a pickup point through the domain (`PickupPoint.Create(...).Value`) or through `FakePickupPointRepository.Seed(...)`. Build a listing through `Listing.Create(SellerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now)`.

Tests to add:
- `PickupPoint`:
  - `Create` valid (`"  Biblioteca Centrală  "`, `Library`, `45.75`, `21.23`) → success with every field: new non-empty `Id`, name trimmed, kind, coordinates, `IsActive` true, `CreatedAt` = `Now`.
  - `Create` with `isActive: false` → `IsActive` false; the other fields unchanged.
  - `Create` with name 100 characters → success, exactly 101 → `NameTooLong` (exact message); 100 characters with spaces around → success (checked after trim); `[Theory]` `null`, `""`, `"   "` → `NameEmpty`.
  - `Create` with `kind = (PickupPointKind)99` → `KindInvalid`.
  - `[Theory]` latitude `-90.1`, `90.1`, `double.NaN`, `double.PositiveInfinity`, `double.NegativeInfinity` → `LatitudeInvalid`; `[Theory]` latitude `-90`, `90`, `0` → success.
  - `[Theory]` longitude `-180.1`, `180.1`, `double.NaN`, `double.PositiveInfinity`, `double.NegativeInfinity` → `LongitudeInvalid`; `[Theory]` longitude `-180`, `180`, `0` → success.
  - Order: `kind = (PickupPointKind)99` **and** empty name → `KindInvalid`; valid kind and empty name with invalid latitude → `NameEmpty`; valid kind and name with invalid latitude and invalid longitude → `LatitudeInvalid`.
  - `Update` success → `Name` trimmed, kind, coordinates, `IsActive` all changed, returns the same instance (`BeSameAs`); `CreatedAt` unchanged.
  - `Update` with invalid latitude → `LatitudeInvalid`, name, kind, coordinates and `IsActive` unchanged.
  - `Update` with empty name → `NameEmpty`, same fields unchanged.
  - `CheckAcceptsListings`: active → `null`; inactive → `PickupPoint.Inactive` with the exact message built from `Name`.
  - `NotFound(id)` → type, code, message built from the id.
  - Two `Create` calls → different `Id`s.

- `CreatePickupPointHandler`:
  - Success → the response has the right `Name` (trimmed), `Kind`, coordinates, `IsActive`; the repository has exactly one point with that `Id`; `SaveCount` 1.
  - `Kind` null → `PickupPoint.KindRequired` (exact message); nothing stored; `SaveCount` 0.
  - Invalid name (`"  "`) → `PickupPoint.NameEmpty`; nothing stored; `SaveCount` 0.
  - Name too long → `PickupPoint.NameTooLong`; `SaveCount` 0.
  - Invalid latitude (`91.0`) → `PickupPoint.LatitudeInvalid`; nothing stored; `SaveCount` 0.
  - Invalid longitude (`-181.0`) → `PickupPoint.LongitudeInvalid`; nothing stored.
  - `IsActive` false in the command → the point is stored as inactive.
  - Order: `Kind` null and empty name → `PickupPoint.KindRequired` (kind first).

- `UpdatePickupPointHandler`:
  - Success → the stored point has the new name (trimmed), kind, coordinates, `IsActive`; returns the id; `UpdateCount` 1; `SaveCount` 1.
  - `Kind` null → `PickupPoint.KindRequired`; the point unchanged; `UpdateCount` 0, `SaveCount` 0.
  - `IsActive` null → `PickupPoint.IsActiveRequired`; unchanged; `UpdateCount` 0, `SaveCount` 0.
  - Unknown id → `PickupPoint.NotFound` with the exact message built from the id; `UpdateCount` 0; `SaveCount` 0.
  - Invalid coordinates on an existing point → the domain error with the exact message; name, kind and coordinates unchanged (seed with `"Keep"`, check the stored name is `"Keep"`); `UpdateCount` 0; `SaveCount` 0.
  - Order: `Kind` null on an unknown id → `PickupPoint.KindRequired` (kind first, before the lookup); `IsActive` null on an unknown id → `PickupPoint.IsActiveRequired` (before the lookup).

- `GetPickupPointsHandler`:
  - `IncludeInactive: false` with one active and one inactive point → only the active one; `Count` 1.
  - `IncludeInactive: true` with three points (two active, one inactive, names mixed-case: `"Library"`, `"Căminul 1"`, `"Automatică"`) → all three, ordered by `Name` ordinal ascending; `Count` 3.
  - No points → empty `Items`, `Count` 0.
  - The repository is unchanged after every call (`UpdateCount` 0).

- `CreateListingHandler` (add tests, do not change the existing ones):
  - `PickupPointId` null → success, the stored listing has `PickupPointId` null (every other existing assertion unchanged).
  - A `PickupPointId` that points to an active seeded point → success, the stored listing has that `PickupPointId`; one listing in the repository; `SaveCount` 1.
  - A `PickupPointId` that is not in the fake → `PickupPoint.NotFound` with the exact message; nothing stored; `SaveCount` 0.
  - A `PickupPointId` that points to an inactive seeded point → `PickupPoint.Inactive` with the exact message built from the point's `Name`; nothing stored; `SaveCount` 0.
  - Order: an inactive **category** and an inactive pickup point together → `Listing.CategoryInactive` (category first).

- `UpdateListingHandler` (add tests, do not change the existing ones):
  - Changing `PickupPointId` to an active point → success, the listing has the new id, `UpdateCount` 1, `SaveCount` 1.
  - Clearing `PickupPointId` (sending `null` for a listing that had one) → success, the listing has `PickupPointId` null, no pickup point lookup happens.
  - `PickupPointId` equal to the listing's current one on an **inactive** point → success (a listing already tied to an inactive point can still be edited while it stays there); the stored listing keeps the id.
  - `PickupPointId` pointing to an unknown id (different from the listing's current one) → `PickupPoint.NotFound`; listing unchanged (`Version`, `PickupPointId`); `UpdateCount` 0; `SaveCount` 0.
  - `PickupPointId` pointing to an inactive point (different from the current one, if any) → `PickupPoint.Inactive`; listing unchanged; `UpdateCount` 0; `SaveCount` 0.
  - Order: moving to an inactive **category** and to an inactive pickup point together → `Listing.CategoryInactive` (category check first).

Rules for this feature:
- Every failure test asserts `ErrorType`, the exact `Error.Code` **and** the exact `Error.Message` from the production code (build the length messages from `PickupPoint.MaxNameLength`, the `NotFound` message from the id, the `Inactive` message from the point's `Name`).
- Use fixed ids and a fixed `DateTimeOffset`; never real time.
- Build `PickupPoint` only through the domain factory (`PickupPoint.Create`) or through `FakePickupPointRepository.Seed`, never by reflection.
- Never pass a constant array literal as an argument (CA1861): put it in a `private static readonly` field.
- Then run the tests with coverage as this skill says: `Domain/PickupPoints/PickupPoint.cs`, `GetPickupPointsHandler.cs`, `CreatePickupPointHandler.cs`, `UpdatePickupPointHandler.cs`, and the pickup-point branches of `CreateListingHandler.cs` and `UpdateListingHandler.cs` are at 100% for lines and branches.

## Feature: Email two-factor login (Sara)

Production code (read it before generating):
- `Domain/Members/TwoFactorChallenge.cs`: `Lifetime` 10 minutes, `MaxAttempts` 5, `CodeLength` 6, `ResendCooldown` 60 seconds. `Create(memberId, now)` returns the challenge and the plain 6-digit code (sampled with `RandomNumberGenerator.GetInt32(0, 1_000_000)`, formatted `D6` invariant), the stored `CodeHash` is SHA-256 hex, `CreatedAt = now`, `ExpiresAt = now + Lifetime`, `Attempts = 0`, `LastSentAt = now`, `ConsumedAt = null`. `IsValid(now)` = `ConsumedAt is null && now < ExpiresAt && Attempts < MaxAttempts`. `TryConsume(code, now)`: `IsValid` false → false, unchanged; a wrong code bumps `Attempts` and returns false (`ConsumedAt` stays null); a right code sets `ConsumedAt = now` once and returns true; a second `TryConsume` on a consumed challenge returns false and does not bump `Attempts`. The code comparison is constant-time on the two 64-char hex hashes (`CryptographicOperations.FixedTimeEquals` of their ASCII bytes). `Resend(now)` → `Expired` when `ConsumedAt is not null`; `ResendTooSoon` when `now - LastSentAt < ResendCooldown`; otherwise picks a new plain code, resets `CodeHash`, `ExpiresAt = now + Lifetime`, `Attempts = 0`, `LastSentAt = now`, returns the plain code. Errors: `Expired` (`Auth.TwoFactorChallengeExpired`), `InvalidCode` (`Auth.InvalidTwoFactorCode`), `ResendTooSoon` (`Auth.TwoFactorResendTooSoon`), all `Validation`.
- `Domain/Members/ITwoFactorChallengeRepository.cs`: `Add`, `GetByIdAsync(id)`, `Update`.
- `Domain/Members/Member.cs`: new `TwoFactorEnabled` (opt-in flag) and `TwoFactorRequired` (= `IsAdmin || TwoFactorEnabled`, so Admin is always 2FA). `SetTwoFactorEnabled(bool)` writes the flag.
- `Features/Auth/Login/LoginHandler.cs`: after the password check and the suspension check, when `member.TwoFactorRequired` is true, builds a challenge with `TwoFactorChallenge.Create`, saves it, commits, sends the email with `TwoFactorEmail.Subject` / `.Body(member.Name, plain)` and returns `LoginResponse.WithChallenge(challenge.Id)` (no access token, no refresh token). When the flag is false it still returns `LoginResponse.WithTokens(...)` exactly like today.
- `Features/Auth/TwoFactor/VerifyTwoFactorCodeHandler.cs`: blank code → `InvalidCode`; unknown id or invalid challenge → `Expired`; a wrong code bumps `Attempts`, `Update`s, commits and returns `InvalidCode`; a right code with a missing member → `Expired`; a suspended member → `AccountSuspendedError()` (Forbidden); on success issues `tokenService.CreateToken(member)` + `CreateRefreshToken()`, adds the refresh token, `Update`s the (consumed) challenge, one commit, returns `LoginResponse.WithTokens(...)`.
- `Features/Auth/TwoFactor/ResendTwoFactorCodeHandler.cs`: unknown id → returns the id with no email and no commit; `Resend` failure → the error (`ResendTooSoon` or `Expired`); missing member → returns the id with no email; otherwise `Update`s the challenge, one commit, sends the same `TwoFactorEmail` body.
- `Features/Auth/TwoFactor/TwoFactorEmail.cs` (`internal`): `Subject = "Your CampusMarket sign-in code"`; `Body(name, code)` is the English body with `Environment.NewLine`, the code once in the sign-in line. Never used in logs.
- `Features/Members/UpdateMyTwoFactor/UpdateMyTwoFactorHandler.cs`: `Member.NotFound`; `Auth.InvalidCredentials` for a wrong current password; on success `SetTwoFactorEnabled(command.Enabled)`, `Update`, one commit, returns the member id. The handler never returns a different answer for an Admin; the role already makes `TwoFactorRequired` true whatever the flag is.
- `GetMyProfileResponse` now carries `TwoFactorEnabled` and `TwoFactorRequired`.

Fakes:
- New `FakeTwoFactorChallengeRepository`: `Items` (`Dictionary<Guid, TwoFactorChallenge>`), `UpdateCount`, `Add` / `GetByIdAsync` / `Update` like `FakePasswordResetTokenRepository`.
- `FakeEmailSender` already records sent emails (reuse it, assert the exact recipient and subject; the body MUST contain the plain code).

Files: `Domain/Members/TwoFactorChallengeTests.cs`, `Features/Auth/Login/LoginHandlerTwoFactorTests.cs` (next to the existing `LoginHandlerTests.cs`), `Features/Auth/TwoFactor/VerifyTwoFactorCodeHandlerTests.cs`, `Features/Auth/TwoFactor/ResendTwoFactorCodeHandlerTests.cs`, `Features/Members/UpdateMyTwoFactor/UpdateMyTwoFactorHandlerTests.cs`.

Tests to add:
- `TwoFactorChallenge`: `Create` sets every field (plain is 6 digits, hash = `Hash(plain)`, expiry = now + 10 min, attempts 0, last sent = now, consumed null). `IsValid` true just before expiry, false at expiry and after. `IsValid` false after `MaxAttempts` wrong tries. `TryConsume` with the right code once → true, consumed is set, a second call → false, attempts unchanged. `TryConsume` with a wrong code → false, attempts +1, consumed still null; after 5 wrongs the 6th call (right code) → false (max attempts reached). Constant-time comparison is covered by giving a one-byte-different hash of the same length. `Resend` before 60 s → `ResendTooSoon`, nothing changes. `Resend` on a consumed challenge → `Expired`. `Resend` after 60 s → new plain code (different from the old one in practice — compare with the old hash, not two random values), new expiry = now + 10 min, attempts reset to 0, last sent = now.
- `LoginHandler` two-factor path (one new file so the existing tests stay untouched): a member with `TwoFactorEnabled` true → the result is `RequiresTwoFactor` true with a non-empty `ChallengeId`, `Token` and `RefreshToken` null; one challenge is stored, one email is sent (`To` = member email, `Subject` = `TwoFactorEmail.Subject`, body contains the 6-digit code; do NOT log the code), one commit, no refresh token stored, the token service is not called. An Admin always → same answer even with the flag false. A suspended member with 2FA on → `AccountSuspendedError()` (the existing suspended test still passes). A member with the flag off → the usual tokens path, no challenge saved, no email sent.
- `VerifyTwoFactorCodeHandler`: blank code → `InvalidCode`, no `Update`, no commit. Unknown id → `Expired`, no commit. Expired challenge (now at/after `ExpiresAt`) → `Expired`, no bump. Consumed challenge → `Expired`. `MaxAttempts` reached → `Expired` (no new bump). Wrong code on a valid challenge → `InvalidCode`, attempts +1, `Update` once, one commit, no tokens issued. Right code → tokens issued (`FakeTokenService`), one refresh token stored (hash of the returned plain), challenge marked consumed, one commit. Right code but the member was deleted → `Expired`. Right code but the member is suspended → `Auth.AccountSuspended` (Forbidden), no tokens, no new refresh token.
- `ResendTwoFactorCodeHandler`: unknown id → success with no email and no commit. Within cooldown → `ResendTooSoon`, no email, no commit. Consumed challenge → `Expired`, no email, no commit. Success → the same challenge id, the stored challenge has a new hash, `ExpiresAt`, `Attempts == 0`, `LastSentAt`, one email with the new code in the body, one commit.
- `UpdateMyTwoFactorHandler`: `Member.NotFound`. Wrong current password → `Auth.InvalidCredentials`, the flag is not changed, no commit. Right password with `Enabled: true` → the flag is true, `TwoFactorRequired` true, one `Update`, one commit. Right password with `Enabled: false` on a Student → the flag is false, `TwoFactorRequired` false. Right password on an Admin with `Enabled: false` → the flag is false, but `TwoFactorRequired` stays true (Admin).

Rules for this feature:
- Never assert on the plain code value (it is random): compare hashes (`TwoFactorChallenge.Hash(plain)`), length (6 digits), the regex `^\d{6}$`, and `SentEmail.Body.Contains(plain)`.
- Never log the plain code anywhere in `src/`: if coverage ever hits a log line with the code, the test fails the feature.
- Use `FixedTimeProvider(Now)` for every "right now" and `MovableTimeProvider` (move the clock forward) for expiry and cooldown boundaries; never real time.
- Then run the tests with coverage as this skill says: every new file at 100% lines and branches, and `dotnet stryker` stays at 100%.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Duplicate listings (Carina)

Production code (written by hand, read it before generating; commit 3e7ba57):
- `Common/Search/IDuplicateListingFinder.cs`: `FindAsync(DuplicateText draft, IReadOnlyList<DuplicateCandidate> candidates, ct)` → `DuplicateCheck(Checked, Matches)`, one `SemanticMatch` per candidate it could compare; `DuplicateCheck.NotChecked` = `(false, [])`. It never throws because of the model.
- `Common/Search/DuplicateListingOptions.cs`: section `Ml:Duplicates`, `Threshold` default 0.88. `AddCampusMarketMl` validates it (`IsProbability`: 0 and 1 are valid) with the message `Ml:Duplicates:Threshold must be between 0 and 1.` and `ValidateOnStart`.
- `Features/Listings/GetListingDuplicates/GetListingDuplicatesHandler.cs`: query handler `(IListingRepository, IDuplicateListingFinder, IOptions<DuplicateListingOptions>)`, no `IUnitOfWork`. `GetListingDuplicatesQuery(Id, RequesterId)`, `MaxResults` = 3. Order: missing → NotFound `Listing.NotFound` (`Listing '<id>' was not found.`); `SellerId != RequesterId` → Forbidden `Listing.NotOwner` (`Only the seller can check this listing for duplicates.`; there is no Admin exception); not `Draft` → Validation `Listing.NotDraft` (`Only a draft listing can be checked for duplicates.`). The finder is never called on a failure. Candidates: the **same seller's** listings with status `Active`, `Reserved` or `Expired`, never the draft itself, never other drafts, `Sold` or `Hidden`, ordered by `CreatedAt` descending then `Id`; the finder is called once, also with no candidate. `Checked` false → `(false, [])`. Otherwise the matches with `Similarity >= options.Value.Threshold` whose id is a candidate, ordered by similarity descending, then `CreatedAt` descending, then `Id`, at most 3, each `DuplicateListingItem(Id, Title, Status, Price.Amount, CreatedAt, ExpiresAt, Similarity rounded to 2 decimals AwayFromZero)`.
- `Infrastructure/Search/DuplicateListingFinder.cs` (EF Core + `ITextEmbedder`): the draft's vector is computed on the fly; a candidate uses its stored vector **only when** `Model` is the embedder's current `ModelName` **and** `TextHash` equals `ListingEmbedding.HashOf(current title, current description)`; otherwise the vector is computed on the fly, at most `MaxComputed` (10), in the order of the candidates, the rest are skipped; any exception except `OperationCanceledException` is logged and gives `NotChecked`. `NoDuplicateListingFinder` (no embedder: the model is off or its files are missing) always returns `NotChecked`; `AddCampusMarketSearch` registers it, scoped, when there is no `ITextEmbedder`.

New fake `Fakes/FakeDuplicateListingFinder.cs` (hand-written, stands in for the embedding model with **known vectors**): `Vectors` (`Dictionary<string, double[]>`, title → vector), the similarity is the dot product of the draft's and the candidate's vector; a candidate whose title has no vector is not compared; `ExtraMatches` are appended as they are (the only way to return an id that is not a candidate); `Checked` (default true, false → `NotChecked`); `CallCount`, `LastDraft`, `LastCandidates`. Use `double[]`, never `float[]`: `0.88f` is not `0.88`, so the boundary test would test the wrong value. The draft is `[1, 0]` and a candidate with similarity `s` is `[s, Math.Sqrt(1 - s * s)]` (length 1, dot product exactly `s`).

Files: `Features/Listings/GetListingDuplicates/GetListingDuplicatesHandlerTests.cs`, `Infrastructure/Search/NoDuplicateListingFinderTests.cs`, `Infrastructure/ML/DuplicateListingOptionsValidationTests.cs` (new); `Infrastructure/Search/SearchServiceCollectionExtensionsTests.cs` (add one test). Arrange: fixed ids `SellerId`, `OtherSellerId`, `BuyerId`, a fixed `Now`; listings through the domain (`Publish(expiresAt)`, `Reserve`, `ConfirmSale`, `Hide`, `Expire(expiresAt)`) in one private helper with a `switch` expression, seeded straight into `FakeListingRepository.Items`; the handler gets `Options.Create(new DuplicateListingOptions { Threshold = ... })`.

Tests to add:
- Unknown id → `Listing.NotFound`; another seller's draft → `Listing.NotOwner`; `[Theory]` over `Active`, `Reserved`, `Sold`, `Hidden`, `Expired` → `Listing.NotDraft`; another seller on an `Active` listing → `Listing.NotOwner` (403 before 400). Every failure: `CallCount` 0, the repository unchanged.
- No other listing → `Checked` true, empty `Items`, the finder called once with no candidate; the finder gets the draft's title and description, and each candidate's id, title and description (`null` stays `null`).
- Similarity 0.93 → returned with every field; exactly the threshold (0.88) → returned; 0.8799 → not returned (but still a candidate).
- `[Theory]` `Active`, `Reserved`, `Expired` → returned with that `Status`; `[Theory]` `Draft`, `Sold`, `Hidden` → not a candidate, not returned; an identical listing of another seller → not a candidate.
- Four matches → the three highest, in order; equal similarity → newer first; equal similarity and `CreatedAt` → by `Id` (expected order built from the arranged ids); candidates seeded oldest first → the finder gets them newest first, ties by `Id` (this is the order the real finder uses for its 10 vectors computed on the fly).
- `Checked` false (model off or failed) → `Checked` false, empty `Items`; a match whose id is not a candidate (another seller's listing, an unknown id) → ignored.
- Threshold from options: 0.95 with similarity 0.93 → nothing; 0.5 with 0.6 → returned; 0.625 with threshold 0.5 → `0.63` (AwayFromZero).
- `NoDuplicateListingFinder` → `DuplicateCheck.NotChecked`; without an embedder `IDuplicateListingFinder` resolves to `NoDuplicateListingFinder`, scoped.
- Options: default 0.88 and section `Ml:Duplicates`; no setting → 0.88; `0`, `0.75`, `1` accepted; `-0.01` and `1.01` → `OptionsValidationException` with exactly the message above (resolve only `IOptions<DuplicateListingOptions>`, never the ML models).

Rules for this feature:
- The rules of `DuplicateListingFinder` (stored vector only for the current model and the current text, at most 10 computed on the fly, an exception → `Checked` false) need the DbContext and pgvector: they are **not** unit tests (no EF Core here); they belong to the integration-testing skill (`FakeTextEmbedder`). Do not reach them through reflection or a fake DbContext.
- Never use real time and never the real model. The ML quality test of the threshold is in `tests/CampusMarket.ML.Tests/DuplicateListingThresholdTests.cs` (`[SearchModelFact]`, written by hand like the other ML tests).
- Then run the tests with coverage as this skill says: `GetListingDuplicatesHandler.cs` at 100% lines and branches, `dotnet stryker` at 100%.

- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Listing translation (Diana)

Production code (read it before generating):
- `Common/Translation/ITranslator.cs`: `ITranslator.TranslateAsync(title, description, targetLanguage, ct)` returns `TranslatedText(Title, Description, SourceLanguage)` (`Common/Translation/TranslatedText.cs`); `Common/Translation/TranslationUnavailableException.cs`: `TranslationUnavailableException(message, inner, isQuotaExceeded)` with `IsQuotaExceeded`; `Common/Translation/TranslationErrors.cs`: `TranslationErrors.UnavailableCode` (`Translation.Unavailable`) and `QuotaExceededCode` (`Translation.QuotaExceeded`). `Common/Translation/ITranslationQueue.cs`: `ITranslationQueue` (`Enqueue`, `ReadAllAsync`, `Complete`), `TranslationOptions` (`IsBackgroundEnabled`, bound from the config key `Translation:BackgroundEnabled` with `[ConfigurationKeyName("BackgroundEnabled")]`, `BackfillBatchSize` 10, `BackfillPauseSeconds` 5) and `TranslationLanguages` (`English`, `Supported` en/ro, `Normalize`).
- `Domain/Translations/ListingTranslation.cs`: `Create(listingId, targetLanguage, title, description, sourceLanguage, sourceHash, now)`, `IsOriginal` (source language equals target language, case-insensitive), `HashOf(title, description)` = SHA-256 hex of `"{title}\n{description}"`. `IListingTranslationRepository`: `GetAsync(listingId, lang)`, `GetManyAsync(ids, lang)`, `SaveAsync` (insert or replace).
- `Features/Listings/GetListingTranslation/GetListingTranslationHandler.cs` (the translation service, `IQueryHandler<GetListingTranslationQuery, GetListingTranslationResponse>`): the language is normalized (`Translation.UnsupportedLanguage`, Validation, for anything but en/ro); the listing must exist and be visible (`IsVisibleTo`) and its seller not suspended unless `IsAdmin`, else `Listing.NotFound`; with `OnlyActive` a listing that is not `Active` gives `Translation.NotActive` (Conflict). A stored translation whose `SourceHash` equals `HashOf(listing.Title, listing.Description)` is returned without calling the translator. Otherwise the translator is called, the result is saved with `SourceLanguage` lower-cased and the new hash, and returned. `IsOriginal` rows return the listing's own title and description with `IsOriginal: true`. `TranslationUnavailableException` → `Error.Unavailable` with `Translation.QuotaExceeded` when `IsQuotaExceeded`, otherwise `Translation.Unavailable`; nothing is saved.
- `Features/Listings/TranslatedTitles.cs`: `EnglishAsync(translations, lang, listings, ct)` returns `ListingId → English title` only for `lang` en, only for rows that are not `IsOriginal` and whose `SourceHash` matches the listing's current text; never calls a translator. Used by `GetListingsHandler` and `GetSimilarListingsHandler` (new constructor parameter `IListingTranslationRepository`, new query field `Lang`).
- `Infrastructure/Translation/DeepLTranslator.cs` (`HttpClient`, key, `ILogger<DeepLTranslator>`): `BaseAddressFor(key)` is `https://api-free.deepl.com/` for a key ending with `:fx`, otherwise `https://api.deepl.com/`. `POST v2/translate`, header `Authorization: DeepL-Auth-Key {key}`, JSON body `{"text":[title] or [title, description],"target_lang":"EN-US"}` (`RO` for ro; only the title when the description is null or blank). The response `translations[i].text` and `translations[0].detected_source_language` become `TranslatedText`. Status 456 → `TranslationUnavailableException` with `IsQuotaExceeded` true; any other non-success (429, 5xx, 403), `HttpRequestException`, a timeout (`TaskCanceledException` while the token is not cancelled), invalid JSON, or fewer translations than texts → `IsQuotaExceeded` false. Only the status code or the exception type is logged (warning), never the key or the text. A cancelled token is not wrapped.
- `Infrastructure/Translation/FakeTranslator.cs` (prefix `[EN] ` / `[RO] `, source `RO`, or `EN` when the target is ro; a blank description stays as it is) and `UnavailableTranslator.cs` (always throws `TranslationUnavailableException`). `TranslationQueue.cs`: `Enqueue` writes only when `IsBackgroundEnabled`; `Complete` ends `ReadAllAsync`.
- `Infrastructure/Background/TranslationService.cs`: reads the queue and runs the handler with `IsAdmin: true, OnlyActive: true` in one scope per id; success → info log; `Translation.QuotaExceeded` → warning, and the ids that come in the next hour are skipped (debug log); any other failure result → warning; an exception (not cancellation) → error log and the loop goes on. `TranslationBackfillService.cs`: once at start, does nothing when the `ITranslator` is `UnavailableTranslator`; finds the `Active` listings with no English translation or a stale one (hash differs), newest first; translates them in batches of `BackfillBatchSize` with `Task.Delay(BackfillPauseSeconds)` after each batch; stops at the first `Translation.QuotaExceeded`; logs how many were translated (or "nothing to do"); an exception is only logged.

What to test (the tests go in `Features/Listings/GetListingTranslation/`, `Features/Listings/` for `TranslatedTitles`, `Domain/Translations/`, `Infrastructure/Translation/` and `Infrastructure/Background/`):
- `ListingTranslation`: `Create` sets every property; `IsOriginal` true for `ro`/`RO`, false for `ro` vs `en`; `HashOf` is 64 hex chars, stable, different when the title or the description changes, and `null` vs `""` description are both covered.
- `GetListingTranslationHandler` with `FakeListingRepository`, `FakeMemberRepository`, a new `FakeListingTranslationRepository` (list-backed, `SaveAsync` replaces the row of the same listing and language) and a `FakeTranslator` that counts calls: unsupported language (`xx`, `null`) → `Translation.UnsupportedLanguage`, the translator is not called; `en`, ` EN ` and `En` are normalized; unknown listing, a draft requested by a stranger or anonymous, a suspended seller (not an Admin) → `Listing.NotFound`, an Admin and the seller see them; `OnlyActive` with a Draft → `Translation.NotActive`. First call → the translator is called once with the listing's title and description, one row is saved (`SourceHash == HashOf(...)`, `CreatedAt` from the clock), the response carries the translated text. Second call → the translator is not called again (cache). After the listing is edited (`UpdateDetails`) → the hash differs, the translator is called again and the row is replaced. Translator says the source is `EN` for target `en` → the response is the original text with `IsOriginal: true`, the row is saved, and a third call does not call the translator. A stored row that `IsOriginal` but is stale (the text changed) → the translator is called again. A translator that throws `TranslationUnavailableException` → `Translation.Unavailable` (Unavailable type), nothing saved; with `isQuotaExceeded: true` → `Translation.QuotaExceeded`, nothing saved. A description that is null → the response description is null.
- `TranslatedTitles.EnglishAsync`: `lang` null, `ro`, `xx` → empty dictionary and the repository is not called; an empty page → empty; a fresh row → the English title; a stale row (hash differs), an `IsOriginal` row, a listing with no row → not in the dictionary; `EN` (upper case) works. `GetListingsHandler` and `GetSimilarListingsHandler`: with `Lang = "en"` the items carry the English title when a fresh row exists and the original otherwise; without `Lang` the titles are the originals; the order, the paging and the counts do not change.
- `DeepLTranslator` with a hand-written `FakeHttpMessageHandler` (records the `HttpRequestMessage` and its body, returns a configured status and body, or throws): a key ending with `:fx` and `BaseAddressFor` → free address; another key → pro address. The request: `POST`, path `v2/translate`, `Authorization` header `DeepL-Auth-Key <key>`, body with both texts or only the title, `target_lang` `EN-US` for en and `RO` for ro. A valid response → the translated title and description and `SourceLanguage` from `detected_source_language` (a missing one → empty string). 456 → `IsQuotaExceeded` true; 429, 500, 503 and 403 → `IsQuotaExceeded` false; the handler throwing `HttpRequestException` or `TaskCanceledException` → unavailable; a cancelled token → `OperationCanceledException` is not wrapped; invalid JSON, an empty `translations` list, one translation for two texts → unavailable. With a `FakeLogger<DeepLTranslator>` (see `Fakes/FakeLogger.cs`): in every failure case the log text and the exception message do not contain the key, the title or the description; the status code is logged.
- `FakeTranslator`: prefix, source language for en and ro, blank description unchanged. `UnavailableTranslator`: always throws. `TranslationQueue`: with `IsBackgroundEnabled` false nothing is read; with true the ids come out in order; `Complete` ends the enumeration.
- `TranslationService` (run `ExecuteAsync` through `StartAsync` with a real `ServiceCollection` that has the fakes, a `ServiceScopeFactory`, a `TranslationQueue`, `FakeLogger`): a queued Active listing is translated and the success is logged; a Draft is skipped (warning, nothing saved); an unavailable translator is only logged and the next id is still processed; a quota failure → warning, and the ids queued after it are skipped without calling the translator; a throwing translator (not the unavailable exception) → error log, the loop continues; stopping the host completes the queue and `ExecuteTask` ends `IsCompletedSuccessfully` (not cancelled).
- `TranslationBackfillService` (same set-up, `BackfillPauseSeconds` 0 for most tests, a `FakeDelay`-free approach: the options let the test set the pause to 0 and a separate test checks that the pause is read from the options): `UnavailableTranslator` → nothing is read or saved; every Active listing already fresh → "nothing to do" and no translator call; Draft, Hidden, Sold listings are ignored; missing and stale rows are translated, newest first; 25 pending with `BackfillBatchSize` 10 → 25 translations in 3 batches (check the order and that the pause is awaited between batches); `BackfillBatchSize` 0 is treated as 1; a quota failure on the 4th listing → the remaining ones are not tried and the log says it stopped early; another unavailable failure (503) → that listing is skipped and the run goes on; an exception from the repository → only logged, the service does not throw.

Rules for this feature:
- Never call the network: `DeepLTranslator` is tested only with the fake `HttpMessageHandler`; no real key anywhere, use a fixed fake key like `test-key:fx` and assert that it never appears in a log.
- Use `FixedTimeProvider(Now)` for `CreatedAt`; the background services are tested with real tasks but pause 0 and a timeout (`CancellationTokenSource` of a few seconds) so a bug does not hang the run.
- Do not copy the text of a listing into assertion messages of the logs: assert on the structured values.
- Then run the tests with coverage as this skill says: every new or changed file (the list above, `GetListingsHandler.cs`, `GetSimilarListingsHandler.cs`) at 100% lines and branches, and `dotnet stryker` stays at 100%.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Category from a photo (Anca)

Production code (branch feature/photo-category, not committed yet; read it before generating): `Common/Categories/IPhotoCategorySuggester.cs` (with `NoPhotoCategorySuggester`), `Common/Categories/PhotoCategoryOptions.cs`, `Common/Http/FormFiles.cs`, `Domain/Photos/Photo.cs` (`CheckImage`), `Features/Listings/SuggestPhotoCategory/` (query, handler, endpoint), `Infrastructure/ML/ClipImage.cs`, `Infrastructure/ML/PhotoCategoryPrompts.cs`, `Infrastructure/ML/ClipPhotoCategorySuggester.cs`, `Infrastructure/ML/MlServiceCollectionExtensions.cs` (`AddPhotoCategory`), `Infrastructure/Images/SkiaPhotoProcessor.cs` (`DecodeUpright`).
- `Photo.CheckImage(byte[] content) : Error?`: empty → `Photo.Empty`; over `MaxSizeBytes` (10 485 760) → `Photo.TooLarge`; not JPEG/PNG/WebP by the first bytes → `Photo.InvalidFormat`; otherwise null. `CheckUpload` now ends with it, so its errors and their order are unchanged.
- `SuggestPhotoCategoryHandler(IPhotoCategorySuggester, IOptions<PhotoCategoryOptions>)`, query `SuggestPhotoCategoryQuery(byte[] Image)`, answer `SuggestCategoryResponse(Category?, double Confidence)` (the record of the text suggestion). Order: `CheckImage` error → that error, and the suggester is NOT called; suggester failure → that error; otherwise `Category` is the suggested one when `Confidence >= MinConfidence`, else null, and `Confidence` is passed through unchanged. A pure query: no repository, no unit of work.
- `NoPhotoCategorySuggester.Suggest` always fails with `NoPhotoCategorySuggester.Unavailable`: `Validation`, code `PhotoCategory.Unavailable`, message `"The category cannot be suggested from a photo right now."`.
- `PhotoCategoryOptions` defaults: `SectionName` `"Ml:PhotoCategory"`, `Enabled` true, `ModelPath` `Path.Combine("ml-models", "photo-category")`, `Threads` 1, `MinConfidence` 0.6, `FullModelPath` = `Path.Combine(AppContext.BaseDirectory, ModelPath)`.
- `FormFiles.ReadAtMostAsync(IFormFile? file, long maxBytes, ct)`: null → empty array; otherwise at most `maxBytes` bytes (a longer file is cut at `maxBytes`; a shorter one is read whole, also when the stream returns it in small pieces).
- `PhotoCategoryPrompts` (`Model`, `Prompts` of `PromptVector(Category, Text, float[] Vector)`): `Load(path)` reads the JSON (property names in any case, the category as its name, e.g. `"Electronics"`); a file containing `null` → `InvalidOperationException`. `Score(ReadOnlySpan<float> image)`: logit of each prompt = 100 × dot(prompt vector, image); softmax over all the prompts (stable: the max is subtracted first); the probabilities of the prompts of one category are added. Every value of `Category` is a key; a category without a prompt has 0; the values add up to 1.
- `ClipImage` (public static): `Size` 224. `ToPixels(byte[])` → `Result<float[]>` of length 3 × 224 × 224, channels first (all R, then all G, then all B), row after row. The image is decoded with `SkiaPhotoProcessor.DecodeUpright` (EXIF orientation applied; `Photo.InvalidFormat` / `Photo.TooManyPixels` come from there), made 224 on its shorter side, and the middle 224 × 224 square is kept; a transparent pixel is seen on white. `Normalise(byte[] rgba)`: for pixel i and channel c, `(rgba[i*4+c] / 255 - mean[c]) / deviation[c]` with mean `0.48145466, 0.4578275, 0.40821073` and deviation `0.26862954, 0.26130258, 0.27577711`; the alpha byte is ignored.
- `SkiaPhotoProcessor.DecodeUpright(content, Func<SKSizeI, int> maxSide)` (internal): `maxSide` gets the stored size; the result is upright, at most `maxSide(size)` on its longer side and never enlarged. `Process` now uses it and behaves exactly as before: the existing `SkiaPhotoProcessorTests` must still pass without changes.
- `AddCampusMarketMl` registers `PhotoCategoryOptions` with two checks at start: `MinConfidence` outside 0–1 → `"Ml:PhotoCategory:MinConfidence must be between 0 and 1."`; `Threads` outside 1–16 → `"Ml:PhotoCategory:Threads must be between 1 and 16."`. `IPhotoCategorySuggester` is `ClipPhotoCategorySuggester` only when `Enabled` is true and both files exist (`<FullModelPath>/vision_model_int8.onnx` and `<Ml:ModelsPath>/photo-category-prompts.json`), otherwise `NoPhotoCategorySuggester`; both with `TryAddSingleton`.

Files: `Features/Listings/SuggestPhotoCategoryHandlerTests.cs` (new), `Domain/Photos/PhotoTests.cs` (add `CheckImage`), `Common/Categories/NoPhotoCategorySuggesterTests.cs`, `Common/Categories/PhotoCategoryOptionsTests.cs`, `Common/Http/FormFilesTests.cs`, `Infrastructure/ML/PhotoCategoryPromptsTests.cs`, `Infrastructure/ML/ClipImageTests.cs`, and the registration tests next to the existing tests of `AddCampusMarketMl` (find them; if there are none, `Infrastructure/ML/PhotoCategoryRegistrationTests.cs`). Follow the folder layout the test project already uses if it differs.

Fakes:
- New `Fakes/FakePhotoCategorySuggester.cs` implementing `IPhotoCategorySuggester`: `Result` (default success `Electronics`, 0.87), `CallCount`, `LastImage`.

Tests to add:
- Handler: a PNG start (`89 50 4E 47 0D 0A 1A 0A` + a few bytes) with 0.87 and `MinConfidence` 0.6 → `Electronics`, 0.87, and the suggester got exactly those bytes, once; confidence exactly 0.6 → the category is kept; 0.59 → null and 0.59; `MinConfidence` 0 and 1 (the edges); empty, 10 485 761 bytes and a GIF start → that error and `CallCount` 0; suggester failures (`PhotoCategory.Unavailable`, `Photo.InvalidFormat`) → the same error.
- `Photo.CheckImage`: each error (type, code, message); exactly 10 485 760 bytes with a JPEG start → null; JPEG/PNG/WebP starts → null. The existing `CheckUpload` tests stay as they are.
- `FormFiles`: null file; a file shorter than the limit; a longer one (cut at `maxBytes`); exactly the limit; a stream that returns 1 byte per read. Use `FormFile` from ASP.NET over a `MemoryStream`, or a small stream fake.
- `PhotoCategoryPrompts.Score` with small hand-made vectors (length 2 or 3 is fine): one prompt per category and an image equal to one of them → that category close to 1; two prompts of one category → their probabilities are added; a category with no prompt → 0; the sum is 1 (precision 1e-9); very large logits do not give NaN. `Load` from a temp file written by the test (deleted after): camelCase names and the category as text; a file with `null` → `InvalidOperationException`.
- `ClipImage` (images made with SkiaSharp in the test, the way `SkiaPhotoProcessorTests` makes them):
  - output length 150 528 for a 640×480 JPEG, a 100×300 PNG, a 50×50 WebP (enlarged) and a 3000×2 PNG;
  - a fully white PNG gives `(1 - mean[c]) / deviation[c]` for every value of channel c, a black one `-mean[c] / deviation[c]` (tolerance 1e-4 for PNG, 0.02 for JPEG);
  - a 448×224 PNG red on its left quarter (columns 0–111), green in the middle half (112–335) and blue on its right quarter: only the middle 224 columns are kept, so the whole output is green (check the first and last column);
  - a transparent PNG → every value is the white value;
  - a JPEG with EXIF orientation 6 (the same APP1 helper as in `SkiaPhotoProcessorTests`; reuse it if it is accessible) on a 40×20 image with a red top-left corner → the red corner is at the top-right of the 224×224 output;
  - garbage after `FF D8 FF` → `Photo.InvalidFormat`; an 8000×5001 `Gray8` PNG → `Photo.TooManyPixels`.
  - `Normalise` on a 224×224 RGBA array with known values: three exact values, the alpha byte ignored.
- `NoPhotoCategorySuggester`: failure with that error, for any bytes.
- `PhotoCategoryOptions`: the defaults above.
- Registration: a `ServiceCollection` with an in-memory configuration and `AddCampusMarketMl`: `Enabled` false → `NoPhotoCategorySuggester`; `Enabled` true but `ModelPath` pointing to an empty temp folder → `NoPhotoCategorySuggester`; an `IPhotoCategorySuggester` registered before is kept (`TryAdd`). The two option checks: resolve `IOptions<PhotoCategoryOptions>.Value` and expect `OptionsValidationException` with the messages above; 0 and 1, 1 thread and 16 threads are valid. Never load the real model in the unit tests.

Rules for this feature:
- Fixed values, no network, no real model, no file written outside a temp folder (and deleted after).
- Then run the tests with coverage as this skill says: `Photo.cs`, `SuggestPhotoCategoryHandler.cs` and `NoPhotoCategorySuggester` at 100% for lines and branches. Also run coverlet once with `ClipImage.cs`, `PhotoCategoryPrompts.cs` and `FormFiles.cs` included and report their line and branch coverage.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Audit log (Carina)

Production code (written by hand, read it before generating; commits b3cc509 and 3350627, fix `AddIfValid`):
- `Domain/AuditLog/AuditEntry.cs`: `Create(occurredAt, actorId, actorRole, action, targetType, targetId, details = null)` checks, in this order: undefined `actorRole` → `AuditEntry.ActorRoleInvalid`; undefined `action` → `AuditEntry.ActionInvalid`; undefined `targetType` → `AuditEntry.TargetTypeInvalid`; `System` with an actor id → `AuditEntry.SystemWithActor`; `Member`/`Admin` with a null or `Guid.Empty` actor → `AuditEntry.ActorEmpty`; target id null, empty or blank → `AuditEntry.TargetEmpty`; longer than `MaxTargetIdLength` (64) after trim → `AuditEntry.TargetTooLong`. All `Validation`. Success: a new `Id`, `OccurredAt` in UTC (offset zero), the trimmed target id, and `Details` = `Shorten(details, MaxDetailsLength)` (1000). `Shorten(text, max)`: null or blank → null, otherwise trimmed and cut to `max` characters (never refused).
- `Domain/AuditLog/IAuditLogRepository.cs`: `Add` and `SearchAsync(filter, page, pageSize)` (newest `OccurredAt` first, then `Id`; `From` and `To` inclusive; `TargetId` trimmed; returns the page and the total). No `Update`, no `Delete`.
- `Domain/AuditLog/AuditLogRepositoryExtensions.cs`: `AddIfValid(entry)` adds only a successful `Result<AuditEntry>`. Every handler uses it, so an entry that cannot be built (an empty actor id) never makes the action fail: the action is saved, without an entry.
- The audited handlers add exactly one entry before their single `CommitAsync`, only on success (`OccurredAt` = the `TimeProvider`):

| Handler | Action | Actor (role) | Target | Details |
|---|---|---|---|---|
| `HideListing` | `ListingHidden` | `AdminId` (Admin) | Listing id | `reportsConfirmed={n}` |
| `DismissReports` | `ListingReportsDismissed` | `AdminId` (Admin) | Listing id | `reportsDismissed={n}` (pending only) |
| `DismissMemberReports` | `MemberReportsDismissed` | `AdminId` (Admin) | Member id | `reportsDismissed={n}` (pending only) |
| `SuspendMember` | `MemberSuspended` | `AdminId` (Admin) | Member id | `until={UTC "O" or permanent}; reportsConfirmed={n}; reason={trimmed reason, Shorten 500}` |
| `LiftSuspension` | `MemberSuspensionLifted` | `AdminId` (Admin) | Member id | `wasUntil={UTC "O" or permanent}` |
| `UpdateCategory` | `CategoryUpdated` | `AdminId` (Admin) | the key (`Textbook`) | only what changed, joined with `; `: `displayName: 'a' -> 'b'`, `description changed`, `isActive: true -> false`; nothing changed → `no changes` |
| `CreatePickupPoint` | `PickupPointCreated` | `AdminId` (Admin) | Point id | `name='{name}'; kind={kind}; isActive={true/false}` |
| `UpdatePickupPoint` | `PickupPointUpdated` | `AdminId` (Admin) | Point id | only what changed: `name: 'a' -> 'b'`, `kind: A -> B`, `location changed` (latitude **or** longitude), `isActive: ...`; nothing → `no changes` |
| `DeleteMember` | `MemberDeleted` | `RequesterId`; Admin + `by=admin` when deleting someone else, Member + `by=self` when deleting oneself (also an Admin) | Member id | `by=admin` / `by=self` |
| `ChangePassword` | `PasswordChanged` | the member (Member) | Member id | `sessionsRevoked={active tokens revoked}` |
| `ResetPassword` | `PasswordReset` | the member (Member) | Member id | `sessionsRevoked={n}` (never the token) |
| `UpdateMyTwoFactor` | `TwoFactorEnabled` / `TwoFactorDisabled` | the member (Member) | Member id | null; **only when the flag really changes** (the same value again saves but records nothing) |
| `GoogleSignIn` | `GoogleAccountCreated` | the new member (Member) | Member id | null; only for a new account (signing in to an existing one records nothing) |
| `PromoteListing` | `PromotionCheckoutStarted` | `RequesterId` (Member) | our Payment id (never the Stripe session id) | `PaymentAudit.Details(payment)` |
| `StripeWebhook` | `PaymentSucceeded` (`; promotedUntil={UTC "O"}`), `PaymentFailed`, `PaymentSucceededPromotionNotApplied` (`; reason={error code}`) | none (System, `ActorId` null) | Payment id | `PaymentAudit.Details(payment, extra)`; a replayed event (paid or unpaid) records nothing |

- `Features/Payments/PaymentAudit.cs`: `Details(payment, extra = null)` = `listing={ListingId}; amountMinor={AmountMinor}; currency={Currency}` (invariant culture), then `; {extra}` when `extra` is not null. Never the session id.
- `Features/AuditLog/GetAuditLog/GetAuditLogHandler.cs`: query handler `(IAuditLogRepository, IMemberRepository)`. Order: `Page` < 1 → `AuditLog.InvalidPage`; `PageSize` < 1 or > `MaxPageSize` (100) → `AuditLog.InvalidPageSize`; `Action` not blank and not a name of `AuditAction` (trimmed, case-insensitive, numbers are not names) → `AuditLog.InvalidAction` (`'{value}' is not a known action.`); the same for `TargetType` → `AuditLog.InvalidTargetType`; `From` > `To` (both set) → `AuditLog.InvalidRange`. Nothing is searched on an error. Then one `SearchAsync` with the filter, the page and the size; each distinct actor of the page is looked up once; `ActorName` is the member's current name, null for the System or a deleted member; `TotalPages` = ceiling of `TotalCount / PageSize` (0 when empty).

Fakes (hand-written, in `Fakes/`):
- New `FakeAuditLogRepository : IAuditLogRepository`: `Items` (`List<AuditEntry>`), `Add` stores; `SearchAsync` filters, orders and pages exactly like `EfAuditLogRepository` and records `SearchCount`, `LastFilter`, `LastPage`, `LastPageSize`. Seed entries straight into `Items` with `AuditEntry.Create(...).Value`.
- `FakeMemberRepository`: public `GetByIdCount`, incremented in `GetByIdAsync` (it proves each actor is looked up once).

Update the existing tests (keep every test and assertion): the 15 handler test files only get `new FakeAuditLogRepository()` (and `new FixedTimeProvider(Now)` where the handler now takes a `TimeProvider`) in their constructor calls, and `AdminId` in `LiftSuspensionCommand`, `UpdateCategoryCommand`, `CreatePickupPointCommand` and `UpdatePickupPointCommand`.

Files: `Domain/AuditLog/AuditEntryTests.cs`, `Domain/AuditLog/AuditLogRepositoryExtensionsTests.cs`, `Features/Payments/PaymentAuditTests.cs`, `Features/AuditLog/GetAuditLog/GetAuditLogHandlerTests.cs` (new), and one `<Handler>AuditTests.cs` next to the tests of every audited handler (like the `*SuspendedTests.cs` files).

Tests to add:
- `AuditEntry`: success with every field (Admin, Member, System with a null actor, no details); an `occurredAt` with a +02:00 offset is stored in UTC; trimmed target; two different `Id`s; every error with exact type, code and message, and the order; target of 64 → success, 64 with spaces → success, 65 → `TargetTooLong`; details trimmed, blank → null, 1000 kept, 1001 cut to 1000, trimmed before cutting; `Shorten` null/blank, exact length, one longer, a 500-character suspension reason.
- `AddIfValid`: a success is added (same instance), an `ActorEmpty` failure adds nothing.
- Each audited handler: on success exactly one entry with `OccurredAt`, `ActorId`, `ActorRole`, `Action`, `TargetType`, `TargetId` and the exact `Details` of the table (every arm of every `Changes` method and of every `?:`); every failure path records nothing; for every handler whose actor id comes from the command (`AdminId`, `RequesterId` with `IsAdmin`) an empty id → the action succeeds and nothing is recorded. `UpdateMyTwoFactor` enabled twice and a replayed webhook (paid, unpaid, unpaid after success) → only the first entry.
- `PaymentAudit`: without and with extra, no session id, a large amount under `ro-RO` without separators (`CultureScope` as in *"Price feedback export"*).
- `GetAuditLogHandler`: the default query (page 1, size 20, empty filter, `TotalPages` 0); every field of an item; actor name for an existing admin, null for a deleted member and the System; the same actor twice → `GetByIdCount` 1; newest first; page 2 of size 2 over 5 entries (`TotalPages` 3), 4 entries (`TotalPages` 2), size 1 and `MaxPageSize`; each validation error with the exact message and `SearchCount` 0, and their order; action and target type in any case and with spaces, blank, unknown and a number; `From == To` (inclusive), only `From`, only `To`; actor and target id passed in `LastFilter` and applied; the log unchanged.

Rules for this feature:
- Every failure test checks `ErrorType`, `Code` and `Message` where the error is the subject of the test; the handler failure tests check at least the `Code` and that `Items` is empty.
- Expected details are literals (`"until=2026-01-08T10:00:00.0000000+00:00; reportsConfirmed=1; reason=Spam in messages"`), never built with `PaymentAudit` or `ToString("O")`. Use fixed ids and a fixed `Now`; never real time.
- Then run the tests with coverage as this skill says: `AuditEntry.cs`, `AuditLogRepositoryExtensions.cs`, `GetAuditLogHandler.cs` and every audited handler at 100% lines and branches, `dotnet stryker` at 100%. The actor check of `AuditEntry.Create` uses `actorId.Value == Guid.Empty` after `is null` (as `Member.cs`), so there is no unreachable lifted-nullable branch. Two equivalent mutants are marked in `src/` with `// Stryker disable once Equality`: `AuditEntry.Shorten` (`<=` vs `<`: at exactly `maxLength`, `trimmed[..maxLength]` is the same string) and `GoogleSignInHandler.ResolveName` (`>` vs `>=` at `MaxNameLength`, same reason); do not write tests for them. A new compiler-generated branch that no input can reach is reported, never forced.

## Feature: AI illustration (Anca)

Production code (branch feature/ai-illustration, not committed yet; read it before generating): `Domain/Photos/IllustrationPrompt.cs` (new), `Domain/Photos/Photo.cs`, `Domain/Photos/IPhotoRepository.cs`, `Domain/Reports/Report.cs`, `Common/Images/DailyImageLimit.cs` (new), `Common/Images/ImageGenerationOptions.cs`, `Common/Images/IIllustrationPromptWriter.cs`, `Common/Images/IFallbackImageGenerator.cs`, `Features/Photos/GenerateListingImage/GenerateListingImageHandler.cs`, `Features/Photos/UploadPhoto/UploadPhotoHandler.cs`, `Features/Listings/PublishListing/PublishListingHandler.cs`, `Infrastructure/Images/SimplePromptWriter.cs`.

- `Report.IsOpenSpamFlag` (new): true only for an automatic report (`ReporterId` null) that is still `Pending`. False for a member's report, and for an automatic report after `Confirm` or `Dismiss`.
- `Photo.CheckCanGenerate(listing, existingCount, bool flaggedAsSpam = false)`: the two old checks first and in the same order (`Photo.ListingNotActive`, then `Photo.ListingHasPhotos`), then `flaggedAsSpam` → `Photo.ListingFlaggedAsSpam` (Validation, message `"A listing flagged as spam does not get a generated image."`). The old calls without the third argument behave as before; the existing tests must still pass unchanged.
- `Photo.CreateGenerated(listing, existingCount, ProcessedPhoto processed, createdAt)` (new overload): the same checks as the byte overload on `processed.Image` (listing, then `Photo.Empty` / `Photo.TooLarge`); success → `IsGenerated` true, `ContentType` `image/webp`, `FileName` `{id}.webp`, `ThumbnailFileName` `{id}.thumb.webp`, `SizeBytes` = `processed.Image.Length`, `Position` 0. The byte overload still gives `ThumbnailFileName` null.
- `IllustrationPrompt` (public static, pure):
  - `Style` = `"plain light background, soft colors, centered, no text, no letters, no logos, no watermark"`; `FromSubject(s)` = `$"simple flat cartoon illustration of {s}, {Style}"`; `Simple(title, description, category)` = `FromSubject(SimpleSubject(...))`.
  - `SimpleSubject(title, description, category)`: the subject of the title; if the title has no known noun, the subject of the description; otherwise the category default: Textbook `"a stack of textbooks"`, Notes `"a notebook with handwritten notes"`, Electronics `"an electronic gadget"`, LabEquipment `"laboratory equipment on a table"`, Other `"a cardboard box with student items"`. The text is lower-cased, diacritics removed (ă â î ș ş ț ţ), split on anything that is not a letter or digit, and the word `de` dropped. Personal data is removed first.
  - Exact examples (assert these strings): `"Vând pisică"` → `"a cat"`; `"vand pisicuta persana, sunati la 0722 123 456"` → `"a cat"`; `"Bicicleta MTB rosie pentru campus"` → `"a red mountain bike"`; `"Bicicletă roșie de oraș"` → `"a red bike"`; `"Manual Chimie generala"` → `"a chemistry textbook"`; `"Manual Sisteme de operare Linux"` → `"an operating systems textbook"`; `"Culegere algebra liniara"` → `"a math exercise workbook"`; `"Curs Retele de calculatoare"` → `"printed computer networks lecture notes"`; `"Notite curs retele de calculatoare"` → `"handwritten computer networks notes"`; `"Notițe curs chimie organică"` → `"handwritten chemistry notes"`; `"Casti wireless aproape noi"` → `"wireless headphones"`; `"Tastatura mecanica Keychron K2"` → `"a mechanical keyboard"`; `"Mouse Logitech MX Master 3"` → `"a computer mouse"`; `"Camera web Logitech C920"` → `"a webcam"`; `"Memorie RAM DDR4 16GB laptop"` → `"a RAM memory stick"`; `"Suport telefon pentru birou"` → `"a phone stand"`; `"Incarcator laptop universal 90W"` → `"a laptop charger"`; `"Hub USB-C multiport HDMI SD"` → `"a USB hub"`; `"Cablu HDMI 2 metri"` → `"an HDMI cable"`; `"Calculator stiintific Casio FX-991"` → `"a scientific calculator"`; `"Multimetru digital Uni-T"` → `"a digital multimeter"`; `"Compas si rigla tehnica profesionala"` → `"a drawing compass and a ruler"`; `"Breadboard plus set componente Arduino"` → `"a breadboard and electronic components"`; `"Set rezistente laborator electronica"` → `"resistors"`; `"Scaun ergonomic pentru invatat"` → `"an ergonomic chair"`; `"Lampa de birou cu LED reglabil"` → `"a desk lamp"`; `"Set de perne si plapuma pentru cămin"` → `"a pillow and a duvet"`; `"Pantofi sport alergare marime 42"` → `"sneakers"`; `"Umbrela de ploaie neagra"` → `"a black umbrella"`; `"Hanorac negru mărimea M, scrieți pe ana.pop@gmail.com"` → `"a black hoodie"`; `"Iphone 12 pe www.olx.ro/abc"` → `"a smartphone"`; `"Trotineta electrica pliabila"` → `"an electric kick scooter"`; `"Vând canapea extensibilă"` → `"a sofa"`; `"Laptop Dell Latitude 5490"` → `"a laptop"`; `"Manual engleza"` → `"an English textbook"`; `"Umbrela"` → `"an umbrella"`.
  - A second noun only right after `si`, `plus` or `cu` (`"Laptop si incarcator"` → `"a laptop and a charger"`; `"Laptop incarcator"` → `"a laptop"`); the same noun twice is kept once (`"Pisica si pisoi"` → `"a cat"`). Colour, kind and topic go only on the first noun; a kind already in the noun's words is not repeated (`"Fierbator electric"` → `"an electric kettle"`); a topic only on books and notes (`"Pipeta chimie"` → `"a pipette"`).
  - Falls back: title `"Ceva frumos"` + description `"Vand o pisica"` → `"a cat"`; title and description without a known word → the category default, for every category; `null`, empty and whitespace description.
  - `RemovePersonalData`: removes emails (`ana.pop@gmail.com`), links (`https://x.ro/a`, `www.olx.ro`, `olx.ro/x`), phone numbers (`0722 123 456`, `+40 722 123 456`, `0722.123.456`, `0722-123-456`) and handles (`@ana_p`); many spaces become one, trimmed. `"Sună la +40 722 123 456 sau 0722.123.456, mail ana.pop@gmail.com, insta @ana_p, https://x.ro/a www.olx.ro olx.ro/x"` → `"Sună la sau , mail , insta ,"`. A text without personal data stays the same; `"8GB RAM"` and `"Roti 26 inch"` stay.
  - `CleanSubject(answer)`: null, empty or whitespace → null; `"a cat"` → `"a cat"`; `"  \"A red bike.\"  "` → `"A red bike"` (quotes, spaces and the full stop trimmed); `"a   red bike"` → `"a red bike"`; digits (`"a 24 inch monitor"`), diacritics (`"o pisică"`), two lines, more than 80 characters or more than 10 words → null; a refusal (`"Sorry, I cannot help"`, `"I can't do that"`, `"unable to answer"`) → null; personal data is removed before the check (`"a cat ana@x.ro"` → `"a cat"`).
- `DailyImageLimit(IOptions<ImageGenerationOptions>)`: `StartOfDay(now)` = 00:00 UTC of `now` (also for a `now` with a +02:00 offset: 2026-11-30T01:30+02:00 → 2026-11-29T00:00Z). `NeedsStart(day)` is true until `StartDay(day, n)` for that day, then false; true again for another day. `StartDay` for a day already started changes nothing. `TryUse` returns true while fewer than `DailyLimit` calls were used (counting from `n`), then false; `DailyLimit` 0 → always false; a new day starts again from its own `n`.
- `ImageGenerationOptions`: new `CloudflareProvider` = `"Cloudflare"`, `DailyLimit` 100, `Cloudflare` with defaults `BaseUrl` `"https://api.cloudflare.com/client/v4/"`, `ImageModel` `"@cf/black-forest-labs/flux-1-schnell"`, `Steps` 4, `UseTextModel` true, `TextModel` `"@cf/meta/llama-3.1-8b-instruct"`, `TimeoutSeconds` 60, `TextTimeoutSeconds` 15, `AccountId`/`ApiToken` null; `HasCredentials` true only when both are non-blank.
- `GenerateListingImageHandler` (constructor: listings, photos, categories, `IReportRepository`, `IImageGenerator` generator, `IFallbackImageGenerator` fallback, `IPhotoProcessor`, `IPhotoStorage`, `IUnitOfWork`, `IOptions<ImageGenerationOptions>`, `DailyImageLimit`, `TimeProvider`). Order:
  1. listing not found → `Listing.NotFound`;
  2. `CheckCanGenerate(listing, count, flagged)` where flagged = any pending report of the listing with `IsOpenSpamFlag` → that error; nothing generated, nothing counted (`DailyImageLimit` untouched), the repository count method not called. A member's pending report or a dismissed automatic report does not block.
  3. the prompt as before (category display name, or the key);
  4. Provider `Svg` → `generator` is called, no limit. Otherwise, when `NeedsStart(StartOfDay(now))`, `StartDay(day, await photos.CountModelImagesSinceAsync(day))`; then `TryUse()` true → `generator`, false → `fallback` (and `generator` not called);
  5. an image whose `Format` is not `Svg` → `IPhotoProcessor.Process(bytes)`: success → `CreateGenerated(listing, count, processed, now)` and two files saved (image `{id}.webp`, thumbnail `{id}.thumb.webp`, both `image/webp`, with the processor's bytes), one add, one commit, response with `ContentType` `image/webp` and `ThumbnailUrl` ending in `/thumbnail`; processing fails → `fallback` is called with the same prompt and its SVG is saved like before (one file, no thumbnail). A processed image that is empty → `Photo.Empty`, nothing saved.
  6. an SVG (from either generator) → saved as before. `CreateGenerated` failing → that error, nothing saved.
- `UploadPhotoHandler`: when it removes a generated photo after the commit it now also deletes its `ThumbnailFileName` file when there is one (an AI illustration); an SVG one has none and only its file is deleted.
- `PublishListingHandler` (new last constructor parameter `IImageGenerationQueue`): after a successful commit the listing id is enqueued **only when the spam detector did not flag it**; a flagged listing gets its automatic report and is not enqueued; nothing is enqueued on any failure (not found, not owner, category inactive, not a draft).
- `SimplePromptWriter.WriteAsync(prompt)` = `IllustrationPrompt.Simple(prompt.Title, prompt.Description, prompt.Category)`.

Files: `Domain/Photos/IllustrationPromptTests.cs` (new), `Domain/Photos/PhotoTests.cs`, `Domain/Reports/ReportTests.cs` (add), `Common/Images/DailyImageLimitTests.cs` (new), `Common/Images/ImageGenerationOptionsTests.cs` (new, or next to existing option tests), `Features/Photos/GenerateListingImage/GenerateListingImageHandlerTests.cs` (update the construction for the new parameters and add the new tests; keep every old test and assertion), `Features/Photos/UploadPhoto/UploadPhotoHandlerTests.cs` (add), `Features/Listings/PublishListing/PublishListingHandlerTests.cs` (update the construction, add the queue tests), `Infrastructure/Images/SimplePromptWriterTests.cs` (new). Follow the folder layout the test project already uses.

Fakes:
- `FakePhotoRepository`: implement `CountModelImagesSinceAsync(since)`: generated photos whose `ContentType` is not `image/svg+xml` and `CreatedAt >= since`; record `CountModelImagesCalls`.
- New `Fakes/FakeImageGenerationQueue.cs` (`IImageGenerationQueue`): `Enqueued` list; `ReadAllAsync` yields nothing; `Complete` sets a flag.
- New `Fakes/FakeFallbackImageGenerator.cs` (`IFallbackImageGenerator`): like `FakeImageGenerator` (fixed SVG by default, `Prompts` list).
- `FakeImageGenerator`: reuse; a test sets a JPEG `GeneratedImage` (bytes starting `FF D8 FF`, `PhotoFormat.Jpeg`) for the model path.
- Reuse `FakePhotoProcessor`, `FakeReportRepository` (an automatic report is `Report.CreateAutomatic(listingId, 0.9, now)`; a member report `Report.Create(...)`), `FakeSpamDetector`, `FixedTimeProvider`, `MovableTimeProvider` for the day change (`ManualTimeProvider` cannot move `GetUtcNow`).

Tests to add (besides the examples above):
- Handler: Svg provider never calls the count; Cloudflare provider with limit 2 → two calls go to `generator`, the third to `fallback`; the count of the repository starts the day (seed 2 model images made today and limit 2 → `fallback` at once; a model image of yesterday does not count); after the day changes (`ManualTimeProvider` past 00:00 UTC) `generator` is used again; the count is read once per day (second call does not call it again); limit 0 → `fallback`; flagged listing → `Photo.ListingFlaggedAsSpam`, both generators not called, no file, no commit; dismissed automatic report → an image is made; processing failure → fallback SVG saved; empty processed image → `Photo.Empty`.
- Never call a real API, never sleep.

Rules for this feature:
- Then run the tests with coverage as this skill says: `IllustrationPrompt.cs`, `Photo.cs`, `Report.cs`, `DailyImageLimit.cs`, `GenerateListingImageHandler.cs`, `UploadPhotoHandler.cs`, `PublishListingHandler.cs` and `SimplePromptWriter.cs` at 100% for lines and branches.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Model versions (Carina)

Production code (written by hand, read it before generating; commits 526cb1e and 179ea84, the migration):
- `Domain/ModelVersions/MlModel.cs`: `enum MlModel { Category, Spam }`; `MlModels.Parse(value)`: only an exact name, trimmed, case-insensitive; null, blank, numbers (`"0"`, `"1"`) and lists (`"Category,Spam"`) give null.
- `Domain/ModelVersions/ModelSettings.cs`: `ModelSettings(Threshold, MinConfidence)`, both `double?`; `None` has both null; `IsValid` when each one is null or within 0–1 (0 and 1 are valid).
- `Domain/ModelVersions/ModelVersion.cs`: `CreateBuiltIn(model, version, modelSha256, createdAt)` and `CreateTrained(TrainedModel, gateReasons)`. Checks, in this order: undefined model → `ModelVersion.ModelInvalid`; `version < 0` → `ModelVersion.VersionInvalid` (0 is valid); the model SHA is not 64 hex characters after trim → `ModelVersion.ModelShaInvalid`; then, for a trained version only: `RunId` empty → `RunEmpty`; `CreatedBy` empty → `CreatedByEmpty`; algorithm blank or longer than `MaxAlgorithmLength` (100) after trim → `AlgorithmInvalid`; `!Settings.IsValid` → `SettingsInvalid`; a negative row count → `RowCountInvalid`; the dataset SHA invalid → `DatasetShaInvalid`. All `Validation`. A BuiltIn version: `Status` `BuiltIn`, `Algorithm` `"built-in"`, `Settings` `None`, every trained field null. A trained version is `Accepted` when the gate reasons (trimmed, blanks dropped) are empty, otherwise `Rejected` with the reasons joined by `\n` and cut to `MaxGateReasonsLength` (4000). Both: a new `Id`, `CreatedAt` in UTC, the SHAs trimmed and lower case, never active on creation. `CheckCanActivate()`: `Rejected` → `ModelVersion.Rejected` (Validation), already active → `ModelVersion.AlreadyActive` (Conflict), otherwise null. `Activate(activatedBy, at)`: those errors, then `activatedBy == Guid.Empty` → `ModelVersion.ActivatedByEmpty`; `null` is the system. `Deactivate()` keeps `ActivatedAt` and `ActivatedBy`. `GateReasonList()`, `IsSha256(value)`.
- `Domain/ModelVersions/ModelArtifact.cs`: `Create(version, content)`: not `Accepted` → `ModelArtifact.NotAccepted`; empty → `ModelArtifact.Empty`; `Sha256Of(content)` (lower-case hex) different from `ModelSha256` → `ModelArtifact.ShaMismatch`.
- `Domain/ModelVersions/RetrainingRun.cs`: `Queue(requestedBy, at)` (`RequestedByEmpty`), then `Queued → Running` (`Start`, stage `Loading`, progress 0), `Running → Succeeded` (`Complete`, progress 100), `Running → Failed` (`Fail`), `Queued` or `Running → Interrupted` (`Interrupt`). Any other transition → Conflict `RetrainingRun.InvalidTransition`, message `"A {Status} run cannot become {target}."`, nothing changes. `ReportProgress(stage, progress)`: not `Running` → Conflict `RetrainingRun.NotRunning` (checked first); undefined stage → `RetrainingRun.StageInvalid`; the progress is clamped to 0–100 and never goes back (`Math.Max` with the current one). The error or reason is trimmed, blank → null, cut to `MaxErrorLength` (2000). Times in UTC.
- `Domain/TrainingExamples/TrainingExample.cs`: new `Price` = `listing.Price.Amount`, set on creation and on every successful relabel; a failed relabel keeps it.
- `Domain/Common/IUnitOfWork.cs`: new `ExecuteInTransactionAsync(work, ct)`; the default implementation only runs `work`.
- `Common/ML/IActiveModels.cs`: `ActiveVersionId(model)`, `CategoryMinConfidence`, `SpamThreshold`, `IsAvailable(version)`, `LoadAsync(version, ct)`. `SuggestCategoryHandler` now takes `IActiveModels` instead of `IOptions<CategorySuggestionOptions>` and compares with `CategoryMinConfidence` (`>=`).
- `Features/Admin/ModelVersions/GetModelVersions/GetModelVersionsHandler.cs`: query handler `(IModelVersionRepository, IActiveModels)`. Unknown model → NotFound `ModelVersion.UnknownModel` (`There is no versioned model '{model}'. Use Category or Spam.`). Otherwise the versions of that model, newest first, each `ModelVersionItem.From(v, activeModels.IsAvailable(v))` (Metrics parsed as JSON; blank or invalid JSON → null); `ActiveVersionId` = the version marked active (null when none); `LoadedVersionId` = `activeModels.ActiveVersionId(model)`.
- `Features/Admin/ModelVersions/ActivateModelVersion/ActivateModelVersionHandler.cs`: `(IModelVersionRepository, IAuditLogRepository, IActiveModels, IUnitOfWork, TimeProvider)`. Order: an unknown model (the version is not even looked up), an unknown id or a version of the other model → NotFound `ModelVersion.NotFound` (`Model version '{id}' was not found.`); the `CheckCanActivate` errors; `!IsAvailable` → Validation `ModelVersion.Unavailable` (`v{n} is a built-in model that is no longer shipped with the API, so it cannot be activated.`). Nothing is committed and nothing is audited on these. Then one `ExecuteInTransactionAsync`: the previous active version of the model is deactivated and committed first, then this one is activated (`AdminId`, now) with one audit entry (Admin, `ModelVersionActivated`, `ModelVersion`, target = the version id, details `"v{previous} -> v{new}"` or `"none -> v{new}"`) and committed. Only after that `LoadAsync`. When `LoadAsync` throws: with a previous version, a second transaction makes it active again (two more commits, a second audit entry on the previous version, `"v{new} -> v{previous} (restored: v{new} could not be loaded)"`, at the clock's time then); without one, the new version is deactivated and committed. The exception goes on in both cases. An empty `AdminId` makes `Activate` fail inside the transaction: `InvalidOperationException` with the message of `ModelVersion.ActivatedByEmpty`, no audit entry, no load.

Fakes (hand-written, in `Fakes/`):
- New `FakeActiveModels : IActiveModels`: settable `CategoryMinConfidence` and `SpamThreshold`; `Loaded` (`Dictionary<MlModel, Guid>`, read by `ActiveVersionId`); `UnavailableIds` (`IsAvailable` is false for them; calls counted in `IsAvailableCount`); `LoadAsync` records the version in `LoadedVersions`, calls `OnLoad` (an `Action<ModelVersion>` the test may set, to read the state at that moment or to move a `MovableTimeProvider`), then throws `LoadException` when it is set, otherwise sets `Loaded[version.Model]`.
- New `FakeModelVersionRepository`: `Items`, `Add`, `GetByIdAsync` (counted in `GetByIdCount`), `GetActiveAsync`, `GetByModelAsync` (that model only, newest version first, a snapshot).
- `FakeUnitOfWork`: implements `ExecuteInTransactionAsync` itself, counts it in `TransactionCount` and runs the work.

Update the existing tests (keep every test and assertion): `SuggestCategoryHandlerTests` builds the handler with `new FakeActiveModels { CategoryMinConfidence = minConfidence }` in its private helper instead of `Options.Create(...)`; nothing else changes, so the threshold tests keep their meaning.

Files: `Domain/ModelVersions/ModelVersionTests.cs`, `ModelSettingsTests.cs`, `MlModelsTests.cs`, `ModelArtifactTests.cs`, `RetrainingRunTests.cs`, `Domain/Common/UnitOfWorkTests.cs`, `Features/Admin/ModelVersions/GetModelVersions/GetModelVersionsHandlerTests.cs`, `Features/Admin/ModelVersions/ActivateModelVersion/ActivateModelVersionHandlerTests.cs` (new); `Domain/TrainingExamples/TrainingExampleTests.cs` (add).

Arrange: a fixed `Now`, fixed ids (`RunId`, `AdminId`), SHAs built with `new string('a', 64)`. A BuiltIn version is `ModelVersion.CreateBuiltIn(...).Value`, an Accepted one `CreateTrained(trained, [])`, a Rejected one `CreateTrained(trained, ["F1 too low"])` (arrays in `private static readonly` fields); vary a `TrainedModel` with `with`. An active version is made with `Activate(...)` before it is seeded. A run in a given status comes from one private helper with a `switch` expression over `Queue`, `Start`, `Complete`, `Fail` and `Interrupt`.

Tests to add:
- `ModelVersion`: both factories with every field; `CreatedAt` with a +02:00 offset stored in UTC; upper-case SHAs with spaces stored trimmed and lower case; version 0 accepted; every error with the exact type, code and message, and the order of the checks (the common checks before the trained ones, and each pair of neighbours); a 100-character algorithm with spaces accepted, 101 refused; thresholds 0 and 1 accepted, -0.1 and 1.1 refused; zero row counts accepted; gate reasons trimmed, blank ones dropped, only blanks → `Accepted`, longer than 4000 → cut; `Activate` by an Admin and by the system, on `BuiltIn` and `Accepted`; `Rejected`, `AlreadyActive` (the first activation kept), `ActivatedByEmpty`, and `Rejected` before `ActivatedByEmpty`, each changing nothing; `CheckCanActivate` for the four cases; `Deactivate` then `Activate` again; `GateReasonList`; `IsSha256` (null, upper case with spaces, 64 non-hex characters).
- `ModelSettings.IsValid` (`None`, the edges, each threshold outside 0–1); `MlModels.Parse` (`[Theory]` of names and non-names).
- `ModelArtifact`: `Sha256Of("abc")` is the known lower-case hex; success; an upper-case version SHA still matches; `BuiltIn` and `Rejected` → `NotAccepted`; empty → `Empty`; `NotAccepted` before `Empty`; other content → `ShaMismatch`.
- `RetrainingRun`: `Queue` with every field and two different ids; `RequestedByEmpty`; `IsOpen` for the five statuses; every valid transition with its fields; every invalid transition (`[Theory]` over the statuses for `Start`, `Complete`, `Fail` and `Interrupt`, and `NotRunning` for `ReportProgress`) with the exact message and nothing changed; progress up, never back, above 100 → 100, negative → stays 0; `StageInvalid`; `NotRunning` before `StageInvalid`; the error and the reason trimmed, blank → null, cut at 2000.
- `TrainingExample.Price`: set by both factories, replaced by `RelabelSpam` and `RelabelCategory` after a price change, kept by a failed relabel.
- The `IUnitOfWork` default: a private class in the test file that implements only `CommitAsync`; `ExecuteInTransactionAsync` called through the interface runs the work.
- `GetModelVersionsHandler`: an unknown model (`[Theory]` `"Price"`, `"1"`, `""`, `null`) with the exact message; no versions → empty, both ids null; the name in another case with spaces; versions seeded out of order and a version of the other model → only that model, newest first; `ActiveVersionId` and `LoadedVersionId` different; no active version but a loaded one; every field of an item (Metrics read as JSON); `Available` false for a stale BuiltIn version next to an available one; a BuiltIn item (no metrics, run or creator); a Rejected item with its reasons; Metrics that are not JSON or blank → null; the repository unchanged.
- `ActivateModelVersionHandler`: the success path (returns the id; the new version active with `ActivatedAt` `Now` and `AdminId`; the previous one inactive; `SaveCount` 2 and `TransactionCount` 1; exactly one audit entry with every field and `"v1 -> v2"`; the model loaded and swapped in the registry); the registry swapped only after the commit (read in `OnLoad`: `SaveCount` 2, the new version active, the previous inactive, one audit entry, `ActiveVersionId` still the previous one); no previous version → one commit and `"none -> v1"`; a rollback to an older version → `"v3 -> v1"`; the active version of the other model untouched; the model name in another case; an unknown model (`GetByIdCount` 0), an unknown id and a version of the other model → `NotFound`; `Rejected` (also when unavailable: `IsAvailableCount` 0); `AlreadyActive`; `Unavailable` with no commit, no transaction, no audit entry, no load and the previous version still active; the restore path in three tests (the exception goes on and the previous version is active again with `ActivatedAt` = the moved clock; two audit entries, the second on the previous version with the "restored" text; `SaveCount` 4, `TransactionCount` 2, the registry still on the previous version); no previous version and the load fails → the version deactivated, `SaveCount` 2, the exception goes on; an empty `AdminId` → `InvalidOperationException`, no audit entry, no load.

Rules for this feature:
- Every error assertion checks `Type`, `Code` and `Message`: compare the whole record with `result.Error.Should().Be(new Error(code, message, type))`. Tests of the order of the checks may check only the `Code`.
- Never use real time and never load a real model: `IActiveModels` is always `FakeActiveModels`.
- Assert the restore path with `await act.Should().ThrowAsync<...>()` (no `try/catch` in a test).
- `ActivateModelVersionEndpoint`, `GetModelVersionsEndpoint`, `ActiveModelRegistry`, `ModelVersionStartup`, `ShippedModels`, `VersionedModelLoader`, `MlModelsHealthCheck`, the EF Core repositories, the configurations and the migration are outside the unit target (integration tests).
- Equivalent mutants: two are marked in `src/` with `// Stryker disable once Equality` and the reason, and get no tests: `ModelVersion.CreateTrained` (`joined.Length > MaxGateReasonsLength` vs `>=`) and `RetrainingRun.Shorten` (`<=` vs `<` at `MaxErrorLength`); at exactly the limit, `text[..limit]` is the same string. The tests at exactly 4000 and 2000 characters stay, for the coverage. The run also found four String mutants of `Domain/Translations/ListingTranslation.cs` (`TargetLanguage`, `Title`, `SourceLanguage`, `SourceHash` = `string.Empty`), equivalent for the same reason as `Photo.cs`: `Create` always sets them and the private constructor is only used by EF Core; each is marked with `// Stryker disable once String : ...` above the property. A new mutant is marked only after looking for an input that kills it.
- Then run the tests with coverage as this skill says: every file in `Domain/ModelVersions/`, `IUnitOfWork.cs`, `TrainingExample.cs`, `GetModelVersionsHandler.cs`, `ActivateModelVersionHandler.cs` and `SuggestCategoryHandler.cs` at 100% lines and branches, and `dotnet stryker` at 100%.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Model retraining (Carina)

Production code (written by hand, read it before generating; commits cf2b55b and b7f46a8):
- `Domain/ModelVersions/QualityGate.cs`: `QualityGate(QualityGateTolerances)` keeps the instance in `Tolerances`. `EvaluateCategory(current, candidate)` and `EvaluateSpam(current, candidate)` return one reason per failed rule, in rule order, empty when the candidate passes; each call returns its own list (the two models are judged independently). Category, in order: `V.microAccuracy` >= current - `CategoryValidationMicroAccuracyDrop` (0.005, "the active version"); `V.macroF1` >= current - `CategoryValidationMacroF1Drop` (0.01); `V.accuracyAtMinConfidence` >= `CategoryMinAccuracyAtMinConfidence` (0.90, "the minimum", the current value is not used); `E.microAccuracy` >= current - `CategoryExternalMicroAccuracyDrop` (0.01); `V.microAccuracy` >= `CategoryMinValidationMicroAccuracy` (0.80, "the minimum"). Spam, in order: `V.auc` >= current - 0.005; `V.auc` >= 0.95; `V.f1AtThreshold` >= current - 0.01; `V.f1AtThreshold` >= 0.84; `E.falsePositives` <= current + `SpamExternalExtraFalsePositives` (0); `E.falseNegatives` <= current + `SpamExternalExtraFalseNegatives` (1); `E.f1AtThreshold` >= current - 0.02. A double rule passes when `value >= limit - 1e-9` (NaN never passes) and its reason is `"{metric} {value:0.000} < {limit:0.000} ({against})"` (invariant); an int rule fails when `value > limit`, with `"{metric} {value} > {limit} (the active version)"`.
- `Domain/ModelVersions/RetrainingEligibility.cs`: `ModelOf(kind)` (`Category`/`Spam`; an undefined kind → `ArgumentOutOfRangeException`, `ParamName` `kind`); `LastTrainedAt(versions)` = the newest `CreatedAt` of the versions with a `RunId` (Accepted or Rejected), null with only BuiltIn versions; `ChangedAt(example)` = `UpdatedAt ?? CreatedAt`; `Count(model, examples, lastTrainedAt)`: only that model's examples, `Total`, `New` (all when `lastTrainedAt` is null, otherwise `ChangedAt > lastTrainedAt`, strictly), `Since`, `PerLabel` ordered by label (ordinal). `ProblemsOf(count, minimums)`: `"{Model}: {New} new examples since the last retraining, at least {MinNewExamples} needed."`, then for Spam `"Spam: {n} 'spam' examples, at least {MinSpamPerLabel} needed."` and the same for `'not spam'` (in that order), for Category `"Category: {Total} examples, at least {MinCategoryExamples} needed."`. `Problems(counts, minimums)` = every model's problems, in model order.
- `Domain/ModelVersions/ModelFeedbackCounts.cs`: `ModelFeedbackCounts(Total, New, Train, Holdout, PerLabel, Trained, SkipReason)`; `Domain/ModelVersions/RetrainingExampleCounts.cs`: `RetrainingExampleCounts(Category, Spam, FeedbackWeight)`: `For(model)` (undefined → `ArgumentOutOfRangeException`, `ParamName` `model`); `TrainedModels` (model order) is `[JsonIgnore]`; `ToJson()` uses the web defaults (camelCase, dictionary keys unchanged, null values left out); `FromJson(text)`: null, blank, not JSON, another shape or `"null"` → null; a `trainedModels` property in the text is ignored.
- `Domain/ModelVersions/RetrainingRun.cs` (new parts): `OneOpenIndexName` (`IX_RetrainingRuns_OneOpen`); `FailBeforeStart(error, finishedAt)`: only `Queued` → `Failed` (error trimmed, blank → null, cut to 2000; `FinishedAt` in UTC; `StartedAt` stays null); any other status → Conflict `RetrainingRun.InvalidTransition` `"A {Status} run cannot become Failed."`. `QueuedTooLongMessage(timeout)` / `RunningTooLongMessage(timeout)` show the total minutes (`0` format, invariant). `IsQueuedLongerThan(timeout, now)`: `Queued` and `now - RequestedAt > timeout` (strictly); `IsRunningLongerThan(timeout, now)`: `Running` and `now - StartedAt > timeout` (strictly, counted from the start, not from the request).
- `Domain/Common/UniqueConstraintException.cs`: `ConstraintName`, the inner exception, message `"A unique constraint was violated ({name ?? "unknown"})."`.
- `Features/Admin/Retraining/StartRetraining/StartRetrainingHandler.cs`: `(IRetrainingRunRepository, ITrainingExampleRepository, IModelVersionRepository, IRetrainingExecutor, IAuditLogRepository, IUnitOfWork, IOptions<RetrainingOptions>, TimeProvider)`. Order: `executor.Unavailable()` not null → that error (503 `Retraining.Disabled`), nothing read. An open run that is not a `Queued` run older than `QueuedTimeout` → Conflict `Retraining.AlreadyRunning` (`"Retraining run '{id}' is still queued or running; wait for it to finish."`); a stale `Queued` run is `FailBeforeStart(QueuedTooLongMessage)` and committed **before** the next checks. Then the counts per model (`LastTrainedAt` from that model's own versions) and `ProblemsOf` with `settings.Minimums`: only when **every** model has problems → Validation `Retraining.NotEnoughExamples` (`"No model has enough feedback to be retrained. "` + all the problems joined with a space, Category first). Then `RetrainingRun.Queue` (an empty `AdminId` → `RetrainingRun.RequestedByEmpty`, nothing saved), `Add`, one audit entry (Admin, `ModelRetrainingStarted`, `RetrainingRun`, target = the run id, details `"Category: {new} new of {total}; Spam: {new} new of {total} ({label} {n}, ...); executor {Executor}"` with `", skipped"` after a model that has problems), one commit. A `UniqueConstraintException` with `ConstraintName == RetrainingRun.OneOpenIndexName` → Conflict `Retraining.AlreadyRunning` with `"Another retraining run was started at the same moment; wait for it to finish."`; any other exception goes on. Only after the commit `DispatchAsync(run.Id, CancellationToken.None)`; a failure → `FailBeforeStart(error.Message, the clock's time then)`, a second commit, and the dispatch error is returned.
- `Features/Admin/Retraining/GetRetrainingRuns/GetRetrainingRunsHandler.cs`: `Page` < 1 → Validation `Retraining.InvalidPage` (`"Page must be at least 1."`); `PageSize` < 1 or > `MaxPageSize` (100) → `Retraining.InvalidPageSize` (`"Page size must be between 1 and 100."`); the repository is not asked on an error. Then one `GetPageAsync` (newest `RequestedAt` first, then `Id`), `TotalPages` = ceiling (0 when empty), each item `RetrainingRunItem.From(run)` with `Versions` null.
- `Features/Admin/Retraining/GetRetrainingRun/GetRetrainingRunHandler.cs`: unknown id → NotFound `Retraining.RunNotFound` (`"Retraining run '{id}' was not found."`); otherwise the item with `Versions` = the versions whose `RunId` is this run, Category first then Spam, **only when the run is `Succeeded`** (empty for every other status), each `RetrainingRunVersion.From(v)` (status, `IsActive`, settings, `GateReasonList()`). `Models` comes from `ExampleCounts` (empty when it is null or not that shape); `ExampleCounts` is the parsed JSON (null when blank or not JSON).

Fakes (hand-written, in `Fakes/`):
- New `FakeRetrainingRunRepository : IRetrainingRunRepository`: `Items`, `Add` (counted in `AddCount`), `GetByIdAsync`, `GetOpenAsync` (the first `IsOpen` item, counted in `GetOpenCount`), `GetPageAsync` ordered and paged like `EfRetrainingRunRepository`, with `PageCount`, `LastPage`, `LastPageSize`.
- New `FakeRetrainingExecutor : IRetrainingExecutor`: `UnavailableError` (returned by `Unavailable()`), `DispatchError` (when set, `DispatchAsync` fails with it), `OnDispatch` (an `Action<Guid>` called first, to read the state at that moment or to move a `MovableTimeProvider`), `Dispatched` (the run ids), `LastToken`.
- `FakeUnitOfWork`: new `CommitException`; when set, `CommitAsync` throws it and `SaveCount` does not change (the only way to reach the `UniqueConstraintException` branch).
- Reuse `FakeTrainingExampleRepository`, `FakeModelVersionRepository`, `FakeAuditLogRepository`, `MovableTimeProvider`. The options are `Options.Create(new RetrainingOptions { ... })` with small minimums (for example 2, 1 and 2), so a few examples are enough.

Files: `Domain/ModelVersions/QualityGateTests.cs`, `RetrainingEligibilityTests.cs`, `RetrainingExampleCountsTests.cs`, `Domain/Common/UniqueConstraintExceptionTests.cs`, `Features/Admin/Retraining/StartRetraining/StartRetrainingHandlerTests.cs`, `Features/Admin/Retraining/GetRetrainingRuns/GetRetrainingRunsHandlerTests.cs`, `Features/Admin/Retraining/GetRetrainingRun/GetRetrainingRunHandlerTests.cs` (new); `Domain/ModelVersions/RetrainingRunTests.cs` (add; keep every existing test).

Tests to add:
- `QualityGate`: the default tolerances; for **every** rule of both models three cases: passing (the candidate equal to or better than the active version), exactly at the limit (passes) and just past it (fails) with the exact reason text; the "minimum" rules tested with an active version low enough that only the absolute rule fails; every rule failing at once → every reason in rule order; a value 1e-10 and exactly 1e-9 below a limit passes, 1e-8 below fails; NaN fails (`NaN` in the text); custom tolerances are used; Category failing and Spam passing with one gate (and the reverse) → only that model has reasons.
- `RetrainingEligibility`: `ModelOf` for both kinds and an undefined one; `LastTrainedAt` (no versions, only BuiltIn, the newest of Accepted and Rejected, a newer BuiltIn ignored); `ChangedAt` with and without a relabel; `Count` (only that model; null `lastTrainedAt` → all new; an example exactly at `lastTrainedAt` is not new and one second later is; created before but relabelled after → new; `PerLabel` keys ordered when seeded out of order); `ProblemsOf` for every rule at the minimum and one below, the order of the problems, the Spam label rules not applied to Category, an undefined model (only the new-examples rule), zero minimums; `Problems` in model order.
- `RetrainingExampleCounts`: `For`, `TrainedModels` (both, one, none), the exact `ToJson` text, no `trainedModels` in the JSON, the round trip, the invalid inputs of `FromJson`.
- `RetrainingRun`: `FailBeforeStart` (every field, blank error, cut at 2000, `[Theory]` over the other statuses with the exact message and nothing changed, a run failed before start cannot start); the two messages (15, 90 and 120 minutes); `OneOpenIndexName`; `IsQueuedLongerThan` and `IsRunningLongerThan` exactly at the timeout (false), one second after (true), the other statuses long after (false), Running counted from `StartedAt`.
- `StartRetrainingHandler`: success (the run id returned; the run `Queued` with `RequestedBy` and `RequestedAt`; `SaveCount` 1; the audit entry with every field and the exact details, for `InProcess` and `GitHubActions`; dispatched once, after the commit, with `CancellationToken.None`); only one model qualifies (each one) → success with `", skipped"`; a model retrained after its examples → its `New` is 0 and it is skipped, while the other model's history does not count; both retrained → 400; the 400 with the exact message and nothing saved, audited or dispatched; 503 `Disabled` (nothing read, a stale run untouched); 409 for a `Running` run (also one older than the queued timeout) and for a `Queued` run exactly at the timeout; a stale `Queued` run (timeout + 1 s, and a configured timeout) → `Failed` with the message and `FinishedAt` = `Now`, then the new run (`SaveCount` 2); a stale run with not enough feedback → still failed and committed, then the 400; an empty `AdminId`; the `UniqueConstraintException` race (409 without an id, no dispatch); another constraint, a null constraint name and another exception go on (no dispatch); `DispatchFailed` (the error returned; the run `Failed` with the message at the moved clock; `SaveCount` 2; the start still audited).
- `GetRetrainingRunsHandler`: the default query; newest first (expected order built from the arranged runs), ties by `Id`; page 2 of size 2 over 5 runs (`TotalPages` 3), 4 runs (`TotalPages` 2), a page past the end; `PageSize` 1 and 100; `Page` 0 and -1, `PageSize` 0, -1 and 101 with the exact message and `PageCount` 0; `Page` checked first; every field of a Running item with counts, its `Models`, `Versions` null; a Queued item; the repository unchanged.
- `GetRetrainingRunHandler`: not found (exact message); a Queued run (every field, empty `Models` and `Versions`); a Running run with Spam skipped (`Models` with the reason); a Running and a Failed run with versions of their id → no versions; a Succeeded run → its Category (Accepted, settings) and Spam (Rejected, gate reasons) versions in model order; versions of other runs and BuiltIn versions not shown; an activated version shown active; counts that are not JSON or another JSON shape; the repositories unchanged.

Rules for this feature:
- Every error assertion checks `Type`, `Code` and `Message`: compare the whole record with `result.Error.Should().Be(new Error(code, message, type))`. Tests of the order of the checks may check only the `Code`.
- Gate metrics and limits are literals chosen so that the expected text is exact (`0.845`, `0.790`); never build the expected reason with the gate's format string.
- Never use real time: the handler gets a `MovableTimeProvider`; examples, versions and runs are built through the domain (`TrainingExample.ForSpamDecision`/`ForCategoryChoice`, `ModelVersion.CreateTrained`/`CreateBuiltIn`, `RetrainingRun.Queue`/`Start`/`Complete`/`Fail`/`FailBeforeStart`), never by reflection. A relabel uses the **same** listing as the example (another listing gives `TrainingExample.KindMismatch` and changes nothing).
- `ModelRetrainer`, `RetrainingRunner`, `RetrainingMetrics`, the executors, `InProcessRetrainingService`, `RetrainingRunWatchdog`, `TrainingThread`, `ModelBytes`, the EF Core repository, the endpoints, `RetrainingOptions` and the retrainer console are outside the unit target (integration tests).
- Equivalent mutant: one is marked in `src/` with `// Stryker disable once Block` and the reason, and gets no test: the body of the `catch (JsonException)` block of `RetrainingExampleCounts.FromJson`. Stryker replaces a removed block of a method that returns a value with `return default;`, which is the same `null`. The invalid-JSON tests stay, for the coverage. The `>=` of `QualityGate.AtLeast` is not equivalent: it is killed by a value of exactly `limit - 1e-9` (passes) next to one of `limit - 1e-8` (fails). A new mutant is marked only after looking for an input that kills it.
- Then run the tests with coverage as this skill says: `QualityGate.cs`, `QualityGateTolerances.cs`, `CategoryGateMetrics.cs`, `SpamGateMetrics.cs`, `RetrainingEligibility.cs`, `RetrainingMinimums.cs`, `ModelExampleCount.cs`, `RetrainingExampleCounts.cs`, `ModelFeedbackCounts.cs`, `RetrainingRun.cs`, `UniqueConstraintException.cs` and the three handlers at 100% lines and branches, and `dotnet stryker` at 100%.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Admin dashboard (Carina)

Production code (written by hand, read it before generating; commit 9557645):
- `Features/Admin/Dashboard/GetDashboard/GetDashboardHandler.cs`: query handler `(IDashboardStatsReader, IModelVersionRepository, IRetrainingRunRepository, IRequestMetricsSummary, HealthCheckService, TimeProvider)`, no `IUnitOfWork`. `GetDashboardQuery(Period)`: `Today` = `"today"`, `SevenDays` = `"7d"`, `ThirtyDays` = `"30d"`, `DefaultPeriod` = `"7d"`. A null or empty `Period` is `"7d"`; any other text that is not exactly one of the three (ordinal, so `"7D"`, `"Today"`, `" 7d"` and `" "` are refused) → Validation `Dashboard.InvalidPeriod` with the message `"Period '{period}' is not valid; use one of: today, 7d, 30d."`, and nothing is read (no stats, no runs, no health check, no request totals).
- The window is in UTC: `To` = `GetUtcNow()`, `From` = 00:00 UTC of the UTC day of `To`, minus 0 (today), 6 (7d) or 29 (30d) days, offset zero. `IDashboardStatsReader.ReadAsync(period, From, To)` is called once with the period name. A clock with a non-zero offset uses its UTC day (01:30 at +03:00 is the day before).
- Every number of `DashboardCounts` is copied to the response (listings by status, new, promoted; members; reports; messages; trade with `SalesTotal`; payments with `Collected` per currency; reviews). `GeneratedAt` is the reader's (the cached moment), not `To`. `AverageRating` is passed through as it is: the rounding to 2 decimals and the `null` for no review are done by `EfDashboardStatsReader` (integration tests).
- `Ml.ActiveVersions`: one item per model (in `MlModel` order: `Category`, then `Spam`) that has an active version (`GetActiveAsync`), with `Model`, `Version`, `Status`, `ActivatedAt`; a model without one is left out. `Ml.LastRetraining`: the first item of `GetPageAsync(1, 1)` (the newest request) with `Id`, `Status`, `Stage`, `Progress`, `RequestedAt`, `FinishedAt`, or null when there is no run.
- `System`: `Health` = `HealthReport.Status`; `Checks` = the report entries ordered by name (ordinal: `"Zeta"` before `"alpha"`) with their status; `RequestsSinceStart` and `ErrorsSinceStart` from `IRequestMetricsSummary.Read()`; `ErrorRate` = 0 when there was no request, otherwise `Math.Round(errors / requests, 4)`.
- `Infrastructure/Observability/RequestMetricsSummary.cs`: adds up `Requests` and `Errors` of every route of one `MetricsRegistry.Snapshot()`. Pure logic: tested here with a real `MetricsRegistry` and `ManualTimeProvider`, but it is not in the report filter (adding it would change the list of exclusions that the README copies); its coverage is reported separately and stays 100%.
- `Infrastructure/Persistence/CachedDashboardStatsReader.cs` takes the concrete `EfDashboardStatsReader` (a `CampusMarketDbContext`), so it cannot get a fake inner reader: the cache (second call from the cache, one key per period, expiry after 30 s) is tested by the integration-testing skill, never here with EF Core or reflection.

Fakes (hand-written, in `Fakes/`):
- `FakeDashboardStatsReader : IDashboardStatsReader`: returns `Counts` (settable; by default every number 0, `Collected` empty, `AverageRating` null) and records every call in `Calls` (`period`, `from`, `now`).
- `FakeRequestMetricsSummary : IRequestMetricsSummary`: returns `Totals` (default `(0, 0)`), counts `ReadCount`.
- `FakeHealthCheckService : HealthCheckService`: overrides the abstract `CheckHealthAsync(predicate, ct)`, returns `Report` (default: no entries, so `Healthy`), counts `CheckCount`. Build reports with `new HealthReport(entries, TimeSpan.Zero)`, so the overall status is computed from the entries like the real service does.
- Reuse `FakeModelVersionRepository`, `FakeRetrainingRunRepository` (its `LastPage` and `LastPageSize`) and `FixedTimeProvider`.

Files: `Features/Admin/Dashboard/GetDashboard/GetDashboardHandlerTests.cs`, `Infrastructure/Observability/RequestMetricsSummaryTests.cs` (new).

Arrange: a fixed `Now` (`2026-03-15 14:30 UTC`), a `GeneratedAt` different from it; active versions through the domain (`CreateTrained` / `CreateBuiltIn`, then `Activate`), runs through `RetrainingRun.Queue`, `Start`, `ReportProgress`, `Complete`.

Tests to add:
- Period: `null` and `""` → `"7d"`; `today`, `7d`, `30d` → the exact `From` (`2026-03-15`, `2026-03-09`, `2026-02-14` at 00:00 UTC), `To` = `Now`, and the reader called once with `(period, From, Now)`; the clock exactly at 00:00 UTC (`From` = `To`), at 23:59:59 UTC, with a +03:00 offset (the UTC day, `From.Offset` zero), and `30d` across the year end; `[Theory]` `"7D"`, `"Today"`, `"30D"`, `"1d"`, `"week"`, `" 7d"`, `" "` → the whole `Error` record and nothing read.
- Mapping: every number with distinct values (records compared with `Be`, `Collected` with `Equal`); `GeneratedAt` from the reader; no review → `AverageRating` null; `4.333333` passed through unrounded; nothing collected → empty.
- ML: no active version (a non-active one seeded) and no run → empty list and null; both models active, seeded Spam first and with a non-active Spam version → Category then Spam with every field; only Spam active → only Spam; a Running run with a stage and progress → every field, `FinishedAt` null; two runs → the newest request, `GetPageAsync(1, 1)`.
- System: all healthy, one degraded, one unhealthy → the overall status and the checks by name; names in different case → ordinal order; no checks → `Healthy` and empty; no request → rate 0; `(200, 5)` → 0.025; `[Theory]` `(3, 1)` 0.3333, `(3, 2)` 0.6667, `(7, 7)` 1, `(10, 0)` 0, `(30000, 1)` 0, `(15000, 1)` 0.0001.
- `RequestMetricsSummary`: nothing recorded → `(0, 0)`; two routes with 2xx, 4xx and 5xx → the sums; only 4xx (400, 499) → no errors; a second `Read` after more requests → the new totals.

Rules for this feature:
- Every error assertion compares the whole record: `result.Error.Should().Be(new Error(code, message, type))`.
- Never use real time: the window comes only from `FixedTimeProvider`.
- Never run a real health check, never use EF Core, `IMemoryCache` with a database reader, or reflection.
- Avoid error rates at an exact midpoint of the 4th decimal (`1/20000`): `Math.Round` uses banker's rounding and the double is not exact, so such a value tests the floating-point representation, not the handler.
- Then run the tests with coverage as this skill says: `GetDashboardHandler.cs` at 100% lines and branches (also `RequestMetricsSummary.cs`, outside the report), and `dotnet stryker` at 100%.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Live review fixes (Diana)

Production code (written by hand, read it before generating):
- `Domain/Conversations/Conversation.cs`: new `Open(buyerId, listing, now)`, a conversation without a message. `Start` calls it, then sends the first message.
- `Features/Offers/MakeOffer/MakeOfferHandler.cs`: a new conversation is opened with `Conversation.Open`; no "Am făcut o ofertă de X lei." message any more. The `OfferReceived` notification (amount as `0.##`) is unchanged.
- `Features/Conversations/GetMyConversations/`: `MyConversationItem.LastMessage` and `LastMessageSenderId` are nullable. They are null and `LastMessageIsSuspicious` is false for a conversation with no message.
- Unchanged and already tested: `ConfirmSale` completes the reservation, so the buyer can review (`Review.Create`).

Tests (keep the existing ones):
- `Domain/Conversations/ConversationTests.cs` for `Open`:
  - An active listing gives success with every field, `Messages` empty and both read marks 0.
  - A reserved listing gives success.
  - Order: `Guid.Empty` on a draft gives `Conversation.BuyerEmpty`; the seller on a draft gives `Conversation.OwnListing`; a sold listing gives `Conversation.ListingNotAvailable`. Check `Type`, `Code` and `Message` each time.
- `MakeOfferHandlerTests`:
  - The success theory (120 and 99.5) asserts `conversation.Messages.Should().BeEmpty()`, plus the offer and the notification text (`"Ana Pop offered 99.5 lei for Algebra book"`: still no trailing zero).
  - A separate test checks that the opened conversation has no message and has `CreatedAt` and `LastMessageAt` equal to `Now`.
  - Never assert on a Romanian offer message again.
- `GetMyConversationsHandlerTests`: a conversation from `Conversation.Open` gives one item with `LastMessage` null, `LastMessageSenderId` null, `LastMessageIsSuspicious` false, `MessageCount` 0, `UnreadCount` 0 and `LastMessageAt` equal to the open time.

Background services stop normally (SonarCloud fix): `ImageGenerationService`, `ListingIndexService` and `TranslationService` read their queue with `.WithCancellation(stoppingToken)` and catch the `OperationCanceledException` of the stop (`when (stoppingToken.IsCancellationRequested)`), so stopping still ends the task normally.
- `Infrastructure/Background/BackgroundServiceStopTests.cs`: for `ImageGenerationService` (a `ServiceCollection` with `FakeListingRepository` and `FakeReportRepository`, a real `ImageGenerationQueue` with `Enabled = true`) and for `ListingIndexService` (an `ITextEmbedder` stub in the provider, a real `ListingIndexSignal`, a no-op `IOutputCacheStore`, no `ListingIndexer`: wait for the error log of the first pass, so the loop is waiting): `StartAsync`, then `StopAsync` → `ExecuteTask!.IsCompletedSuccessfully` is true. The existing `TranslationService` stop test checks the same.

## Feature: ML model catalog (Carina)

Production code (written by hand, read it before generating; commit 34181b2):
- `Common/ML/IMlModelCatalog.cs`: `GetModelsAsync(ct)` returns `MlModelStatus(Key, File, Loaded, Retrainable, Algorithm, TrainedAt, Metrics)`, one per model, always in the same order: `Category`, `Spam`, `MessageSpam`, `PriceRegression`, `SimilarListings`, `PhotoCategory`, `SemanticSearch` (`MlModelKeys`). `Retrainable` is true only for `Category` and `Spam`. A missing or unreadable metadata file gives `Algorithm` null, `TrainedAt` null and `Metrics` empty, never an exception.
- `Features/Admin/ModelCatalog/GetMlModels/GetMlModelsHandler.cs`: query handler with only `IMlModelCatalog` (no `IUnitOfWork`). It calls the catalog once and maps every model to `MlModelItem` (the same seven fields) and every metric to `MlModelMetricItem(Name, Value)`, **keeping the catalog's order** (it never sorts or filters). It never fails.
- `Infrastructure/ML/RegisteredOnnxModel.cs`: a marker `RegisteredOnnxModel(Key)`, added as a singleton instance only when the real ONNX service is the one registered: `AddCampusMarketMl` adds `PhotoCategory` when `IPhotoCategorySuggester` is `ClipPhotoCategorySuggester`; `AddCampusMarketSearch` adds `SemanticSearch` when `ITextEmbedder` is `GemmaTextEmbedder`. A service registered earlier (`TryAdd` keeps it) gets no marker. `AddCampusMarketMl` also registers `IMlModelCatalog` → `MlModelCatalog`, singleton.

New fake `Fakes/FakeMlModelCatalog.cs` (hand-written): `Models` (`List<MlModelStatus>`, returned in that order as a snapshot), `CallCount`, `LastToken`.

Files: `Features/Admin/ModelCatalog/GetMlModels/GetMlModelsHandlerTests.cs` (new); `Infrastructure/Search/SearchServiceCollectionExtensionsTests.cs` and `Infrastructure/ML/PhotoCategoryRegistrationTests.cs` (add; keep every existing test).

Tests to add:
- `GetMlModelsHandler`:
  - the seven models as the catalog lists them → seven items with the keys in that exact order (`Equal`, a `private static readonly string[]`);
  - models seeded in another order → the same order back (the handler does not sort);
  - only `Category` and `Spam` have `Retrainable` true;
  - a model with metadata → every field of the item, the metrics in their order with name and value;
  - a loaded model → `Loaded` true; a model that is not loaded → still listed, `Loaded` false;
  - a model without metadata (an ONNX model) → `Algorithm` null, `TrainedAt` null, `Metrics` empty;
  - no models → empty `Items`;
  - the catalog is asked once, with the token of the call, and its models are unchanged.
- Registration: the `SemanticSearch` marker (singleton, `ImplementationInstance` = `new RegisteredOnnxModel(MlModelKeys.SemanticSearch)`) with Gemma; none without an embedder; none when an `ITextEmbedder` was registered before (a private `KeptEmbedder` in the test file), even with the three files. The same three cases for `PhotoCategory` with CLIP, and `IMlModelCatalog` registered as a `MlModelCatalog` singleton.

Rules for this feature:
- `MlModelCatalog` reads files under `AppContext.BaseDirectory` and the real registries: it is in `Infrastructure/`, outside the unit target (the list of exclusions does not change), and is covered by the integration-testing skill. Do not test it here with real files or reflection.
- The handler has no failure branch: never invent an error test for it.
- Never use real time: `TrainedAt` is a fixed `DateTimeOffset`.
- Then run the tests with coverage as this skill says: `GetMlModelsHandler.cs` at 100% lines and branches (also `SearchServiceCollectionExtensions.cs` and `RegisteredOnnxModel.cs`, outside the report), and `dotnet stryker` at 100%.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: OWASP data exposure fixes (Carina)

Production code (written by hand, read it before generating; commit 8300322):
- `Domain/Listings/Listing.cs`: `IsVisibleTo(requesterId, isAdmin)` is now false for a `Draft` **and** for a `Hidden` listing, unless the requester is the seller or `isAdmin` is true (a `null` requester never sees them). `Active`, `Reserved`, `Sold` and `Expired` stay visible to everyone.
- `Features/Members/GetMemberById/GetMemberByIdHandler.cs`: `GetMemberByIdQuery(Id, RequesterId = null, IsAdmin = false)`. Unknown id → NotFound `Member.NotFound` (`Member '<id>' was not found.`), for everyone. Otherwise `GetMemberByIdResponse(Id, Name, Email, CreatedAt)`, where `Email` is the member's email only when `IsAdmin` is true or `RequesterId == member.Id`; for another member and for an anonymous caller it is `null` (the JSON leaves it out, tested by the integration tests).
- `Features/Listings/GetSimilarListings/GetSimilarListingsHandler.cs`: `GetSimilarListingsQuery(Id, ViewerId = null, Lang = null, IsAdmin = false)`. A target that is not `IsVisibleTo(ViewerId, IsAdmin)` gives the same `Listing.NotFound` as an unknown id, and the finder is not called. The candidates do not change (only `Active` listings).
- `GetMembersEndpoint` is Admin only (`RequireAuthorization("Admin")`): an endpoint rule, tested by the integration tests, not here.

Update the existing tests (keep every test, name and assertion):
- `GetMemberByIdHandlerTests.Given_ExistingMember_When_Handling_Then_ReturnsResponseMatchingEntity`: the query sends the member's own id as `RequesterId`, so it still expects the email.
- `GetSimilarListingsHandlerTests.Given_DraftTargetAndThreeActiveListings_When_Handling_Then_FinderGetsTargetTextAndOnlyActiveCandidates`: the query sends `SellerId` as `ViewerId` (the seller may look at their own draft), so it still checks the finder's input.

Tests to add:
- `Domain/Listings/ListingTests.cs`, next to the draft visibility tests: a `Hidden` listing (`Publish`, then `Hide`) is visible to the seller and to an Admin, not visible to another member and to an anonymous caller; `[Theory]` over `Active`, `Reserved`, `Sold`, `Expired` → visible to an anonymous caller and to another member.
- `GetMemberByIdHandlerTests`: the member themself → the email; an Admin (another id, `IsAdmin` true) → the email; another member → the whole response compared with `Be(new GetMemberByIdResponse(id, name, null, createdAt))`, and the stored member still has its email; anonymous (no `RequesterId`) → `Email` null; an unknown id asked by an Admin → still `Member.NotFound`.
- `GetSimilarListingsHandlerTests`: one private helper builds a `Draft` or a `Hidden` target, and one shared arrange seeds it with one `Active` candidate. `[Theory]` over `Draft` and `Hidden`: the seller → success with the candidate, finder called once; an Admin (`IsAdmin: true`, another id) → success; another member → `Listing.NotFound` (whole `Error` record), finder `CallCount` 0; anonymous → the same. An `Active` target asked anonymously → success. The repository is unchanged after every call.

Rules for this feature:
- Fixed ids (`SellerId`, `OtherMemberId`, `AdminId`) and a fixed `Now`; never real time. Build hidden listings through the domain (`Publish`, `Hide`), never by reflection.
- Never assert on a status code or on the JSON in a unit test: the left-out `email` property and the Admin-only member list belong to the integration-testing skill.
- Then run the tests with coverage as this skill says: `Listing.cs`, `GetSimilarListingsHandler.cs` and `GetMemberByIdHandler.cs` at 100% lines and branches, and `dotnet stryker` (on these three files) at 100%.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Profile picture (Diana)

Production code: `Domain/Members/Member.cs` (`AvatarId`, `SetAvatar`, `RemoveAvatar`, `AvatarFileName`, `AvatarThumbnailFileName`), `Features/Members/UploadMyAvatar/`, `DeleteMyAvatar/`, `GetAvatarFile/`, `AvatarUrls.cs`, `DeleteMember` (removes the picture files; it now takes `IPhotoStorage`). Responses with new avatar fields: member, profile, conversation and review responses.

Tests (`Features/Members/AvatarHandlerTests.cs`, fakes `FakeMemberRepository`, `FakePhotoStorage`, `FakePhotoProcessor`, `FakeUnitOfWork`):
- Upload: success with and without an old picture (new files, old files gone, one save); unknown member; empty, GIF and too large file (processor not called); processor failure and storage failure keep the old picture.
- Remove: success, no picture (no save), unknown member.
- File: image and thumbnail streams, redirect for public storage, 404 for unknown member, old avatar id and missing file.
- Deleting a member removes the picture files; a review item has the reviewer's name and avatar URL (null when the reviewer is not found).

## Feature: Member search (Anca)

Production code (written by hand, read it before generating): `Domain/Members/MemberSearchFilter.cs` (`MemberSearchFilter(Text, MatchEmail, ExcludedIds, Sort)`), `Domain/Members/MemberSort.cs` (enum `MemberSort` `NameAsc`, `NameDesc`, `Newest`, `Oldest`), `Domain/Members/IMemberRepository.cs` (new `SearchAsync(filter, page, pageSize, ct)` → `(Items, TotalCount)`), `Features/Members/GetMembers/` (query, request, response, handler, endpoint). `EfMemberRepository.SearchAsync` runs in PostgreSQL (`ILIKE`), so it belongs to the integration-testing skill, not here.

What the handler does (`GetMembersHandler(IMemberRepository, IMemberBlockRepository, TimeProvider)`):
- `GetMembersQuery(ViewerId, IsAdmin, Q = null, Page = 1, PageSize = 20, Sort = null)`. Checks, in this order, each a `Validation` error: `Page < 1` → `Members.InvalidPage`; `PageSize` outside 1..`MaxPageSize` (100) → `Members.InvalidPageSize`; `Q` longer than `MaxQueryLength` (100) **after trim** → `Members.QueryTooLong`; `Sort` not a key of `GetMembersQuery.Sorts` (`name`, `name_desc`, `newest`, `oldest`, exact case) → `Members.InvalidSort`. On an error the repositories are not called.
- A member (`IsAdmin` false): `ExcludedIds` = the members suspended now (`GetSuspendedIdsAsync(now)`) plus the members the viewer blocked (`GetBlockedIdsAsync(ViewerId)`); `MatchEmail` false; every item has `Email` null.
- An Admin: `ExcludedIds` empty (the block repository is not used), `MatchEmail` true, every item has the email.
- `Text`: `Q` trimmed; `null` when `Q` is null, empty or only spaces. `Sort` null → `MemberSort.NameAsc`, otherwise the mapped value.
- The response: `GetMembersResponse(Items, Count, TotalCount, Page, PageSize, TotalPages)`; `Count` = items on this page, `TotalCount` from the repository, `TotalPages` = ceiling(`TotalCount` / `PageSize`) (0 when nothing matches). Each item: `GetMembersItem(Id, Name, Email, AvatarUrl, MemberSince)`, `AvatarUrl` from `AvatarUrls.For`, `MemberSince` = `CreatedAt`.

Fakes:
- `FakeMemberRepository` gets `SearchAsync`, implemented in memory like the real one: leave out `ExcludedIds`; when `Text` is set, keep the members whose name contains it (`OrdinalIgnoreCase`), or whose email contains it when `MatchEmail` is true; sort by the `Sort` (name, then `Id`; `Newest`/`Oldest` by `CreatedAt`, then `Id`); count, then skip/take the page. It also records `LastSearchFilter`, `LastSearchPage`, `LastSearchPageSize` and `SearchCount`, so a test can check what the handler sent. Keep every existing member of the fake unchanged.
- `FakeMemberBlockRepository` exists; add a call counter for `GetBlockedIdsAsync` only if it has none and a test needs it.

Update the existing tests: `GetMembersHandlerTests` builds the handler with the new constructor and query (one private `BuildHandler` helper, not a copied constructor call per test, rule 14). Keep the two existing tests and their names; send an Admin query, so the emails are still in the result.

Tests to add (`Features/Members/GetMembers/GetMembersHandlerTests.cs`):
- Each validation error with its whole `Error` record, at the boundaries: page 0 and 1, page size 0, 1, 100 and 101, a `Q` of 101 characters and one of 100 characters with spaces around (valid), an unknown sort and `"Name"` (wrong case). `SearchCount` 0 on an error.
- A member: a suspended member and a member the viewer blocked are left out (the filter's `ExcludedIds` holds both), a member blocked by **someone else** is still there; `MatchEmail` false; no item has an email; a text that is only in an email finds nothing.
- An Admin: the suspended and the blocked members are there, `ExcludedIds` empty, `MatchEmail` true, the items have the emails, a part of an email finds its member.
- The text: trimmed before it reaches the filter; null for `null`, `""` and `"   "`; case-insensitive match on the name.
- Each sort value mapped to its `MemberSort`, and no sort → `NameAsc`; the order of the items follows it.
- Paging: 5 members, page size 2 → pages 1, 2, 3 with 2, 2, 1 items, `TotalCount` 5, `TotalPages` 3, `Page`/`PageSize` echoed; a page after the last → no items, the same totals; no match → `TotalPages` 0.
- The item fields: `AvatarUrl` null without a picture and the `/api/v1/members/{id}/avatar/{avatarId}` URL with one (`SetAvatar`); `MemberSince` = `CreatedAt`.
- The repository is not changed by a search.

Rules for this feature:
- Fixed ids and a fixed `Now` with a fake `TimeProvider`; suspensions through the domain (`Suspend(adminId, reason, until, now)`), never by reflection.
- No status codes or JSON here (the absent `email` property, 401 and the SQL `ILIKE` belong to the integration tests).
- Then run the tests with coverage: `GetMembersHandler.cs`, `GetMembersQuery.cs`, `GetMembersResponse.cs` and `MemberSearchFilter.cs` at 100% lines and branches, and `dotnet stryker` on `GetMembersHandler.cs` at 100%.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Saved searches (Anca)

Production code (written by hand, read it before generating): `Domain/SavedSearches/` (`SavedSearch`, `SavedSearchMatch`, `ISavedSearchRepository`), `Domain/Notifications/NotificationType.cs` (new value `SavedSearchMatch`), `Features/SavedSearches/` (`SavedSearchMatcher`, `SavedSearchResponse`, slices `CreateSavedSearch`, `GetMySavedSearches`, `DeleteSavedSearch`, `CheckSavedSearches`). `EfSavedSearchRepository`, the migration and `SavedSearchAlertService` belong to the integration-testing skill, not here.

What the domain does:
- `SavedSearch.Create(memberId, keyword, category, condition, minPrice, maxPrice, createdAt)`. Checks, in this order, each a `Validation` error: `Guid.Empty` member → `SavedSearch.MemberEmpty`; the keyword trimmed (null, empty or only spaces → `null`) longer than `MaxKeywordLength` (100) → `SavedSearch.KeywordTooLong`; a category or condition not defined in its enum (`(Category)99`) → `SavedSearch.InvalidCategory` / `SavedSearch.InvalidCondition`; `minPrice` or `maxPrice` below 0 → `SavedSearch.InvalidPrice`; `minPrice > maxPrice` → `SavedSearch.InvalidPriceRange`; no criterion at all (keyword null after trim, and the other four null) → `SavedSearch.NoCriteria`. 0 is a valid price, `minPrice == maxPrice` is valid. On success: a new `Id`, the trimmed keyword, the other values as given, `CreatedAt`.
- `HasSameCriteria(other)`: true when the keyword is equal ignoring case (both null counts as equal) and category, condition, minPrice, maxPrice are equal; false when any one of the five differs.
- `MatchesFilters(listing)`: every criterion other than the keyword; a null criterion matches everything; the prices are inclusive; a listing without a price (a draft) never matches a search with a price.
- `SavedSearchMatch.Create(savedSearchId, listingId, matchedAt)`: a new `Id` and the three values.

What `SavedSearchMatcher` does:
- `Candidates(listings, memberId, suspendedIds, blockedIds)`: only `Active` and complete (`IsComplete`) listings, not the member's own, not from a seller in `suspendedIds` or in `blockedIds`. Drafts, Reserved, Sold, Expired and Hidden listings are left out.
- `Find(search, candidates)`: `MatchesFilters`, and when there is a keyword, the folded title (`SearchText.Fold`: case and diacritics ignored) contains the folded keyword ("CĂSIO" finds "casio" and the reverse).

What the handlers do:
- `CreateSavedSearchHandler(ISavedSearchRepository, IListingRepository, IMemberRepository, IMemberBlockRepository, IUnitOfWork, TimeProvider)`: a domain error is returned as it is, without touching the repositories or committing. A member that does not exist → `NotFound` `Member.NotFound`. A search with the same criteria as one of the member's (`HasSameCriteria`) → `Conflict` `SavedSearch.AlreadyExists`; this check comes before the limit, so a duplicate at 20 searches is still 409. 20 (`MaxPerMember`) searches already → `Validation` `SavedSearch.LimitReached`; 19 → saved. On success it adds the search, adds one `SavedSearchMatch` (at `now`) for every listing `Find` returns among the `Candidates` (suspended sellers from `GetSuspendedIdsAsync(now)`, blocked from `GetBlockedIdsAsync(memberId)`), commits once and returns `SavedSearchResponse.From(search)`. No notification is written here.
- `GetMySavedSearchesHandler(ISavedSearchRepository)`: `GetMySavedSearchesResponse(Items, Count)`, the items in the order the repository returns them (newest first), each `SavedSearchResponse.From`; an empty list for a member without searches. Never a failure.
- `DeleteSavedSearchHandler(ISavedSearchRepository, IUnitOfWork)`: `GetForMemberAsync(memberId, id)`; null (does not exist, or another member's) → `NotFound` `SavedSearch.NotFound`, no commit; otherwise `Delete`, commit, return the search id.
- `CheckSavedSearchesHandler(ISavedSearchRepository, IListingRepository, IMemberRepository, IMemberBlockRepository, INotificationRepository, IUnitOfWork, PushNotifier, TimeProvider)`:
  - the searches of a member suspended now are skipped; no searches left → returns 0, no commit, no push;
  - for each member: the candidates (as above, with that member's blocked ids); for each of their searches, every listing found that is not in `GetMatchedListingIdsAsync` for that search gets a `SavedSearchMatch` (at `now`);
  - one notification per member and listing, even when two searches of the member find it: `NotificationType.SavedSearchMatch`, message `"New listing for your saved search: {title}"`, `ListingId` the listing, `CreatedAt` `now`;
  - no new match → returns 0, no commit, no push; otherwise one commit, then one push per member who got something: one listing → `PushPayload("Anunț nou pentru căutarea ta", title, "/listings/{id}")`, more → `PushPayload("Anunțuri noi pentru căutările tale", "{n} anunțuri noi se potrivesc căutărilor salvate.", "/notifications")`;
  - returns the number of notifications written. A push failure does not change the result (`PushNotifier` never throws).

Fakes:
- New `FakeSavedSearchRepository : ISavedSearchRepository`, in memory like the real one: `Add`, `GetForMemberAsync` (id and member must both match), `GetByMemberAsync` (newest `CreatedAt` first, then `Id`), `GetAllAsync`, `Delete`, `AddMatch`, `GetMatchedListingIdsAsync` (only the asked searches; a search without matches is not a key). Expose `Searches` and `Matches` for the asserts and a `GetAllCount` call counter.
- Reuse `FakeListingRepository`, `FakeMemberRepository`, `FakeMemberBlockRepository`, `FakeNotificationRepository`, `FakeUnitOfWork` (commit count), `FixedTimeProvider` and `PushContext` (`Subscribe`, `Sender`, `Notifier`); do not change their existing members.

Tests to add:
- `Domain/SavedSearches/SavedSearchTests.cs`: each error with its whole `Error` record at the boundaries (keyword of 100 characters with spaces around is valid, 101 is not; `"   "` alone → `NoCriteria`; min -0.01, max -0.01, min 0, min == max, min 10 / max 9.99); each single criterion alone is enough; `HasSameCriteria` true for `"Casio"` vs `"CASIO"`, false for each field that differs; `MatchesFilters` for each criterion, both price bounds inclusive, a draft without a price.
- `Domain/SavedSearches/SavedSearchMatchTests.cs`.
- `Features/SavedSearches/SavedSearchMatcherTests.cs`: each excluded kind of listing in `Candidates`, and `Find` with diacritics and case, without a keyword, and with a keyword in the description only (not found).
- `Features/SavedSearches/<Slice>/<Slice>HandlerTests.cs` for the four handlers, covering every point of the lists above (including: the baseline in Create does not include own, blocked, suspended, inactive or non-matching listings; a second Check run after a successful one returns 0; two members each get their own notification and push; a listing of a seller blocked by one member is announced only to the other).

Rules for this feature:
- Fixed ids and a fixed `Now`; listings through the domain (`Listing.Create` then `Publish`, `Expire`, `Reserve`...), suspensions through `Member.Suspend(...)`, never by reflection.
- No status codes or JSON here.
- Then run the tests with coverage: every file of `Domain/SavedSearches/` and `Features/SavedSearches/` except the endpoints and `SavedSearchesEndpoints.cs` at 100% lines and branches, and `dotnet stryker` on the four handlers, `SavedSearchMatcher.cs` and `SavedSearch.cs`; if Stryker cannot run on this project, say so in the report.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Infrastructure no longer depends on Features (Carina)

Production code (code review part 2, commit 5736a0f; read it before generating). No behaviour changes, only where the code lives and how Infrastructure reaches Features:
- Moved, same code, new namespace: `PeriodicExpiryService` → `Common/Background/`; `ListingExpiryService` and `ListingExpiryOptions` → `Features/Listings/ExpireListings/`; `ReservationExpiryService` and `ReservationExpiryOptions` → `Features/Listings/ExpireReservations/`; `TranslationService` and `TranslationBackfillService` → `Features/Listings/GetListingTranslation/`; `ImageGenerationService` → `Features/Photos/GenerateListingImage/`. `ListingIndexService` stays in `Infrastructure/Background/`.
- `Common/Listings/IListingsCache.cs`: `ClearAsync(ct)`. `Features/Listings/ListingsCache.cs` is now a `sealed class ListingsCache(IOutputCacheStore store) : IListingsCache`; the instance `ClearAsync(ct)` calls the static `ClearAsync(store, ct)`, which evicts the tag `Tag` (`"listings"`) with the same token. `ListingIndexService` takes `IListingsCache` instead of `IOutputCacheStore` (registered as a singleton in `CampusMarketSetup`).
- `Common/Translation/ITranslator.cs`: new default member `bool IsAvailable => true`; `UnavailableTranslator.IsAvailable` is `false`. `TranslationBackfillService` returns at once when `IsAvailable` is false (it no longer checks the type `UnavailableTranslator`).

Where the tests go (same folders as `src/`): the tests of a moved service move with it, with the namespace of the new folder.
- `Features/Listings/GetListingTranslation/`: `TranslationServiceTests.cs`, `TranslationBackfillServiceTests.cs`, `TranslationTestHost.cs` (moved from `Infrastructure/Background/`, content unchanged except the namespace and the `using`), and `TranslationServiceStopTests.cs` (the two TranslationService tests of the old `BackgroundServiceStopTests`).
- `Features/Photos/GenerateListingImage/ImageGenerationServiceStopTests.cs`: the three ImageGenerationService tests of the old `BackgroundServiceStopTests`.
- `Infrastructure/Background/ListingIndexServiceStopTests.cs`: the three ListingIndexService tests of the old `BackgroundServiceStopTests`, with a private `NoListingsCache : IListingsCache` instead of the `IOutputCacheStore` stub. `BackgroundServiceStopTests.cs` no longer exists: the stop tests of each service are next to that service.
- `BackgroundServiceAssert.cs` (test project root, namespace `CampusMarket.UnitTests`): `WaitUntilAsync`, `EndsCancelledWithoutStopAsync`, `EndsNormallyWithoutStopAsync`, shared by the stop tests of the three services (rule 14: no copied helpers). `TranslationTestHost.WaitUntilAsync` calls it.
- `Infrastructure/Translation/TranslatorRegistrationTests.cs`: only the `using` changes (`Features.Listings.GetListingTranslation`).

New fake `Fakes/TickingTimeProvider.cs` (hand-written): `CreateTimer` returns a timer that fires only when the test calls `Tick()`, and records each timer's period in `Periods`. A `PeriodicTimer` built with it never waits for real time. Never use `TimeProvider.System` or a short real interval.

Tests to add:
- `Common/Translation/TranslatorAvailabilityTests.cs`: a private translator that implements only `TranslateAsync`, read through `ITranslator` → `IsAvailable` true (the default member); `StubTranslator` and `FakeTranslator` → true; `UnavailableTranslator` → false.
- `TranslationBackfillServiceTests`: a private translator that is **not** an `UnavailableTranslator` but has `IsAvailable` false → nothing translated or saved, no log, the translator not called (this kills a type check coming back).
- `Features/Listings/ListingsCacheTests.cs`: `ListingsCache` is an `IListingsCache`; `ClearAsync(ct)` through the interface and the static `ClearAsync(store, ct)` each evict exactly `("listings", the same token)`; `Tag` is `"listings"`. Use a private recording `IOutputCacheStore`.
- `Common/Background/PeriodicExpiryServiceTests.cs`, through a private subclass `TestExpiryService` (interval 5 minutes, a `Func<int, CancellationToken, Task>` for each run, a scoped marker read in each run): at start one run, the log `"TestExpiryService started; running every 00:05:00."` and a timer with period 5 minutes; a tick → a second run in a new scope; a run that throws → `Error` `"TestExpiryService run failed."` and the next tick runs again; an `OperationCanceledException` while the app is not stopping → logged as a failed run, the loop goes on; `StopAsync` while waiting → `IsCompletedSuccessfully`, no other run; `StopAsync` during a run (`Task.Delay(Timeout.Infinite, ct)`) → `IsCompletedSuccessfully`, no error log; `LogRunFailed` → `"TestExpiryService run failed: <code> <message>"`.
- `Features/Listings/ExpireListings/ListingExpiryServiceTests.cs` and `Features/Listings/ExpireReservations/ReservationExpiryServiceTests.cs` (one run at start, with a private fake handler and `TickingTimeProvider`, then `StopAsync`): n > 0 → the count log (and for listings the tag `"listings"` evicted once); 0 → only the start log (and nothing evicted); a failed result → `"<Service> run failed: <code> <message>"` (and nothing evicted); the interval of the options is the timer's period and is in the start log; the options defaults (`SectionName`, `Enabled` true, 1 hour / 5 minutes).

Rules for this feature:
- Keep every moved test, its name and its assertions; only the namespace, the `using` and the shared helper change.
- Never wait with real time for a tick: only `TickingTimeProvider.Tick()`. Wait for a background run with `BackgroundServiceAssert.WaitUntilAsync` (time-limited), then call `StopAsync` before asserting on the logs, so every entry is written.
- Coverage: none of the changed files is in `Domain/` or a `*Handler.cs`, so the report and Stryker do not change. Run coverlet once with these files included and report their line and branch coverage: `PeriodicExpiryService.cs`, `ListingExpiryService.cs`, `ReservationExpiryService.cs`, `ListingsCache.cs`, `TranslationService.cs`, `TranslationBackfillService.cs` at 100% lines and branches; `ITranslator.cs`, `TranslatedText.cs`, `TranslationUnavailableException.cs` and `UnavailableTranslator.cs` at 100% lines. `ImageGenerationService.cs` and `ListingIndexService.cs` only changed their namespace or the cache parameter: their remaining gaps need the database (`ListingIndexer`) and belong to the integration tests. The list of exclusions (and the README) does not change.
- The integration tests that filter logs by category (`CampusMarket.Api.Infrastructure.Background.<Service>`) belong to the integration-testing skill: never change them from this skill.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Weekly digest (Anca)

Production code (written by hand, read it before generating): `Domain/Members/Member.cs` (`DigestPeriod`, `WeeklyDigestEnabled`, `DigestPeriodStart`, `IsDigestDue`, `SetWeeklyDigest`, `StartNextDigestPeriod`), `Domain/Members/IMemberRepository.cs` (`GetDigestDueAsync`), `Domain/Favorites/Favorite.cs` (`KnownPrice`, `TakePriceChange`), `IFavoriteRepository.GetByMemberForUpdateAsync`, `INotificationRepository.GetListingIdsAsync`, `IOfferRepository.GetLostByBuyerAsync`, `Common/Email/IEmailSender.cs` (new `SendHtmlAsync` with a default body), `Infrastructure/Mailing/` (`SmtpEmailSender`, `BrevoEmailSender`, `LoggingEmailSender` implement `SendHtmlAsync`), `Features/Members/GetMyProfile/GetMyProfileResponse.cs` (new `WeeklyDigestEnabled`), `Features/WeeklyDigest/` (slices `UpdateMyWeeklyDigest` and `SendWeeklyDigests`: `WeeklyDigestContent`, `WeeklyDigestEmail`, `SendWeeklyDigestsHandler`, `WeeklyDigestService`, `WeeklyDigestOptions`). The EF repositories, the migration, the endpoints and the SMTP message on the wire belong to the integration-testing skill.

What the domain does:
- `Member`: `WeeklyDigestEnabled` is false and `DigestPeriodStart` null for a new member. `SetWeeklyDigest(true, now)` turns it on and sets `DigestPeriodStart = now`; `SetWeeklyDigest(false, now)` turns it off and sets it back to null; the same value again changes nothing (turning it on twice keeps the first start). `IsDigestDue(now)`: true only when it is on and `now - DigestPeriodStart >= DigestPeriod` (7 days; exactly 7 days is due, 7 days minus one tick is not); false when it is off. `StartNextDigestPeriod(now)` sets `DigestPeriodStart = now` only when the digest is on (off → stays null).
- `Favorite.Create` stores `KnownPrice = listing.Price.Amount`. `TakePriceChange(currentPrice)`: same price → null and nothing changes; another price → returns the old `KnownPrice` and remembers the new one (a second call with the same price → null); `KnownPrice` null (a favorite from before the migration) → returns null and remembers the price.

What the handlers and the email do:
- `UpdateMyWeeklyDigestHandler(IMemberRepository, IUnitOfWork, TimeProvider)`: missing member → `NotFound` `Member.NotFound`, no commit; otherwise `SetWeeklyDigest(enabled, now)`, `Update`, one commit, returns the member id (also when nothing changed).
- `SendWeeklyDigestsHandler(IMemberRepository, IFavoriteRepository, INotificationRepository, IOfferRepository, IListingRepository, IMemberBlockRepository, IUnitOfWork, IEmailSender, IOptions<FrontendOptions>, TimeProvider, ILogger)`:
  - no member due (`GetDigestDueAsync(now)`) → 0, no commit, no email; all the due members suspended now → 0, no commit, nothing changed on them;
  - for each due member not suspended, the period is `[DigestPeriodStart, now]`; "on sale" means `Active`, with a price, the seller not suspended and not in the member's `GetBlockedIdsAsync`;
  - price changes: every favorite whose listing exists and is on sale and whose `TakePriceChange(price)` returns an old price → `DigestPriceChange(listingId, title, old, new)`; a favorite of a listing not on sale (reserved, sold, hidden, blocked or suspended seller, deleted) is not compared and keeps its `KnownPrice`;
  - new listings: the ids from `GetListingIdsAsync(memberId, SavedSearchMatch, since)` whose listing exists and is on sale → `DigestListing(id, title, price)`, in that order;
  - lost offers: `GetLostByBuyerAsync(memberId, since)` whose listing still exists (whatever its status) → `DigestLostOffer(listingId, title, amount)`;
  - every due member who is not suspended gets `StartNextDigestPeriod(now)` and `Update`, also when there is nothing to tell; then one commit; then one `SendHtmlAsync` per member whose content is not empty, to `member.Email.Value`, subject `WeeklyDigestEmail.Subject`, the text and the HTML of `WeeklyDigestEmail` with `FrontendOptions.BaseUrl`;
  - returns the number of emails sent; an email that throws is logged as a warning, not counted, and the others still go; an `OperationCanceledException` is not caught.
- `WeeklyDigestContent.IsEmpty`: true only when the three lists are empty.
- `WeeklyDigestEmail.Text` / `Html`: "Salut {name}," and the three sections, each only when it has items, in the order price changes, new listings, lost offers; prices as `"1000 lei"`, `"12.5 lei"` (`Lei`, invariant culture, no trailing zeros); a link `{baseUrl}/listings/{id}` for each item and `{baseUrl}/profile` at the end (a trailing `/` in the base URL is not doubled); at most `MaxItemsPerSection` (10) items, then `"și încă {n}"`; in the HTML the name and the titles are HTML-encoded (`"<b>"` → `"&lt;b&gt;"`), never raw.
- `WeeklyDigestService`: like `SavedSearchAlertService` (`ServiceName`, `Interval` from the options, one handler call per run, the count logged when above 0, `LogRunFailed` on a failure result). `WeeklyDigestOptions` defaults: `Enabled` true, `Interval` 1 hour.
- `GetMyProfileResponse.From` returns `WeeklyDigestEnabled` from the member.
- Email senders: `IEmailSender.SendHtmlAsync` by default calls `SendAsync` with the text only (test it with a small implementer that has only `SendAsync`). `BrevoEmailSender.SendHtmlAsync` posts `htmlContent` next to `textContent`; `SendAsync` posts no `htmlContent` key at all. `LoggingEmailSender.SendHtmlAsync` logs "email to {to}: {subject}" and never the body.

Fakes:
- Add the four new repository methods to the existing fakes, behaving like the real ones: `FakeMemberRepository.GetDigestDueAsync` (the members with `IsDigestDue(now)`), `FakeFavoriteRepository.GetByMemberForUpdateAsync` (the member's favorites, the same instances so changes are visible), `FakeNotificationRepository.GetListingIdsAsync` (member, type and `CreatedAt >= since`, with a listing id, newest first, each listing once), `FakeOfferRepository.GetLostByBuyerAsync` (`BuyerId` and `ProposedById` the buyer, `Rejected`, `RespondedAt >= since`, newest first). Do not change their existing members.
- `FakeEmailSender`: add `SendHtmlAsync` that records the email with its HTML (a new `Html` value, null for `SendAsync`) and throws `ThrowOnSend` like `SendAsync`; keep `Items` and `SentEmail` usable by the existing tests.

Tests to add:
- `Domain/Members/MemberWeeklyDigestTests.cs` and new cases in the favorites domain tests, at the boundaries above.
- `Features/WeeklyDigest/UpdateMyWeeklyDigest/UpdateMyWeeklyDigestHandlerTests.cs`, `Features/WeeklyDigest/SendWeeklyDigests/SendWeeklyDigestsHandlerTests.cs` (every point of the list, with two members in one run: one with content, one empty), `WeeklyDigestEmailTests.cs` (text and HTML for each section, the limit of 10 with 11 items, the encoding, the links), `WeeklyDigestServiceTests.cs` (with `TickingTimeProvider` and `BackgroundServiceAssert`, like the `ListingExpiryService` tests), and the new cases of the three senders and of `GetMyProfileResponse`.

Rules for this feature:
- Fixed ids and a fixed `Now`; members, listings, offers and notifications only through the domain (`Member.Create`, `SetWeeklyDigest`, `Listing.Create` then `Publish`/`UpdateDetails`/`Reserve`, `Offer.Make` then `Reject`, `Notification.Create`, `Member.Suspend`), never by reflection.
- No status codes or JSON here, except the Brevo payload.
- Then run the tests with coverage: `Member.cs`, `Favorite.cs`, both handlers, `WeeklyDigestEmail.cs`, `WeeklyDigestContent.cs`, `WeeklyDigestService.cs`, `WeeklyDigestOptions.cs`, `IEmailSender.cs`, `BrevoEmailSender.cs` and `LoggingEmailSender.cs` at 100% lines and branches, and `dotnet stryker` on `Member.cs`, `Favorite.cs` and the two handlers; if Stryker cannot run on this project, say so in the report.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Per-account login lockout (Carina)

Production code (written by hand, read it before generating; commit cc3ec72). The EF Core migration (`AddAccountLockout`) is added separately; unit tests never need it.
- `Domain/Members/Member.cs`: `FailedLoginCount`, `FirstFailedLoginAt`, `LockedUntil`. `IsLockedOut(now)` is true when `LockedUntil` is set and `now < LockedUntil` (at that exact moment the lock is over). `RecordFailedLogin(now, maxFailedAttempts, failureWindow, lockoutDuration)`: a locked member → `false`, nothing changes; when there is no first failure or `now - FirstFailedLoginAt >= failureWindow`, the count starts again from this failure (the window is counted from the **first** failure, it does not slide); then the count goes up; below `maxFailedAttempts` → `false`; reaching it → `LockedUntil = now + lockoutDuration`, the count 0, `FirstFailedLoginAt` null, `true` (only this failure returns `true`). `ClearFailedLogins()` sets the three fields back to 0 / null.
- `Common/Auth/LockoutOptions.cs`: section `Auth:Lockout`, defaults `MaxFailedAttempts` 5, `FailureWindow` and `LockoutDuration` 15 minutes. `AddCampusMarket` validates them at start: `MaxFailedAttempts` < 1 → `"Auth:Lockout:MaxFailedAttempts must be at least 1."`; `FailureWindow` <= 0 → `"Auth:Lockout:FailureWindow must be positive."`; `LockoutDuration` <= 0 → `"Auth:Lockout:LockoutDuration must be positive."`.
- `Features/Auth/Login/LoginHandler.cs`: the constructor gets `IAuditLogRepository` (after `IEmailSender`) and `IOptions<LockoutOptions>` (last). Order: invalid email or empty password, an unknown email and a member without a password (Google only) → `Auth.InvalidCredentials` with nothing counted, updated or committed; a locked member → `Auth.InvalidCredentials` **before** the password is verified, before the suspension check and before any 2FA challenge (no update, no commit); a wrong password → `RecordFailedLogin` with the options, `members.Update`, on the locking failure one `AuditEntry` (`System`, no actor, `AccountLocked`, `Member`, the member id, `lockedUntil={LockedUntil:O}`), one commit (the same commit as the lock), `Auth.InvalidCredentials`; the right password of a suspended member → the suspension error (failures kept); otherwise `ClearFailedLogins` and `members.Update`, saved by the commit of the 2FA or the token branch.
- `Features/Auth/ResetPassword/ResetPasswordHandler.cs`: after `ChangePassword` succeeds, `ClearFailedLogins` (the reset ends the lock); a failure before it keeps the lock.

Fakes: `FakeAuditLogRepository`, `MovableTimeProvider`. `FakeUnitOfWork` gets an `OnCommit` action, called at each successful commit before `SaveCount` grows, so a test reads what that commit saves (the audit entry and the lock in the same commit).

Update the existing tests (keep every test and its name, except the one rename below): `LoginHandlerTests` (one private `BuildHandler` with optional fakes instead of ten constructor calls, rule 14), `LoginHandlerTwoFactorTests` (its `BuildHandler`) and `LoginHandlerSuspendedTests` get `new FakeAuditLogRepository()` and `Options.Create(new LockoutOptions())`. A wrong password is now saved: the two tests that asserted `SaveCount` 0 for a wrong password (`Given_WrongPassword_When_Handling_Then_StoresNoRefreshTokenAndSavesTheFailure`, `Given_SuspendedMemberWithWrongPassword_When_LoggingIn_Then_ReturnsInvalidCredentials`) assert `SaveCount` 1; every other assertion stays. The first one was renamed on purpose from `Given_WrongPassword_When_Handling_Then_StoresNoRefreshTokenAndDoesNotSave`, because its old name no longer matched what it checks.

Files: `Domain/Members/MemberLockoutTests.cs`, `Features/Auth/Login/LoginHandlerLockoutTests.cs`, `Features/Auth/ResetPassword/ResetPasswordHandlerLockoutTests.cs`, `Common/Auth/LockoutOptionsTests.cs` (new).

Tests to add:
- `Member`: a new member has no failure and no lock; the first failure counts 1 from `now`; the fourth → `false`, `FirstFailedLoginAt` still the first; the fifth inside the window → `true`, `LockedUntil` = its time + 15 min, count 0, first null; the fifth one second before the window of the first ends → locks; exactly when it ends and after it → a new count of 1 from that failure; failures inside a sliding window but past the first's window → a new count; a failure while locked → `false`, nothing changes, also five times in a row; `IsLockedOut` one second before `LockedUntil` true, at it false; a failure at the end of the lock → a new count, not locked; custom limits (2 failures, 1 minute, 30 minutes) and a limit of 1; `ClearFailedLogins` after failures and after a lock; after a clear the count starts from 1.
- `LoginHandler`: one wrong password → count 1, `UpdateCount` 1, `SaveCount` 1, no audit; four → not locked, no audit; the fifth → `Auth.InvalidCredentials` (whole `Error`), locked 15 min, exactly one audit entry with every field and the literal details; the entry and the lock are already there in the fifth commit (`OnCommit`); a locked account with the right password → `Auth.InvalidCredentials`, `VerifyCount` 0, no token, no refresh token, no update, no commit; the same with 2FA on → no challenge, no email; a locked account with a wrong password → nothing counted, saved or audited; locked and suspended → `Auth.InvalidCredentials` (the lock comes first); one second before the end still refused, at the end → success and the lock cleared; three failures then the right password → success, failures cleared, saved by the token commit; after a success four more failures do not lock; 2FA after two failures → the challenge, the failures cleared in its commit; a suspended account with the right password → the suspension error, failures kept; an unknown email and a Google-only account five times → nothing tracked, updated, saved or audited; the fifth failure when the window of the first ends → not locked; custom options → their limit and duration (also in the details).
- `ResetPasswordHandler`: a locked member → the lock ends, cleared before the commit; earlier failures are forgotten; a failed reset (confirmation different) keeps the lock and commits nothing.
- `LockoutOptions`: the defaults and the section name; no setting → the defaults; the smallest valid values (1, one second); `[Theory]` 0 and -1 attempts, a zero and a negative window, a zero and a negative duration → `OptionsValidationException` with exactly its message (resolve only `IOptions<LockoutOptions>` from `new ServiceCollection().AddCampusMarket(configuration)`).

Rules for this feature:
- The lock never changes the answer: every refused login checks the whole `Error` record `Auth.InvalidCredentials`, so a locked account and a wrong password are the same to a caller.
- Expected audit details are literals (`"lockedUntil=2026-01-01T10:15:00.0000000+00:00"`), never built with `ToString("O")`.
- Never use real time: `MovableTimeProvider` for the window and the end of the lock.
- Then run the tests with coverage as this skill says: `Member.cs`, `LoginHandler.cs` and `ResetPasswordHandler.cs` at 100% lines and branches, and `dotnet stryker` on them at 100%.
- If a test fails because the code behaves differently from this list, stop and report it; do not change `src/`.
