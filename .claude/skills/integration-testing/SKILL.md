---
name: integration-testing
description: Generates xUnit integration tests for CampusMarket that send real HTTP requests through WebApplicationFactory<Program> to the API running on a real PostgreSQL database (Testcontainers, Docker must be running), and check the status code, the response body and the database state through the DbContext. Use when adding or changing integration tests, or when a slice has no integration test yet.
---

# Integration testing skill for CampusMarket

> **Status: v3.** Checked against the EF Core code in `Infrastructure/Persistence/` and `CampusMarketSetup`.

## 1. Project facts (do not change these)

- .NET 11 minimal API in `src/CampusMarket.Api`, root namespace `CampusMarket.Api`. Routes are under `/api/v1`.
- Endpoints call CQRS handlers; handlers use the repositories and `IUnitOfWork`. The tests do not call handlers or repositories: they go through HTTP only.
- The database is PostgreSQL through EF Core (Npgsql). DbContext: `CampusMarketDbContext` in `CampusMarket.Api.Infrastructure.Persistence`, registered in `CampusMarketSetup.AddCampusMarket` with `AddDbContext<CampusMarketDbContext>((sp, options) => options.UseNpgsql(...))` and the connection string `ConnectionStrings:CampusMarket`.
- `Program.cs` calls `app.EnsureCampusMarketDatabase()` at startup, which runs `Database.Migrate()`. In the tests it runs on the test's own database (section 3), so the real migrations are what creates the schema, and the local database on port 5433 is never used.
- Docker must be running to run the integration tests: the first test starts the PostgreSQL container. If Docker is not running, every test fails with a Docker connection error; start Docker Desktop, do not change the tests.
- There is no foreign key from `Listing.SellerId` to `Member`: a listing can be seeded without a member.
- Errors come back as the `Error` record from `Domain/Common/`: `{ "code": "...", "message": "...", "type": "Validation" | "NotFound" | "Conflict" }`.
- Enums travel as text in JSON (`"Textbook"`, `"Draft"`), because the API registers `JsonStringEnumConverter`.
- Enum values (use only these, never guess): `Category` Textbook, Notes, Electronics, LabEquipment, Other; `Condition` New, Good, Worn; `ListingStatus` Draft, Active, Reserved, Sold; `ErrorType` Validation, NotFound, Conflict.
- Status codes the API returns today:

| Slice | Success | Failures |
|---|---|---|
| Create (`POST`) | 201 + body + `Location` header | 400 |
| GetById (`GET /{id}`) | 200 + body | 404 |
| GetAll (`GET /`) | 200 + body (`items`, `count`) | none |
| Update (`PUT /{id}`) | 204, empty body | 404, 400 |
| Delete (`DELETE /{id}`) | 204, empty body | 404 |

- The 409 branches of `CreateListing` and `CreateMember` cannot be reached over HTTP: the server creates the id with `Guid.NewGuid()`. They are covered by unit tests, not here.

## 2. Test project layout

A separate project, added to `CampusMarket.sln` (`dotnet sln add tests/CampusMarket.IntegrationTests`):

```
tests/CampusMarket.IntegrationTests/
  CampusMarket.IntegrationTests.csproj
  Infrastructure/
    SharedPostgres.cs              # one PostgreSQL container for the whole run (Testcontainers)
    CampusMarketApiFactory.cs      # WebApplicationFactory<Program> + its own database on that container
    IntegrationTestBase.cs         # creates the factory and client per test, seed and query helpers
    PostgresTime.cs                # ToMicroseconds(): what PostgreSQL gives back for a DateTimeOffset
  Listings/
    CreateListingTests.cs
    GetListingByIdTests.cs
    GetListingsTests.cs
    UpdateListingTests.cs
    DeleteListingTests.cs
  Members/
    CreateMemberTests.cs
    GetMemberByIdTests.cs
    GetMembersTests.cs
    UpdateMemberTests.cs
    DeleteMemberTests.cs
```

- Namespace: `CampusMarket.IntegrationTests` plus the folder (`CampusMarket.IntegrationTests.Listings`).
- `.csproj`: `net11.0`, `Nullable` and `ImplicitUsings` enabled, `IsPackable` false, `<Using Include="Xunit" />`, a `ProjectReference` to `src/CampusMarket.Api/CampusMarket.Api.csproj`.
- Packages (same versions as `CampusMarket.UnitTests` where they overlap):
  - `Microsoft.NET.Test.Sdk` 17.14.1, `xunit` 2.9.3, `xunit.runner.visualstudio` 3.1.4, `coverlet.collector` 6.0.4
  - `Microsoft.AspNetCore.Mvc.Testing` 11.0.*
  - `FluentAssertions` 7.2.0, the same as `CampusMarket.UnitTests` (never 8)
  - `Testcontainers.PostgreSql` 4.*: the PostgreSQL container. Npgsql and EF Core come through the API project reference; do not add them to the test project.
- CI: `.github/workflows/build.yml` already runs `dotnet test` on the whole solution, so adding the project to the `.sln` is enough. Do not edit the workflow.

## 3. Test host

### `Program` must be visible to the test project

`WebApplicationFactory<Program>` needs the `Program` class of the API. `Program.cs` uses top-level statements, so the compiler creates `Program` for us. Since .NET 10 the Web SDK also generates a `public partial class Program`, so the test project can see it without any change.
Only if the build fails with "`Program` is inaccessible due to its protection level" (CS0122), add this single line at the end of `src/CampusMarket.Api/Program.cs`, and nothing else:

```csharp
public partial class Program { }
```

### One database per test, on one shared PostgreSQL container

- The tests run on a real PostgreSQL (`postgres:17`) in Docker, started by Testcontainers. Docker must be running. There is no SQLite and no in-memory database anywhere in the tests.
- `Infrastructure/SharedPostgres.cs` owns **one** container for the whole test run: a `static readonly Lazy<PostgreSqlContainer>`, started the first time a test needs it and shared by every test class. It is never one container per test and never an `IClassFixture` / collection fixture. The Testcontainers resource reaper removes the container when the run ends.
- Each `CampusMarketApiFactory` has its own database on that container, with a unique name (`campusmarket_test_<guid>`). The connection string comes from the container, with `Database` set to that name and `Pooling=false`, so no connection stays open after the test (a pooled connection would block `DROP DATABASE`).
- xUnit creates a new instance of the test class for every test. `IntegrationTestBase` creates a new factory (so a new, empty database) in `InitializeAsync` and disposes it in `DisposeAsync`. The factory drops its database in `Dispose` (`DROP DATABASE IF EXISTS ... WITH (FORCE)`, after the hosts are stopped). No test sees the data of another test, and the order of the tests does not matter.
- A copy made with `Factory.WithWebHostBuilder(...)` runs `ConfigureWebHost` of the parent factory, so it uses the same database as its parent. `SeedAsync` and `QueryDbAsync` therefore see the same data from the parent and from every copy.
- The schema is created by the app itself: at startup `Program.cs` calls `EnsureCampusMarketDatabase()`, which runs `Database.Migrate()` (and creates the database if it does not exist). So every test also exercises the real migration (`InitialPostgres`), and the migrations path stays tested. Do **not** call `EnsureCreatedAsync()`: the host is started by `Factory.CreateClient()` in `InitializeAsync`, before the test body, and `EnsureCreated` would only be a second, unneeded schema path.
- The PostgreSQL rules for the test data: see section 7 (timestamps with microsecond precision, `DateTimeOffset` with offset 0, quoted names in raw SQL).

`Infrastructure/SharedPostgres.cs`

```csharp
internal static class SharedPostgres
{
    private static readonly Lazy<PostgreSqlContainer> Container = new(StartContainer, LazyThreadSafetyMode.ExecutionAndPublication);

    private static PostgreSqlContainer StartContainer()
    {
        var container = new PostgreSqlBuilder("postgres:17").Build();
        container.StartAsync().GetAwaiter().GetResult();
        return container;
    }

    // Connection string for a new, unique database on the shared container. Pooling is off so no connection lingers after the test.
    public static string ConnectionStringFor(string database)
    {
        var builder = new NpgsqlConnectionStringBuilder(Container.Value.GetConnectionString())
        {
            Database = database,
            Pooling = false
        };
        return builder.ConnectionString;
    }

    public static void DropDatabase(string database)
    {
        var builder = new NpgsqlConnectionStringBuilder(Container.Value.GetConnectionString()) { Pooling = false };
        using var connection = new NpgsqlConnection(builder.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"DROP DATABASE IF EXISTS \"{database}\" WITH (FORCE)";
        command.ExecuteNonQuery();
    }
}
```

`Infrastructure/CampusMarketApiFactory.cs`

```csharp
// AddDbContext with an options lambda registers both DbContextOptions<T> and IDbContextOptionsConfiguration<T>: remove both.
public sealed class CampusMarketApiFactory : WebApplicationFactory<Program>
{
    // Each factory has its own database on the shared PostgreSQL container; the app creates it with Migrate() at startup.
    // Copies made with WithWebHostBuilder run ConfigureWebHost of this instance, so they use the same database.
    private readonly string _database = $"campusmarket_test_{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            // Remove the app's PostgreSQL registration, then point the DbContext at this factory's own database.
            services.RemoveAll<DbContextOptions<CampusMarketDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<CampusMarketDbContext>>();
            services.AddDbContext<CampusMarketDbContext>(options =>
                options.UseNpgsql(SharedPostgres.ConnectionStringFor(_database)));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
            SharedPostgres.DropDatabase(_database);
    }
}
```

(The real factory also sets the other `UseSetting` values and removes the temp photos folder; they are not part of the database rules.)

`Infrastructure/IntegrationTestBase.cs`

```csharp
public abstract class IntegrationTestBase : IAsyncLifetime
{
    // Same JSON settings as the API: camelCase names, enums as text.
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected CampusMarketApiFactory Factory { get; private set; } = null!;
    protected HttpClient Client { get; private set; } = null!;

    public Task InitializeAsync()
    {
        // Starting the host runs Migrate() on this test's own database, so the schema comes from the real migrations.
        Factory = new CampusMarketApiFactory();
        Client = Factory.CreateClient();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();
    }

    // Arrange: saves entities straight into the database, without going through another endpoint.
    protected async Task SeedAsync(params object[] entities)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
        db.AddRange(entities);
        await db.SaveChangesAsync();
    }

    // Assert: reads the database with a new DbContext, so it sees what is really saved.
    protected async Task<T> QueryDbAsync<T>(Func<CampusMarketDbContext, Task<T>> query)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
        return await query(db);
    }
}
```

`Infrastructure/PostgresTime.cs`

```csharp
// PostgreSQL stores timestamps with microsecond precision, while DateTimeOffset has 100 ns ticks.
// A value saved and read back equals the original rounded down to a whole microsecond.
public static class PostgresTime
{
    public static DateTimeOffset ToMicroseconds(this DateTimeOffset value) =>
        value.AddTicks(-(value.Ticks % 10));

    public static DateTimeOffset? ToMicroseconds(this DateTimeOffset? value) =>
        value?.ToMicroseconds();
}
```

## 4. What every test checks

Every test checks all three, in this order:

1. **Status code**: `response.StatusCode.Should().Be(HttpStatusCode.Created)`.
2. **Response body**:
   - success with a body: read it into the API's own response record (`CreateListingResponse`, `GetListingByIdResponse`, ...) with `ReadFromJsonAsync<T>(Json)` and check the fields;
   - failure: read it into `Error` and check `Code` and `Type` (not the message text);
   - 204: check that the body is empty: `(await response.Content.ReadAsStringAsync()).Should().BeEmpty()`. Never read JSON from a 204.
   - 201: also check `response.Headers.Location` ends with `/api/v1/listings/{id}` (or `/members/{id}`).
3. **Database state**, read with `QueryDbAsync` and `db.Set<Listing>()` / `db.Set<Member>()`, using `AsNoTracking()`:
   - create: the entity exists with the values that were sent;
   - update: the entity has the new values (and `Version` went up for a listing);
   - delete: the entity is gone;
   - failure and queries: nothing changed (same count, same values).
   - unknown id (404): seed one entity first, then check it is still there and unchanged, so the test shows the failed call touched nothing.

## 5. Test plan (20)

Arrange data with `SeedAsync` and the domain factories (`Listing.Create(...).Value`, `Member.Create(...).Value`), never by calling another endpoint.

| Class | Test | Expected |
|---|---|---|
| `CreateListingTests` | valid body | 201, body with trimmed title, `Draft`, `Version` 1, `Location`; listing saved |
| `CreateListingTests` | empty title | 400 `Listing.TitleEmpty`; no listing saved |
| `GetListingByIdTests` | listing exists | 200, body equals the seeded listing; database unchanged |
| `GetListingByIdTests` | unknown id | 404 `Listing.NotFound`; the seeded listing is unchanged |
| `GetListingsTests` | two listings seeded | 200, `count` 2, both ids in `items` |
| `GetListingsTests` | empty database | 200, `count` 0, empty `items` |
| `UpdateListingTests` | body that changes title, category, condition and price | 204, empty body; listing has all four new values and `Version` 2 |
| `UpdateListingTests` | price 0 | 400 `Money.Invalid`; listing unchanged |
| `DeleteListingTests` | listing exists | 204, empty body; listing gone |
| `DeleteListingTests` | unknown id | 404 `Listing.NotFound`; the seeded listing is unchanged |
| `CreateMemberTests` | valid body | 201, body with trimmed name and lower-case email, `Location`; member saved |
| `CreateMemberTests` | email without `@` | 400 `Email.Invalid`; no member saved |
| `GetMemberByIdTests` | member exists | 200, body equals the seeded member; database unchanged |
| `GetMemberByIdTests` | unknown id | 404 `Member.NotFound`; the seeded member is unchanged |
| `GetMembersTests` | two members seeded | 200, `count` 2, both ids in `items` |
| `GetMembersTests` | empty database | 200, `count` 0, empty `items` |
| `UpdateMemberTests` | body that changes name and email | 204, empty body; member has the new name and email |
| `UpdateMemberTests` | name of 1 character | 400 `Member.InvalidName`; member unchanged |
| `DeleteMemberTests` | member exists | 204, empty body; member gone |
| `DeleteMemberTests` | unknown id | 404 `Member.NotFound`; the seeded member is unchanged |

`GetListings` and `GetMembers` take no input and always answer 200, so they have no failure path in the API. Their second test is the empty-database case. Do not invent a failure for them.

## 6. Naming and structure

- Class: `<UseCase>Tests`, one class per slice, inheriting `IntegrationTestBase`.
- Method: `Given_<state>_When_<action>_Then_<expected>`, for example `Given_UnknownId_When_GettingListing_Then_Returns404`.
- Body: `// Arrange`, `// Act`, `// Assert` comments. Act is exactly one HTTP call.
- One behaviour per test. No `if`, no loops in a test. Use `[Theory]` with `[InlineData]` only for the same behaviour with different input.
- Assertions with FluentAssertions 7 (`Should()`), never `Assert.Equal`.
- Use fixed, readable test data (`"Manual POO"`, `"ana@student.ro"`), not random values. Each class that needs a seller uses one fixed id: `private static readonly Guid SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111");`, and a fixed `CreatedAt`: `new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero)`. `Guid.NewGuid()` only for an unknown id.

## 7. Never do

- Never use the EF Core InMemory provider (`UseInMemoryDatabase`) and never SQLite: neither behaves like the production database. Always the real PostgreSQL from Testcontainers (section 3).
- Never use a static factory, or `IClassFixture` / collection fixtures that share a database between tests: one database per test, on the one shared container. Never start a container per test, and never use the local database on port 5433 or `docker compose` from a test.
- PostgreSQL rules for test data and assertions (the differences from the old SQLite tests):
    - A `DateTimeOffset` saved to `timestamptz` must have offset 0 (`TimeSpan.Zero`), or Npgsql refuses it. Fixed test dates use `new DateTimeOffset(..., TimeSpan.Zero)` and "now" is `DateTimeOffset.UtcNow`, never `DateTimeOffset.Now` or a local offset.
    - PostgreSQL keeps microseconds, `DateTimeOffset` keeps 100 ns ticks. A value taken from a response or a seeded entity built with `UtcNow` and compared with what was saved must be rounded first: `saved.RevokedAt.Should().Be(token.RevokedAt.ToMicroseconds())` (`PostgresTime.ToMicroseconds()`). For a whole object, `BeEquivalentTo(..., options => options.Using<DateTimeOffset>(ctx => ctx.Subject.Should().Be(ctx.Expectation.ToMicroseconds())).WhenTypeIs<DateTimeOffset>())`. The assertion stays exact: never replace it with `BeCloseTo`, and never loosen a precision to make it pass. Fixed dates like `CreatedAt` (whole seconds) need no rounding.
    - Raw SQL (`ExecuteSqlAsync`, `ExecuteSqlRawAsync`) uses the quoted names of the migration: `UPDATE "Listings" SET "Title" = {title} WHERE "Id" = {id}`. Unquoted names are folded to lower case by PostgreSQL and the table is not found (`42P01`).
    - Text comparison and ordering follow the database collation and are case-sensitive: do not assert an order or a match that depends on a case-insensitive match or on a default sort order; seed data whose expected order is clear, with an explicit tie-breaker.
    - If a test fails only because of a PostgreSQL difference, fix the test or its data. If it points to a real bug in the API, stop and report it; never change `src/`.
- Never let a test depend on another test or on the order of the tests.
- Never start a real server on a port (`UseUrls`, Kestrel); use `Factory.CreateClient()`.
- Never call handlers or repositories from a test, and never check the database through a repository: use the `DbContext`.
- Never assert on `CreatedAt` with `DateTime.Now` / `DateTimeOffset.UtcNow`, and never use `Thread.Sleep` or `Task.Delay`.
- Never use a mocking library (Moq, NSubstitute) or FluentAssertions 8.
- Never change files in `src/` to make a test pass. The only allowed change is the `public partial class Program { }` line from section 3, and only on CS0122. If a test fails because the API behaves differently from this plan, stop and report it.
- Never invent status codes or errors the API does not return (for example 409 on create, or a failure for `GetListings` / `GetMembers`).
- Never edit `.claude/skills/` (this skill included) or `PROMPTS.md`. If something in this skill is wrong, missing or out of date, stop and report it; do not fix the skill yourself.
- Never commit or push; report the results.
- Never edit `postman/`, `.github/`, or anything in `tests/CampusMarket.UnitTests`.
- Never declare a private helper with an interface return type when it always returns one concrete type (for example `IReadOnlyList<T>` for a method that returns `.ToList()`): return the concrete type (`List<T>`). SonarCloud reports it as CA1859. After generating, build with `-p:ErrorLog=<file>.sarif%2Cversion=2.1` and check that the new test files have no CA or IDE diagnostic.
- Never pass a constant array literal as an argument (CA1861): put it in a `private static readonly` field.
- Never copy a helper that another test class already has (SonarCloud counts duplicated lines on new code): `LoggedInClient`, `WaitUntilAsync(Func<bool>, TimeSpan)`, `PngForm` and `FindRepoFile` are in `Infrastructure/TestHelpers.cs` (`using static CampusMarket.IntegrationTests.Infrastructure.TestHelpers;`); add a new shared helper there instead of a private copy.

## 8. Old API tests

The week 2 API tests (`tests/CampusMarket.UnitTests/Api/`) were already deleted by the EF Core work. Do not recreate them and do not delete or change anything in `tests/CampusMarket.UnitTests`.

## 9. Example: `Listings/CreateListingTests.cs`

```csharp
using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Features.Listings.CreateListing;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Listings;

public sealed class CreateListingTests : IntegrationTestBase
{
    private static readonly Guid SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public async Task Given_ValidListing_When_CreatingListing_Then_Returns201AndSavesListing()
    {
        // Arrange
        var request = new CreateListingRequest(
            SellerId: SellerId,
            Title: "  Manual POO  ",
            Category: Category.Textbook,
            Condition: Condition.Good,
            Price: 50m);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreateListingResponse>(Json);
        body!.Title.Should().Be("Manual POO");
        body.Status.Should().Be(ListingStatus.Draft);
        body.Version.Should().Be(1);
        response.Headers.Location!.ToString().Should().EndWith($"/api/v1/listings/{body.Id}");

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(body.Id);
        saved.Title.Should().Be("Manual POO");
        saved.Price.Amount.Should().Be(50m);
    }

    [Fact]
    public async Task Given_EmptyTitle_When_CreatingListing_Then_Returns400AndSavesNothing()
    {
        // Arrange
        var request = new CreateListingRequest(SellerId, "", Category.Textbook, Condition.Good, 50m);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var error = await response.Content.ReadFromJsonAsync<Error>(Json);
        error!.Code.Should().Be("Listing.TitleEmpty");
        error.Type.Should().Be(ErrorType.Validation);

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(0);
    }
}
```

Pattern for a 204 slice with seeded data (`DeleteListingTests`, with the same `SellerId` field and a fixed `CreatedAt`):

```csharp
// Arrange
var listing = Listing.Create(SellerId, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt).Value;
await SeedAsync(listing);

// Act
var response = await Client.DeleteAsync($"/api/v1/listings/{listing.Id}");

// Assert
response.StatusCode.Should().Be(HttpStatusCode.NoContent);
(await response.Content.ReadAsStringAsync()).Should().BeEmpty();

var exists = await QueryDbAsync(db => db.Set<Listing>().AnyAsync(l => l.Id == listing.Id));
exists.Should().BeFalse();
```

## 10. Check after generating

- `dotnet build` finishes with 0 errors and 0 warnings.
- `dotnet test` passes for all four test projects (unit, integration, ML, architecture).
- `dotnet test tests/CampusMarket.IntegrationTests` passes three runs in a row (no flaky tests).
- There are at least 20 tests, and every slice of the 10 has at least two.
- Every test checks the status code, the body (or that it is empty) and the database.
- `git status` shows changes only in `tests/CampusMarket.IntegrationTests/` and `CampusMarket.sln`.

## Feature: Authentication (Sara)

Endpoints: `POST /api/v1/auth/register` and `POST /api/v1/auth/login` (`Features/Auth/AuthEndpoints.cs`).

Test host (already done by hand, do not change):
- `CampusMarketApiFactory` sets `Seed:AdminEmail` to `""` (no default Admin in tests) and `Jwt:Key` to `TestTokens.Key`.
- `TestTokens.Create(memberId, role)` and `IntegrationTestBase.AuthenticateAs(memberId, role = "Student")` exist for protected endpoints. Auth tests themselves do not need them.

Files: `tests/CampusMarket.IntegrationTests/Auth/RegisterTests.cs` and `Auth/LoginTests.cs`.

Register (5 tests):
- valid body → 201, `Location` header, the email comes back in lowercase and the name trimmed, no password in the response; the member is in the database with a non-empty `PasswordHash` different from the password.
- weak password → 400, nothing saved.
- email without `@` → 400, nothing saved.
- name too short → 400, nothing saved.
- email already used, sent with different casing (the existing member is put in the database directly) → 409, still exactly one member.
- - `RegisterRequest` now has `confirmPassword`. Update the existing register tests so the body sends the same value as `password`. Add: `confirmPassword` different from `password` → 400 `Auth.PasswordsDoNotMatch`, nothing saved.

Login (6 tests). Arrange: build the member with `Member.Register` and a real `AspNetPasswordHasher`, and put it in the database directly (helper `BuildMemberWithPassword(email, password)`). Do not call `/auth/register` in login tests.
- valid credentials → 200, non-empty `token`, `expiresAt` after the fixed test time.
- unknown email → 401.
- wrong password → 401.
- invalid email format → 401.
- empty password → 401.
- rate limit: 5 login calls, then the 6th → 429 `TooManyRequests`. Put the 5 calls in a private helper `ExhaustLoginRateLimitAsync`. Every test gets a fresh factory, so the limit never leaks into other tests.

Rules:
- 401 responses for login must all look the same (same error code), whatever the reason.
- Never hard-code a token string; never read `appsettings.Development.json` from tests.

## Feature: Listing search and paging (Diana)

This feature changes two facts above: `GET /api/v1/listings` now takes query parameters and **can return 400**, and the body has `items`, `count`, `totalCount`, `page`, `pageSize`. For `GetListings` only, the "no failure path" note in section 5 no longer applies. `GetMembers` is unchanged.

Endpoint: `GET /api/v1/listings?category=&minPrice=&maxPrice=&search=&page=&pageSize=`. Every parameter is optional; defaults are `page=1`, `pageSize=20`. Public, no `AuthenticateAs`.
Only `Active` listings are returned. Publish a listing in the domain before seeding it (`listing.Publish()`); never call the publish endpoint, which needs a login. 

File: `tests/CampusMarket.IntegrationTests/Listings/GetListingsTests.cs`. Keep the two existing tests and add the new ones to the same class.

Arrange: seed three listings with `SeedAsync`, each with its own fixed `CreatedAt` (the class `CreatedAt`, plus 1 hour, plus 2 hours) and the same `SellerId`, each one published with `listing.Publish()` before `SeedAsync`:
- `"OOP textbook"`, `Textbook`, 40
- `"oop problem set"`, `Textbook`, 15
- `"Scientific calculator"`, `Electronics`, 120

Tests to add (status, body, then the database still has exactly 3 listings):
- one `Draft` and one published listing seeded, no parameters → 200, only the published one, `totalCount` 1.
- `?search=OOP` → 200, the two OOP listings (case is ignored).
- `?category=Textbook&minPrice=20&maxPrice=100&search=oop` → 200, only `"OOP textbook"`.
- `?minPrice=40&maxPrice=40` → 200, only `"OOP textbook"` (limits are inclusive).
- no parameters → 200, the three listings newest first, `page` 1, `pageSize` 20, `totalCount` 3.
- `?page=2&pageSize=2` → 200, one item (the oldest), `count` 1, `totalCount` 3, `page` 2, `pageSize` 2.
- `?page=0` → 400, `Error` with code `Listings.InvalidPage`, type `Validation`.
- `?pageSize=101` → 400, `Listings.InvalidPageSize`, type `Validation`.
- `?minPrice=100&maxPrice=10` → 400, `Listings.InvalidPriceRange`, type `Validation`.
- `?category=Abc` → 400. This one is rejected by ASP.NET Core before the handler runs, so check only the status code, not an `Error` body.

Rules for this feature:
- Build the query string exactly as a client would send it, in the URL of `Client.GetAsync`.
- Read the success body into `GetListingsResponse` and check the order of `items` by id, not only their count.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Ownership (Anca)

This feature changes facts from section 1: POST, PUT and DELETE now need a login, and the API can return **401** and **403**. `ErrorType` also has `Forbidden`. GET endpoints stay public.

Who may call what (read the endpoints in `Features/` before generating):

| Slice | Who may call it | New failures |
|---|---|---|
| `CreateListing` | anyone logged in; `SellerId` comes from the token, it is no longer in `CreateListingRequest` | 401 |
| `UpdateListing`, `DeleteListing` | the seller or an Admin | 401; 403 `Listing.NotOwner`, type `Forbidden` |
| `CreateMember` | Admins only (`RequireAuthorization("Admin")`) | 401; 403 with an **empty body** (the authorization middleware answers, not the handler) |
| `UpdateMember`, `DeleteMember` | the member themself or an Admin | 401; 403 `Member.NotOwner`, type `Forbidden` |

401 always has an empty body. Log in with `AuthenticateAs(memberId)` or `AuthenticateAs(memberId, "Admin")` from `IntegrationTestBase`, in the Arrange, before the one HTTP call. A test without `AuthenticateAs` is a test with no token.

Update the existing tests in `Listings/CreateListingTests.cs`, `UpdateListingTests.cs`, `DeleteListingTests.cs`, `Members/CreateMemberTests.cs`, `UpdateMemberTests.cs`, `DeleteMemberTests.cs` (do not delete any):
- listings: `AuthenticateAs(SellerId)`. `CreateListingRequest` has no `SellerId` any more: check that the body and the saved listing have the `SellerId` of the token.
- `CreateMember`: `AuthenticateAs(AdminId, "Admin")` with a fixed `AdminId`.
- `UpdateMember`, `DeleteMember`: `AuthenticateAs(member.Id)`, the member changes their own profile.
- tests with an unknown id: log in as `OtherStudentId`; the API answers 404 before it checks the owner.

Tests to add (status, body, then the database):
- `CreateListingTests`: no token → 401, no listing saved.
- `UpdateListingTests`: no token → 401, listing unchanged; another student → 403 `Listing.NotOwner`, listing unchanged; an Admin who is not the seller → 204, the new values saved, `Version` 2; unknown id → 404 `Listing.NotFound`, the seeded listing unchanged.
- `DeleteListingTests`: no token → 401, listing still there; another student → 403 `Listing.NotOwner`, listing still there; an Admin → 204, listing gone.
- `CreateMemberTests`: no token → 401, no member saved; a student → 403 (check only the status), no member saved; Admin with an email already used (seed the member first, send it with different casing) → 409 `Member.EmailTaken`, still exactly one member.
- `UpdateMemberTests`: no token → 401, member unchanged; another member → 403 `Member.NotOwner`, member unchanged; an Admin → 204, the new values saved; unknown id → 404 `Member.NotFound`; a new email that another member already uses → 409 `Member.EmailTaken`, both members unchanged.
- `DeleteMemberTests`: no token → 401, member still there; another member → 403 `Member.NotOwner`, member still there; an Admin → 204, member gone.

Rules for this feature:
- Use fixed ids for the people: `SellerId` (already in the listing classes), `OtherStudentId = Guid.Parse("22222222-2222-2222-2222-222222222222")`, `AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333")`. Members do not need to exist in the database to log in: the token is enough.
- Read a 403 body from the handler into `Error` and check `Code` and `Type` (`Forbidden`). For 401, and for the 403 of `CreateMember`, check only the status code.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Reservations (Sara)

New endpoints (read them in `Features/` before generating). All of them need a login: without `AuthenticateAs` the answer is 401 with an empty body.

| Slice | Route | Who may call it | Success | Failures |
|---|---|---|---|---|
| `PublishListing` | `POST /api/v1/listings/{id}/publish` | the seller or an Admin | 204 | 401; 403 `Listing.NotOwner`; 404 `Listing.NotFound`; 400 `Listing.NotDraft` |
| `ReserveListing` | `POST /api/v1/listings/{id}/reservations` | anyone logged in; the buyer is the user in the token | 201 + reservation (`id`, `listingId`, `buyerId`, `createdAt`, `expiresAt`, `status`) + `Location` ending in `/api/v1/members/me/reservations` | 401; 404 `Listing.NotFound`; 404 `Member.NotFound`; 400 `Listing.NotActive`, `Reservation.OwnListing`, `Reservation.LimitReached` |
| `CancelReservation` | `DELETE /api/v1/listings/{id}/reservations/{reservationId}` | the buyer, the seller or an Admin | 204 | 401; 403 `Reservation.NotAllowed`; 404 `Listing.NotFound`, `Reservation.NotFound`; 400 `Reservation.NotActive` |
| `GetMyReservations` | `GET /api/v1/members/me/reservations` | anyone logged in; only their own reservations | 200 `{ items, count }`, each item `reservationId`, `listingId`, `listingTitle`, `price`, `status`, `createdAt`, `expiresAt` | 401 |

`ReservationStatus` values: Active, Cancelled, Expired, Completed.

Files: `Listings/PublishListingTests.cs`, `Listings/ReserveListingTests.cs`, `Listings/CancelReservationTests.cs`, `Members/GetMyReservationsTests.cs`.

Arrange:
- Seed the listing with `SeedAsync`: `Listing.Create(SellerId, ...)`, then `Publish()` for an `Active` listing, and `Reserve(buyer.Id, CreatedAt)` for a reserved one, all in the domain before `SeedAsync`.
- The buyer must exist for `ReserveListing`: seed a `Member` (`Member.Create(...).Value`) and log in as `AuthenticateAs(buyer.Id)`.
- Fixed ids as in the ownership section: `SellerId`, `OtherStudentId`, `AdminId`.

Tests to add (status, body, then the database):
- PublishListing: the seller → 204, the saved listing is `Active` with `Version` 2; another student → 403 `Listing.NotOwner`, still `Draft`; an Admin → 204; unknown id → 404; an `Active` listing → 400 `Listing.NotDraft`; no token → 401, still `Draft`.
- ReserveListing: a seeded buyer reserves an `Active` listing → 201, the body has the buyer and status `Active`, `expiresAt` is 48 h after `createdAt`, the `Location` header ends with `/api/v1/members/me/reservations`; in the database the listing is `Reserved` and has exactly one reservation for that buyer. Then: the seller reserves their own listing → 400 `Reservation.OwnListing`; a `Draft` listing → 400 `Listing.NotActive`; a logged-in member that is not in the database → 404 `Member.NotFound`; unknown listing → 404; the buyer already has 3 active reservations on 3 other seeded listings → 400 `Reservation.LimitReached`; no token → 401. Every failure: the listing has no new reservation.
- CancelReservation: the buyer cancels → 204, in the database the reservation is `Cancelled` and the listing `Active`; the seller → 204; an Admin → 204; another student → 403 `Reservation.NotAllowed`, still `Active`/`Reserved`; unknown reservation id → 404 `Reservation.NotFound`; a reservation already cancelled → 400 `Reservation.NotActive`; no token → 401.
- GetMyReservations: no token → 401; the buyer with two reservations on two seeded listings → 200, both items, newest first, with the right `listingTitle` and `price`; another student → 200 with an empty list; a reservation created 49 h ago (seed it with `Reserve(buyer.Id, DateTimeOffset.UtcNow.AddHours(-49))`) → status `Expired`, while in the database it is still `Active`.

Rules for this feature:
- Read 403/404/400 bodies into `Error` and check `Code` and `Type`. For 401 check only the status code.
- The reservation's `createdAt` comes from the real clock of the API: never compare it to a fixed time, only check `expiresAt - createdAt` is 48 h.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.


## Feature: Admin seed (Carina)

Production code (written by hand, read it before generating):
- `src/CampusMarket.Api/CampusMarketSetup.cs`, method `SeedAdmin`: when `Seed:AdminEmail` and `Seed:AdminPassword` are both set, it normalizes the email with `Email.Create` (trim + lower case, the same as Register), returns without creating anything when the email is invalid, looks for a member with the same `Email`, and creates an Admin only when none exists. `Program.cs` runs it at startup through `EnsureCampusMarketDatabase()`.
- `src/CampusMarket.Api/Domain/Members/Email.cs`.

Test host:
- `CampusMarketApiFactory` sets `Seed:AdminEmail` to `""`, so the seed never runs in the other tests. Do not change the factory or `IntegrationTestBase`.
- To turn the seed on in one test, start a second copy of the API on the same database with `Factory.WithWebHostBuilder(builder => { builder.UseSetting("Seed:AdminEmail", email); builder.UseSetting("Seed:AdminPassword", password); })`. It uses the same database as `Factory`, so `SeedAsync` and `QueryDbAsync` see the same data. The copy starts, and the seed runs, at its first `CreateClient()`. Dispose every copy with `await using`.
- Put this in one private helper `WithAdminSeed(string adminEmail, string adminPassword = AdminPassword)` that returns `WebApplicationFactory<Program>`. Always set both settings in the test; never rely on `appsettings.Development.json`.
- Fixed data: `private const string AdminPassword = "admin-secret12";` and the class `CreatedAt`.

File: `tests/CampusMarket.IntegrationTests/Auth/SeedAdminTests.cs` (new), class `SeedAdminTests : IntegrationTestBase`.

Tests to add (status, body, then the database). In every test the Act is the one HTTP call made with the client of the seeded copy:
- `"  Admin@Campus.Test  "` in the config → login with `admin@campus.test` and `AdminPassword` → 200, non-empty `token`; exactly one member, `Email.Value` is `admin@campus.test`, `Role` is `MemberRole.Admin`.
- the app starts twice with `"Admin@Campus.Test"` (Arrange: start a first copy with `CreateClient()` and dispose it; Act: start a second copy and log in) → 200; still exactly one member. This is the case from issue #44: before the fix, the second start failed on the unique email index.
- an Admin already in the database (seeded with `Member.Register("Admin", "admin@campus.test", new AspNetPasswordHasher().Hash(AdminPassword), CreatedAt, MemberRole.Admin)`) and `"Admin@Campus.Test"` in the config → login 200; still exactly one member, with the id of the seeded one.
- `"not-an-email"` in the config → `GET /health` → 200 with the body `Healthy`; no member saved.
- a valid email and an empty password in the config → `GET /health` → 200 with the same body; no member saved.

Code review v5, row 11 (`REVIEW.md`): in `Auth/LoginTests.cs` three 401 tests check only the status and the body. Add the database check at the end of each one, the same way `Given_UnknownEmail_When_LoggingIn_Then_Returns401` does it (`CountAsync` on `db.Set<Member>()`), and change nothing else in them:
- `Given_WrongPassword_When_LoggingIn_Then_Returns401` → 1 member.
- `Given_InvalidEmailFormat_When_LoggingIn_Then_Returns401` → 0 members (it seeds nothing).
- `Given_EmptyPassword_When_LoggingIn_Then_Returns401` → 1 member.

Rules for this feature:
- Keep every existing test and its name.
- Never read `appsettings.Development.json` from tests and never hard-code a token.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.
## Feature: Price suggestion (Sara)

Endpoint: `POST /api/v1/listings/price-suggestion`, needs a logged-in user, body `{ title, description?, category, condition }`, returns `200 { suggestedPrice }` (whole lei, at least 1). It is a query: nothing is saved.

The integration tests use the **real** model `price-regression.zip`, which the API project copies to the output folder `ml-models/`. Do not replace `IPriceSuggester` in the test factory.

File: `Listings/SuggestPriceTests.cs`, using the same base class and the same login helper as the other listing tests.

Tests to add:
- Logged in, a laptop (`"Laptop Lenovo ThinkPad T480, i5, 16GB RAM"`, `Electronics`, `New`) → 200, `suggestedPrice` is a whole number ≥ 1.
- The model separates cheap from expensive items: the laptop above (`New`) gets a higher price than course notes (`"Notite Analiza matematica anul 1"`, `Notes`, `Worn`).
- No token → 401.
- Empty title → 400 `Listing.TitleEmpty`; description of 1001 characters → 400 `Listing.DescriptionTooLong`.
- An unknown condition in the JSON (`"condition": "Used"`) → 400 (only the status code: the body is produced by ASP.NET, not by our handler).
- After any of these requests, the database still has 0 listings.

Rules for this feature:
- Never assert an exact price: the model can be retrained. Only assert ≥ 1, whole number, and the laptop-vs-notes relation.

## Feature: Confirm sale (Sara)

Endpoint: `POST /api/v1/listings/{id}/reservations/{reservationId}/confirm`, logged in, 204 on success; 404 (`Listing.NotFound`, `Reservation.NotFound`), 403 `Listing.NotOwner`, 400 (`Reservation.NotActive`, `Reservation.Expired`), 401 without a token. `PUT /api/v1/listings/{id}` on a sold listing → 400 `Listing.Sold`.

File: `Listings/ConfirmSaleTests.cs`, same base class and login helper as the other reservation tests.

Arrange: seed the seller and the buyer, a listing that is published and reserved by the buyer (`Reserve(BuyerId, time)`), with `SeedAsync`. The API uses the real clock: for a normal reservation reserve at the current UTC time; for an expired one reserve 49 hours in the past.

Tests to add (status, body, then the database):
- The seller confirms → 204; in the database the listing is `Sold`, its `Version` went up by 1 and the reservation is `Completed`.
- Afterwards the buyer's `GET /api/v1/members/me/reservations` shows the reservation with status `Completed`.
- An Admin who is not the seller → 204.
- The buyer → 403 `Listing.NotOwner`; another member → 403 `Listing.NotOwner`; no token → 401. Listing still `Reserved`.
- Unknown listing → 404 `Listing.NotFound`; unknown reservation → 404 `Reservation.NotFound`.
- Confirming twice → the second is 400 `Reservation.NotActive`.
- A reservation made 49 hours ago → 400 `Reservation.Expired`; listing still `Reserved`, reservation still `Active`.
- After the sale: `PUT` on the listing → 400 `Listing.Sold`, nothing changed; another member reserving it → 400 `Listing.NotActive`.

Rules for this feature:
- Read 400/403/404 bodies into `Error` and check `Code` and `Type`; for 401 only the status code.
- Every test checks the database at the end.

## Feature: Reservation expiry (Sara)

Production code (read it before generating):
- `Infrastructure/Background/ReservationExpiryService.cs`: a `BackgroundService` that runs `ExpireReservationsCommand` every `ReservationExpiry:Interval` in a new DI scope. It is registered only when `ReservationExpiry:Enabled` is true.
- `CampusMarketApiFactory` sets `ReservationExpiry:Enabled` to `false`, so the job never runs in the other tests. Do not change the factory or `IntegrationTestBase`.

File: `Listings/ReservationExpiryTests.cs`, class `ReservationExpiryTests : IntegrationTestBase`.

Test host: to turn the job on in one test, start a second copy of the API on the same database with `Factory.WithWebHostBuilder(builder => { builder.UseSetting("ReservationExpiry:Enabled", "true"); builder.UseSetting("ReservationExpiry:Interval", "00:00:00.200"); })`, the same way the Admin seed tests do. The copy starts at its first `CreateClient()`; dispose it with `await using`.

Arrange: seed the seller, the buyers and listings published and reserved with `SeedAsync`. The API uses the real clock: an expired reservation is reserved 49 hours in the past, a valid one 1 hour in the past.

Tests to add:
- With the job on, one expired and one valid reservation → poll the database every 100 ms, for at most 5 seconds, until the expired reservation is `Expired`; then: that listing is `Active` with `Version` + 1, and the valid reservation is still `Active` on a `Reserved` listing. Fail with a clear message when 5 seconds pass.
- After the job expired the reservation, another member reserves the listing → 201.
- With the job off (the normal factory), an expired reservation stays `Active` in the database, but the buyer's `GET /api/v1/members/me/reservations` shows it as `Expired` (computed when it is read).

Rules for this feature:
- Never use a fixed `Task.Delay` as the assertion: poll the database with a timeout.
- Every test checks the database at the end.
- The copy of the API with the job on runs a tick every 200 ms on the same database as `Factory`. PostgreSQL has no database lock, so a read and the job's write never fail each other; the copy is still stopped before the Act and the assertions, so no background tick changes the data while the test checks it. Start it with `await using (var withJob = WithExpiryJob()) { withJob.CreateClient(); ... }`, poll inside that block until the reservation is `Expired`, and leave the block (the job stops) before the Act and the assertions. In "another member reserves", the Act is sent with the normal `Client` after `AuthenticateAs(...)`, where the job is off.
- The polling helper reads the status every 100 ms until the timeout and returns the last value read. It has no `try`/`catch`: a read never collides with the job's write on PostgreSQL, so there is no exception to swallow (no `SqliteException`, no `NpgsqlException` handling). A read that throws fails the test with its own message.



## Feature: Error handling (Anca)

This feature changes facts from section 4 and from the feature sections above. Answers that ASP.NET writes by itself, which had an empty body until now, are now **ProblemDetails** (`Content-Type: application/problem+json`). Read `Infrastructure/ErrorHandling/` and `Program.cs` before generating.

| Where the error comes from | Body |
|---|---|
| a handler (`Result` failure: 400, 403 `*.NotOwner`, 404, 409 `Member.EmailTaken`) | **unchanged**: `{ code, message, type }`, read into `Error` |
| no token (401), the `Admin` policy (the 403 of `CreateMember`), an unknown route (404), a known route with the wrong HTTP method (405), JSON that cannot be read, such as an unknown enum value (400), the login rate limit (429) | ProblemDetails with `status`, `title`, `instance` (the request path), `traceId` and `code`: `Auth.Unauthorized`, `Auth.Forbidden`, `Route.NotFound`, `Request.MethodNotAllowed`, `Request.Invalid`, `Request.TooManyRequests` |
| `DbUpdateConcurrencyException` | 409 ProblemDetails, `code` `Concurrency.Conflict` |
| any other exception | 500 ProblemDetails, `code` `Server.Error`, `detail` `"An unexpected error occurred."`, never the exception message |

The rules "401 always has an empty body" and "for 401 (and the 403 of `CreateMember`, and the 400 of an unknown enum) check only the status code" in the sections above no longer hold: this section replaces them.

Helpers to add in `Infrastructure/` of the test project:
- `ProblemResponse.cs`: `public sealed record ProblemResponse(int Status, string Title, string Instance, string Code, string TraceId);`, read with `ReadFromJsonAsync<ProblemResponse>(Json)`.
- `ConcurrentEditUnitOfWork.cs`: implements `IUnitOfWork`, gets `CampusMarketDbContext` in its constructor. In `CommitAsync` it first runs `await db.Database.ExecuteSqlRawAsync("UPDATE Listings SET Version = Version + 1", ct)` (another user changed the row a moment earlier), then returns `await db.SaveChangesAsync(ct)`, so EF Core's own `Version` check throws a real `DbUpdateConcurrencyException`.
- `ThrowingUnitOfWork.cs`: implements `IUnitOfWork`; `CommitAsync` throws `new InvalidOperationException("secret: Data Source=prod.db")`.
- To use one of them in a test, create the client in the Arrange: `var client = Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped<IUnitOfWork, ConcurrentEditUnitOfWork>())).CreateClient();`, log it in with the same `Authorization: Bearer` header that `AuthenticateAs` sets (`TestTokens.Create(...)`), and send the one HTTP call with it. `SeedAsync` and `QueryDbAsync` keep working: both clients use the same database.

Every ProblemDetails test checks: the status code; `response.Content.Headers.ContentType!.MediaType` is `application/problem+json`; `Status` and `Code`; `Instance` is the request path; `TraceId` is not empty; then the database.

Update the existing tests (do not delete or rename any; keep their database checks):
- every no-token test (`Given_NoToken_...` in `CreateListingTests`, `UpdateListingTests`, `DeleteListingTests`, `PublishListingTests`, `ReserveListingTests`, `CancelReservationTests`, `ConfirmSaleTests`, `CreateMemberTests`, `UpdateMemberTests`, `DeleteMemberTests`, `GetMyReservationsTests`, `SuggestPriceTests`): instead of the empty body, check the ProblemDetails with `code` `Auth.Unauthorized`.
- `CreateMemberTests`, a student → 403: ProblemDetails with `code` `Auth.Forbidden`.
- `LoginTests`, the 429 test: ProblemDetails with `code` `Request.TooManyRequests`.
- `SuggestPriceTests`, the unknown condition `"Used"`: ProblemDetails with `code` `Request.Invalid`.

Tests to add, in a new file `ErrorHandling/ErrorHandlingTests.cs` (fixed `SellerId` and `OtherStudentId` as in the other classes):
- `GET /api/v1/does-not-exist` → 404 ProblemDetails `Route.NotFound`, `Instance` `/api/v1/does-not-exist`.
- `DELETE /api/v1/listings` (the route exists only for GET and POST) → 405 ProblemDetails `Request.MethodNotAllowed`.
- Logged in as `SellerId`, `POST /api/v1/listings` with `"category": "Banana"` → 400 ProblemDetails `Request.Invalid`; no listing saved.
- A seeded draft of `SellerId`, client with `ConcurrentEditUnitOfWork`, the seller publishes it → 409 ProblemDetails `Concurrency.Conflict`; in the database the listing is still `Draft` and its `Version` is 2 (only the other user's change was saved).
- A seeded draft, client with `ThrowingUnitOfWork`, the seller publishes it → 500 ProblemDetails `Server.Error`, `detail` `"An unexpected error occurred."`, and the raw body does not contain `"secret"`; the listing is still `Draft` with `Version` 1.
- Handler errors keep their format: `OtherStudentId` publishes the seller's draft → 403, `Content-Type` media type is `application/json` (not `problem+json`), body read into `Error` with `Code` `Listing.NotOwner` and `Type` `Forbidden`; listing unchanged.

Rules for this feature:
- Never assert the `title` or `type` text of a ProblemDetails: ASP.NET writes them.
- The fakes live only in `tests/CampusMarket.IntegrationTests/Infrastructure/`; never replace `IUnitOfWork` in `CampusMarketApiFactory` for all tests.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Health check (Sara)

Endpoint: `GET /health`, outside `/api/v1`, no login. `AddHealthChecks().AddDbContextCheck<CampusMarketDbContext>()` in `CampusMarketSetup` and `app.MapHealthChecks("/health")` in `Program.cs`: it answers 200 with the plain text body `Healthy` when the API can reach the database (503 `Unhealthy` when it cannot). It is used by Docker; it reads nothing and writes nothing.

File: `Health/HealthCheckTests.cs`, class `HealthCheckTests : IntegrationTestBase`.

Tests to add:
- No token → 200, `Content-Type` media type `text/plain`, body exactly `Healthy`; the database is unchanged (0 listings, 0 members).
- With a student token (`AuthenticateAs(...)`) → still 200 `Healthy`: the endpoint does not depend on the user.
- `GET /api/v1/health` → 404 ProblemDetails `Route.NotFound`: the health check is not part of the versioned API.

Rules for this feature:
- Read the body with `ReadAsStringAsync()`, never as JSON: the health check writes plain text.
- Do not try to make the database unreachable; the 503 case is not tested.

## Feature: Favorites (Anca)

Endpoints, all under `/api/v1/members/me/favorites` and all need a login (the member is the user in the token):

| Request | Success | Failures |
|---|---|---|
| `POST /api/v1/members/me/favorites/{listingId}` | 201, body `{ id, listingId, createdAt }`, `Location` ends with `/api/v1/members/me/favorites` | 404 `Listing.NotFound`; 404 `Member.NotFound` (the member in the token is not in the database); 400 `Favorite.OwnListing`; 400 `Favorite.ListingNotAvailable` (a draft); 409 `Favorite.AlreadyExists`; 401 |
| `DELETE /api/v1/members/me/favorites/{listingId}` | 204, empty body | 404 `Favorite.NotFound` (also when only another member saved that listing); 401 |
| `GET /api/v1/members/me/favorites?page=&pageSize=` | 200 `{ items, count, totalCount, page, pageSize }`; each item `{ listingId, title, category, condition, price, status, favoritedAt }`, newest first | 400 `Favorites.InvalidPage`, `Favorites.InvalidPageSize`; 401 |

Read `Features/Favorites/` and `Infrastructure/Persistence/Configurations/FavoriteConfiguration.cs` before generating. The `Favorites` table has foreign keys to `Members` and `Listings` with cascade delete, so the member who saves a listing **must be seeded** (unlike the other features, a token alone is not enough), and deleting a listing deletes its favorites.

Files: `Favorites/AddFavoriteTests.cs`, `Favorites/RemoveFavoriteTests.cs`, `Favorites/GetMyFavoritesTests.cs`, same base class and login helper as the other classes. Read the response bodies into `AddFavoriteResponse` and `GetMyFavoritesResponse` from `Features/Favorites/`.

Arrange: seed the member with `Member.Create(...).Value` and log in with `AuthenticateAs(member.Id)`; a listing of the fixed `SellerId` is `Listing.Create(...).Value` then `Publish()`; a favorite is `Favorite.Create(member.Id, listing, createdAt).Value` with a fixed `createdAt` (for example `CreatedAt.AddHours(1)`), seeded together with the member and the listing in one `SeedAsync`.

Tests to add (status, body, then the database through `db.Set<Favorite>()`):
- `AddFavoriteTests`: a published listing → 201 with the listing id and `Location`, one favorite saved with this member and listing; the same listing twice (seed the favorite first) → 409 `Favorite.AlreadyExists`, still one favorite; a draft → 400 `Favorite.ListingNotAvailable`, no favorite; the seller (seed the seller as a member and create the listing with `seller.Id`) → 400 `Favorite.OwnListing`, no favorite; unknown listing → 404 `Listing.NotFound`; logged in as a member that is not in the database → 404 `Member.NotFound`, no favorite; no token → 401 ProblemDetails `Auth.Unauthorized`, no favorite.
- `RemoveFavoriteTests`: a saved favorite → 204, empty body, the favorite is gone and the listing is still there; a listing the member never saved → 404 `Favorite.NotFound`; another member removes it (seed a second member, log in as them) → 404 `Favorite.NotFound`, the first member's favorite is still there; no token → 401 ProblemDetails `Auth.Unauthorized`, the favorite is still there.
- `GetMyFavoritesTests`: no favorites → 200, `count` 0, `totalCount` 0, empty `items`; two favorites → newest first, every field of the items checked against the seeded listings and `favoritedAt` equal to the favorite's `CreatedAt`; another member's favorite is not returned; three favorites with `?page=2&pageSize=2` → one item (the oldest), `count` 1, `totalCount` 3, `page` 2, `pageSize` 2; `?page=0` → 400 `Favorites.InvalidPage`; `?pageSize=101` → 400 `Favorites.InvalidPageSize`; no token → 401 ProblemDetails `Auth.Unauthorized`. The database is unchanged after every call.
- Cascade, in `RemoveFavoriteTests`: the seller deletes the listing (`DELETE /api/v1/listings/{id}` logged in as `SellerId`) → 204, and the member's favorite for it is gone from the database.

Rules for this feature:
- Read 400/404/409 bodies into `Error` and check `Code` and `Type`; 401 bodies are ProblemDetails, as in "Feature: Error handling (Anca)".
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Refresh token and logout (Carina)

Endpoints (`Features/Auth/`): `POST /api/v1/auth/refresh` and `POST /api/v1/auth/logout`, both with the body `{ "refreshToken" }`. They are public: never use `AuthenticateAs` in these tests, because the refresh token itself is the proof. Login now also returns `refreshToken`.

| Slice | Success | Failures |
|---|---|---|
| Login | 200 `{ token, expiresAt, refreshToken }` | 401, 429 (unchanged) |
| Refresh | 200 `{ token, expiresAt, refreshToken }` with a new refresh token | 401 `Auth.InvalidRefreshToken`, type `Validation` |
| Logout | 204, empty body | 401 `Auth.InvalidRefreshToken`, type `Validation` |

The database stores only the SHA-256 hash, in the table `RefreshTokens` (entity `RefreshToken` with `MemberId`, `TokenHash`, `CreatedAt`, `ExpiresAt`, `RevokedAt`). `RefreshToken.Hash(plainToken)` gives the stored value.

Arrange:
- Seed the member with `BuildMemberWithPassword` (as in `LoginTests`) and the token with `RefreshToken.Create(member.Id, "plain-refresh-token", ...)` through `SeedAsync`. Never call `/auth/login` to get a refresh token in the refresh or logout tests.
- The API uses the real clock, so build the token times from `DateTimeOffset.UtcNow`: active = created now; expired = created 8 days ago; revoked = created now and `Revoke(DateTimeOffset.UtcNow)` before `SeedAsync`.
- The access token lasts 15 minutes. Read `var before = DateTimeOffset.UtcNow;` in the Arrange and, after the call, check that `expiresAt` is between `before.AddMinutes(15)` and `DateTimeOffset.UtcNow.AddMinutes(15)`. This window is the only allowed use of the real clock in an assertion.

Files and tests (status, body, then the database):
- `Auth/LoginTests.cs`: in `Given_ValidCredentials_When_LoggingIn_Then_Returns200WithToken`, also check a non-empty `refreshToken`, `expiresAt` inside the 15-minute window, and in the database exactly one `RefreshToken` for the member with `TokenHash` = `RefreshToken.Hash(body.RefreshToken)` (so the plain token is not stored) and `RevokedAt` null. Change nothing else in the existing tests.
- `Auth/RefreshTests.cs` (new):
    - active token → 200, non-empty `token`, a `refreshToken` different from the one sent, `expiresAt` inside the 15-minute window; in the database the old token has `RevokedAt` set and the member has exactly 2 tokens, the new one with `TokenHash` = `RefreshToken.Hash(body.RefreshToken)` and `RevokedAt` null.
    - revoked (already used) token → 401 `Auth.InvalidRefreshToken`; still exactly 1 token, unchanged.
    - expired token → 401; still exactly 1 token, `RevokedAt` still null.
    - unknown token (only the member is seeded) → 401; 0 tokens.
    - empty string → 401; 0 tokens.
    - a token whose member does not exist (seed only the token) → 401; the token is not revoked.
- `Auth/LogoutTests.cs` (new):
    - active token → 204, empty body; in the database `RevokedAt` is set.
    - token already revoked → 401 `Auth.InvalidRefreshToken`; the token is unchanged.
    - unknown token → 401; 0 tokens.
    - empty string → 401.

Rules for this feature:
- Read every 401 body into `Error` and check `Code` and `Type`.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Category suggestion (Anca)

Endpoint: `POST /api/v1/listings/category-suggestion`, needs a logged-in user, body `{ title, description? }`, returns `200 { category, confidence }` (`category` is one of the `Category` names as a string, `confidence` is between 0 and 1). It is a query: nothing is saved.

The integration tests use the **real** model `category-classification.zip`, which the API project copies to the output folder `ml-models/`. Do not replace `ICategorySuggester` in the test factory. Read the body into `SuggestCategoryResponse` from `Features/Listings/SuggestCategory/`.

File: `Listings/SuggestCategoryTests.cs`, using the same base class and the same login helper as the other listing tests (`SuggestPriceTests` is the closest example).

Tests to add:
- Logged in, a laptop (`"Laptop Lenovo ThinkPad T480, i5, 16GB RAM"`, description `"Bateria tine 4 ore."`) → 200, `category` is `Electronics`, `confidence` between 0 and 1.
- Course notes (`"Notite Analiza matematica anul 1"`, no description) → 200, `category` is `Notes`.
- No token → 401 ProblemDetails `Auth.Unauthorized`.
- Empty title (`"   "`) → 400 `Listing.TitleEmpty`; description of 1001 characters → 400 `Listing.DescriptionTooLong`.
- After any of these requests, the database still has 0 listings.

Rules for this feature:
- Never assert an exact confidence: the model can be retrained. Only assert the category for the two clear examples and that the confidence is between 0 and 1.
- Read 400 bodies into `Error` and check `Code` and `Type`; 401 bodies are ProblemDetails, as in "Feature: Error handling (Anca)".
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Spam and moderation (Anca)

Endpoints:

| Request | Who | Success | Failures |
|---|---|---|---|
| `POST /api/v1/listings/{listingId}/reports`, body `{ reason }` | any logged-in member (the reporter is the user in the token) | 201, body `{ id, listingId, createdAt }`, no `Location` | 404 `Listing.NotFound`; 404 `Member.NotFound`; 400 `Report.OwnListing`, `Report.ListingNotAvailable`, `Report.ReasonEmpty`, `Report.ReasonTooLong`; 409 `Report.AlreadyExists`; 401 |
| `GET /api/v1/moderation/listings?page=&pageSize=` | Admins only | 200 `{ items, count, totalCount, page, pageSize }`; each item `{ listingId, title, sellerId, status, reportCount, flaggedAsSpam, spamProbability, lastReportedAt, reasons }` | 400 `Moderation.InvalidPage`, `Moderation.InvalidPageSize`; 401; 403 |
| `POST /api/v1/moderation/listings/{listingId}/hide` | Admins only | 204, empty body | 404 `Listing.NotFound`; 400 `Listing.AlreadyHidden`, `Listing.CannotHide`; 401; 403 |

Also: `POST /api/v1/listings/{id}/publish` now runs the **real** spam model (`spam-detection.zip`, copied to `ml-models/`). A listing that looks like spam is still published (204) but gets an automatic report (`ReporterId` null, `SpamProbability` set). Do not replace `ISpamDetector` in the test factory. A hidden listing cannot be added to favorites (400 `Favorite.ListingNotAvailable`) and is not in `GET /api/v1/members/me/favorites`.

Read `Features/Moderation/`, `Domain/Reports/` and `Infrastructure/Persistence/Configurations/ReportConfiguration.cs` before generating. The `Reports` table has foreign keys to `Listings` and `Members` with cascade delete, so the member who reports **must be seeded** (like favorites). An Admin is logged in with `AuthenticateAs(id, "Admin")` from `IntegrationTestBase`; the admin does not need to be in the database.

Files: `Moderation/ReportListingTests.cs`, `Moderation/GetReportedListingsTests.cs`, `Moderation/HideListingTests.cs`, `Moderation/SpamOnPublishTests.cs` (new), and one test added to `Favorites/AddFavoriteTests.cs` and one to `Favorites/GetMyFavoritesTests.cs`. Read the bodies into the response records from `Features/Moderation/`.

Arrange: a published listing of the fixed `SellerId` is `Listing.Create(...).Value` then `Publish()`; a hidden one also `Hide()`. A user report is `Report.Create(member.Id, listing, "reason", createdAt).Value`, an automatic one `Report.CreateAutomatic(listing.Id, 0.9, createdAt)`, with a fixed `createdAt`, seeded together with the member and the listing in one `SeedAsync`.

Tests to add (status, body, then the database through `db.Set<Report>()` and `db.Set<Listing>()`):
- `ReportListingTests`: a published listing → 201 with the listing id, one report saved with this reporter and the trimmed reason; the same member again (seed the report first) → 409 `Report.AlreadyExists`, still one report; the seller → 400 `Report.OwnListing`; a draft → 400 `Report.ListingNotAvailable`; reason `"   "` → 400 `Report.ReasonEmpty`; unknown listing → 404 `Listing.NotFound`; logged in as a member that is not in the database → 404 `Member.NotFound`; no token → 401 ProblemDetails `Auth.Unauthorized`. No report is saved in any failure.
- `GetReportedListingsTests`: as Admin, a listing with two user reports and another with one automatic report → 200, the first has `reportCount` 2 and `flaggedAsSpam` false, the second `flaggedAsSpam` true and `spamProbability` 0.9; a hidden listing with reports is not in the list; `?page=0` → 400 `Moderation.InvalidPage`; `?pageSize=101` → 400 `Moderation.InvalidPageSize`; as a student → 403 ProblemDetails `Auth.Forbidden`; no token → 401 ProblemDetails `Auth.Unauthorized`.
- `HideListingTests`: as Admin, a published listing → 204, the listing in the database is `Hidden`; a reserved listing → 204, `Hidden`, and its reservation is `Cancelled`; a hidden listing → 400 `Listing.AlreadyHidden`; a draft → 400 `Listing.CannotHide`; unknown listing → 404 `Listing.NotFound`; as a student (even the seller) → 403 ProblemDetails `Auth.Forbidden`, the listing is unchanged; no token → 401. After hiding, `GET /api/v1/listings` does not return it.
- `SpamOnPublishTests` (real model): the seller publishes a spam draft (title `"BANI RAPIZI, SUNA ACUM!!!"`, description `"Metoda sigura de castig online!!! Suna la 0739 465 387."`, `Other`, price 1) → 204, the listing is `Active` and one report exists for it with `ReporterId` null and `SpamProbability` between 0.5 and 1; a normal draft (`"Manual Algebra liniara, editia 2"`, `"Putin folosit, fara sublinieri."`, `Textbook`, price 40) → 204 and no report.
- Favorites: adding a hidden listing → 400 `Favorite.ListingNotAvailable`, no favorite; a saved favorite whose listing is hidden (seed it hidden) is not in `GET /api/v1/members/me/favorites` (`totalCount` 0).

Rules for this feature:
- Never assert an exact spam probability from the real model: only that it is between 0.5 and 1 for the spam example.
- Read 400/404/409 bodies into `Error` and check `Code` and `Type`; 401 and 403 bodies are ProblemDetails, as in "Feature: Error handling (Anca)".
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Seller reviews (Anca)

Endpoints:

| Request | Who | Success | Failures |
|---|---|---|---|
| `POST /api/v1/listings/{listingId}/reviews`, body `{ rating, comment? }` | the buyer of the sold listing (the reviewer is the user in the token) | 201, body `{ id, listingId, sellerId, rating, comment, createdAt }`, `Location` ends with `/api/v1/members/{sellerId}/reviews` | 404 `Listing.NotFound`; 404 `Member.NotFound`; 400 `Review.SaleNotCompleted`, `Review.InvalidRating`, `Review.CommentTooLong`; 403 `Review.NotBuyer` (any other member, also the seller; body is our `Error`, not ProblemDetails); 409 `Review.AlreadyExists`; 401 |
| `GET /api/v1/members/{id}/reviews?page=&pageSize=` | everyone (no token needed) | 200 `{ memberId, averageRating, reviewCount, items, count, page, pageSize }`; each item `{ id, listingId, reviewerId, rating, comment, createdAt }`, newest first; `averageRating` is null when there are no reviews | 400 `Reviews.InvalidPage`, `Reviews.InvalidPageSize`; 404 `Member.NotFound` |

Read `Features/Reviews/`, `Domain/Reviews/` and `Infrastructure/Persistence/Configurations/ReviewConfiguration.cs` before generating. The `Reviews` table has foreign keys to `Listings` and to `Members` twice (seller and reviewer), all with cascade delete, and a unique index on `ListingId`. So the seller **and** the buyer must be seeded as members.

Files: `Reviews/AddReviewTests.cs`, `Reviews/GetMemberReviewsTests.cs`, same base class and login helper as the other classes. Read the bodies into `AddReviewResponse` and `GetMemberReviewsResponse` from `Features/Reviews/`.

Arrange: seed the seller and the buyer with `Member.Create(...).Value`; a sold listing is `Listing.Create(seller.Id, ...).Value`, `Publish()`, `var reservation = listing.Reserve(buyer.Id, CreatedAt).Value`, `listing.ConfirmSale(reservation.Id, CreatedAt)`. Log in as the buyer with `AuthenticateAs(buyer.Id)`. A review is `Review.Create(buyer.Id, listing, rating, comment, createdAt).Value` with a fixed `createdAt` (for example `CreatedAt.AddHours(1)`), seeded together with the members and the listing in one `SeedAsync`.

Tests to add (status, body, then the database through `db.Set<Review>()`):
- `AddReviewTests`: the buyer of a sold listing, rating 5 and a comment → 201 with the listing id, the seller id, 5, the trimmed comment, and `Location`; one review saved with this listing, seller, reviewer and rating; without a comment → 201 and `comment` null; the same listing again (seed the review first) → 409 `Review.AlreadyExists`, still one review; a listing that is only reserved → 400 `Review.SaleNotCompleted`; rating 0 → 400 `Review.InvalidRating`; another member (seed them) → 403 `Review.NotBuyer` with `Type` `Forbidden`; the seller → 403 `Review.NotBuyer`; unknown listing → 404 `Listing.NotFound`; logged in as a member that is not in the database → 404 `Member.NotFound`; no token → 401 ProblemDetails `Auth.Unauthorized`. No review saved in any failure.
- `GetMemberReviewsTests`: no token, a seller with ratings 5 and 4 → 200, `averageRating` 4.5, `reviewCount` 2, newest first, every field of the items checked; a seller with no reviews → 200, `averageRating` null, `reviewCount` 0, empty `items`; reviews of another seller are not returned; three reviews with `?page=2&pageSize=2` → one item, `count` 1, `reviewCount` 3; `?page=0` → 400 `Reviews.InvalidPage`; `?pageSize=101` → 400 `Reviews.InvalidPageSize`; an unknown member → 404 `Member.NotFound`. The database is unchanged after every call.
- Cascade, in `AddReviewTests`: the seller deletes the sold listing (`DELETE /api/v1/listings/{id}` logged in as the seller) → 204, and its review is gone from the database.

Rules for this feature:
- Read 400/403/404/409 bodies of our handlers into `Error` and check `Code` and `Type`; 401 bodies are ProblemDetails, as in "Feature: Error handling (Anca)".
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Whole project coverage (Anca)

SonarCloud measures the coverage of the whole API (only `Program.cs`, `ml/**` and the migrations are left out), not only of `Domain/` and the handlers. After every test project runs, these lines are still not covered. Add the tests below and nothing else; keep every existing test.

Production code (read it before generating):
- `Infrastructure/Persistence/Ef*Repository.cs` (`EfListingRepository`, `EfMemberRepository`, `EfFavoriteRepository`, `EfReportRepository`, `EfReviewRepository`): `AddAsync` returns `false` without adding when an entity with the same `Id` is already in the database, otherwise it adds it (saved at the next `SaveChangesAsync`) and returns `true`. The domain always creates a new `Guid`, so no HTTP request can reach the `false` branch.
- `Features/Listings/CreateListing/CreateListingEndpoint.cs`: maps `ErrorType.Conflict` (`Listing.Duplicate`, when `IListingRepository.AddAsync` returns `false`) to 409, everything else to 400.
- `CampusMarketSetup.cs`:
    - the `login` rate limit policy: 5 requests per minute per partition; the partition is `context.Connection.RemoteIpAddress?.ToString() ?? "unknown"`. The test server leaves `RemoteIpAddress` null, so every existing test uses the `"unknown"` partition.
    - `SeedAdmin`: after the email check it calls `Member.Register("Admin", email, hasher.Hash(password), ...)` and returns without saving when it fails (for example an empty hash: `Member.PasswordRequired`).
- `Infrastructure/Background/ReservationExpiryService.cs`: every `ReservationExpiry:Interval` it resolves `ICommandHandler<ExpireReservationsCommand, int>` in a new scope and runs it. A failed `Result` is logged with `LogError` ("ReservationExpiryService run failed: {Code} {Message}") and the service keeps running; an exception is logged with `LogError(ex, "ReservationExpiryService run failed.")` and the service keeps running; an `OperationCanceledException` while the host is stopping ends the loop without an error log.

Test host:
- Never change `CampusMarketApiFactory` or `IntegrationTestBase`. Every special setup goes through `Factory.WithWebHostBuilder(...)` in the test class (a copy of the API on the same database, started at its first `CreateClient()`, disposed with `await using`), the same way `SeedAdminTests` and `ReservationExpiryTests` do.
- Replace a service with `builder.ConfigureTestServices(services => { services.RemoveAll<T>(); services.AddScoped<T, Fake>(); })`. New fakes go in `Infrastructure/` of the test project, next to `ThrowingUnitOfWork`, one class per file, with a one-line comment that says what they do.
- To give a request an IP address, register an `IStartupFilter` (`Infrastructure/TestRemoteIpStartupFilter.cs`) that adds a first middleware: when the request has the header `X-Test-Remote-Ip`, it sets `context.Connection.RemoteIpAddress = IPAddress.Parse(value)`.
- To read the logs of the background service, register a hand-written `ILoggerProvider` (`Infrastructure/CapturingLoggerProvider.cs`) with `builder.ConfigureLogging(logging => logging.AddProvider(provider))`. It keeps every entry (category, `LogLevel`, formatted message, exception) in a thread-safe list that the test can read.
- Background service tests: `UseSetting("ReservationExpiry:Enabled", "true")` and `UseSetting("ReservationExpiry:Interval", "00:00:00.100")`, and replace `ICommandHandler<ExpireReservationsCommand, int>` with a fake (`Infrastructure/FakeExpireReservationsHandler.cs`) whose behaviour is set by the test: return a failure (`Error.Validation("Test.Failure", "Run failed on purpose.")`), throw `InvalidOperationException("Run failed on purpose.")`, or wait with `Task.Delay(Timeout.Infinite, ct)`. The fake counts its calls (thread-safe) and has a `TaskCompletionSource` that completes at the first call. Register it as a singleton instance so the test reads the same object.

Files and tests to add:
- `Infrastructure/RepositoryTests.cs`, class `RepositoryTests : IntegrationTestBase`. For each of the five repositories: seed one entity with `SeedAsync`, then in a new scope create the repository over the scoped `CampusMarketDbContext` and call `AddAsync` with the same entity instance loaded from that context (or a new instance with the same `Id`) → `false`; then `SaveChangesAsync` and the table still has exactly one row with that `Id`. Also one test per repository where a new entity → `true` and after `SaveChangesAsync` it is in the database. Build the entities the same way the other test classes do (members, a published listing, `Favorite.Create`, `Report.Create`, `Review.Create` on a sold listing). Act is the `AddAsync` call; there is no HTTP request in this class.
- `Listings/CreateListingTests.cs` (add one test): `IListingRepository` replaced by `Infrastructure/DuplicateIdListingRepository.cs` (delegates every method to `new EfListingRepository(db)`, except `AddAsync`, which returns `false`) → `POST /api/v1/listings` with a valid body → 409, body read into `Error` with `Code` `Listing.Duplicate` and `Type` `Conflict`; no listing in the database.
- `Auth/LoginTests.cs` (add one test): with `TestRemoteIpStartupFilter`, five login attempts with `X-Test-Remote-Ip: 10.0.0.1` (the helper may loop, like `ExhaustLoginRateLimitAsync`), then the Act: one login with `X-Test-Remote-Ip: 10.0.0.2` and the right password → 200 with a token (another IP has its own limit). A second test: the sixth attempt from `10.0.0.1` → 429 ProblemDetails `Request.TooManyRequests`. Both check the member count at the end.
- `Auth/SeedAdminTests.cs` (add one test): `WithAdminSeed("admin@campus.test")` plus `IPasswordHasher` replaced by `Infrastructure/EmptyHashPasswordHasher.cs` (`Hash` returns `""`, `Verify` returns `false`) → `GET /health` → 200 with the body `Healthy`; no member saved.
- `Infrastructure/ReservationExpiryServiceTests.cs`, class `ReservationExpiryServiceTests : IntegrationTestBase`:
    - the handler returns a failure → poll (every 50 ms, at most 5 s) until the fake was called at least twice; there is an `Error` log entry of category `CampusMarket.Api.Infrastructure.Background.ReservationExpiryService` whose message contains `Test.Failure` and `Run failed on purpose.`.
    - the handler throws → poll until it was called at least twice; there is an `Error` entry with the `InvalidOperationException` and the message `ReservationExpiryService run failed.`.
    - the handler waits until it is cancelled → wait for its first call (at most 5 s), then dispose the copy of the API → the dispose finishes without an exception, the fake was called exactly once, and there is no `Error` entry from the service.
    - every test also checks that the database is unchanged (no listings, no reservations), because the fake handler never touches it.

Rules for this feature:
- Never use a fixed `Task.Delay` as the assertion: poll with a timeout, as in "Feature: Reservation expiry (Sara)", and fail with a clear message when the time passes.
- This section is the only exception to two general rules: `RepositoryTests` calls the repositories directly (section 7 forbids it elsewhere), and `RepositoryTests` and `ReservationExpiryServiceTests` have no HTTP call (section 6). There the Act is the `AddAsync` call, starting the copy of the API and polling, or disposing the copy.
- Register a replacement with the same lifetime as the real service in `CampusMarketSetup.cs` (for example `IPasswordHasher` is a singleton).
- This section goes with two changes in `src/` made by hand before the run (`CampusMarketSetup.cs` reads `ReservationExpiry:Enabled` with `GetValue`, and `ReservationExpiryService.cs` no longer checks the result of `WaitForNextTickAsync`), so the section 10 check on `git status` also lists those two files.
- Never change `src/`. If a line is still not covered after these tests, stop and report which one.
- Run `dotnet test tests/CampusMarket.IntegrationTests` three times in a row: the new tests must never fail.

## Feature: Condition filter (Carina)

Endpoint: `GET /api/v1/listings?condition=...` (`New`, `Good` or `Worn`), public, no `AuthenticateAs`. Only `Active` listings are returned, as before.

File: `Listings/GetListingsTests.cs` (add to it, keep every existing test).

Arrange: seed published listings (`listing.Publish()` before `SeedAsync`) with the same `SellerId`, one in `Good` and one in `Worn` condition, each with its own fixed `CreatedAt`.

Tests to add (status, body, then the database still has the seeded listings):
- `?condition=Good` → 200, only the Good listing, `totalCount` 1.
- `?condition=Banana` → 400. ASP.NET Core rejects it before the handler runs, so check only the status code.

Rules for this feature:
- Build the query string exactly as a client would send it, in the URL of `Client.GetAsync`.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: API documentation (Carina)

Production code: `services.AddOpenApi()` in `CampusMarketSetup.AddCampusMarket`; in `Program.cs`, only when `app.Environment.IsDevelopment()`: `app.MapOpenApi()` (the document at `/openapi/v1.json`) and `app.MapScalarApiReference()` (the page at `/scalar`). The test host runs in the Development environment, so both are mapped in the tests.

File: `Infrastructure/OpenApiTests.cs` (new), class `OpenApiTests : IntegrationTestBase`.

Tests to add:
- `GET /openapi/v1.json` → 200, a JSON content type, and the body contains `/api/v1/listings` and `/api/v1/auth/login`. Read the body with `ReadAsStringAsync`; do not deserialize the OpenAPI document.
- The database has nothing to do with this endpoint: at the end, check that it is still empty (0 listings), as the 404 and 405 tests of "Feature: Error handling (Anca)" do.

Rules for this feature:
- Do not change `Program.cs`, `CampusMarketSetup.cs` or the test factory.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: My profile (Carina)

Endpoints (`Features/Members/GetMyProfile/`, `Features/Members/UpdateMyProfile/`), both need a token ("me" is the member in the token):

| Slice | Route | Success | Failures |
|---|---|---|---|
| GetMyProfile | `GET /api/v1/members/me` | 200 `{ id, name, email, role, createdAt }` | 401; 404 `Member.NotFound` (the member in the token does not exist) |
| UpdateMyProfile | `PUT /api/v1/members/me` with `{ "name" }` | 204, empty body | 401; 400 `Member.InvalidName`; 404 `Member.NotFound` |

The 401 is a ProblemDetails answer: check it as "Feature: Error handling (Anca)" says. The 400 and 404 come from the handlers and keep `{ code, message, type }`: read them into `Error` and check `Code` and `Type`.

File: `Members/MyProfileTests.cs` (new), class `MyProfileTests : IntegrationTestBase`.

Arrange: seed the member with `SeedAsync` (`Member.Create(...).Value`, fixed `CreatedAt`) and log in with `AuthenticateAs(member.Id)`.

Tests to add (status, body, then the database):
- logged in → GET 200 with my `id`, `name`, `email` (lower case) and `role` `"Student"`; the raw body (`ReadAsStringAsync`, compared in lower case) does not contain `password`; the member is unchanged in the database.
- logged in as a member that is not in the database (`AuthenticateAs` with a fixed id that was never seeded) → GET 404 `Member.NotFound`.
- no token → GET 401 and PUT 401 (two tests); the seeded member is unchanged.
- PUT with a valid new name → 204, empty body; in the database the member has the new name and the old email.
- PUT with a 1-character name → 400 `Member.InvalidName`, type `Validation`; the member is unchanged.

Rules for this feature:
- Fixed ids and times; never compare to `DateTime.Now`.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Public profile (Carina)

Endpoint: `GET /api/v1/members/{id}/profile` (`Features/Members/GetPublicProfile/`). Public: never use `AuthenticateAs` in these tests.
- 200: `{ id, name, memberSince, averageRating, reviewCount, activeListings: [ { id, title, price } ] }`. No email and no role.
- 404 `Member.NotFound` from the handler, with `{ code, message, type }` (read it into `Error`, check `Code` and `Type`).
- An id that is not a Guid (`/members/abc/profile`) does not match the route → 404; check only the status.

File (new): `Members/PublicProfileTests.cs`, class `PublicProfileTests : IntegrationTestBase`.

Arrange: seed with `SeedAsync`, fixed ids and times.
- The seller: `Member.Create(...).Value`. Its listings: `Listing.Create(sellerId, ...)`, published with `Publish()` for an `Active` one, left as is for a `Draft`.
- For a review: a sold listing (`Publish()`, `Reserve(buyer.Id, CreatedAt)`, `ConfirmSale(reservation.Id, CreatedAt)`) and `Review.Create(buyer.Id, soldListing, rating, null, CreatedAt).Value`; seed the buyer, the listing and the review together.

Tests to add (status, body, then the database):
- a seller with one Active and one Draft listing → 200; `activeListings` has only the Active one (its id, title and price); the right `name`; `reviewCount` 0 and `averageRating` null; the raw body (`ReadAsStringAsync`) does not contain the seller's email; the database is unchanged.
- a seller with one sold listing reviewed with rating 4 → 200, `averageRating` 4, `reviewCount` 1, `activeListings` empty.
- unknown id → 404 `Member.NotFound`, type `NotFound`; the seeded data is unchanged.
- `/api/v1/members/abc/profile` → 404 (status only).

Rules for this feature:
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Minimum category confidence (Diana)

File: `Listings/SuggestCategoryTests.cs` (add to it).

Tests to add:
- title "Banana", description "Am de vandut o banana buna" → 200, `category` is null, `confidence` below 0.7.
- title "Notite Analiza matematica, an I" → 200, `category` is "Notes".

## Feature: Maximum price (Diana)

File: `Listings/CreateListingTests.cs` (add to it).

Tests to add:
- POST a listing with price 200000 → 400 `Money.TooHigh`, nothing saved.

## Feature: Production configuration and demo data (Sara)
Production code: in `CampusMarketSetup.cs`, `ValidateCampusMarketProductionConfiguration` (only in Production: throws `InvalidOperationException` when `Jwt:Key` is missing or shorter than 32 characters) and `SeedDemoDataIfRequested` (only when `Seed:DemoData` is true and the database is empty: 3 published listings; a Student demo member only when `Seed:DemoPassword` has at least 8 characters, otherwise a warning and no member).
File: `Infrastructure/ProductionConfigurationTests.cs` (new).
Test host: start a separate host with `Factory.WithWebHostBuilder(b => ...)` and `UseSetting(...)` / `UseEnvironment(...)`, like the Admin seed tests; dispose it with `await using`.
Tests to add:
- Environment Production, `Jwt:Key` of 10 characters → creating the client throws `InvalidOperationException` whose message mentions `Jwt__Key`.
- Environment Production, `Jwt:Key` of 40 characters → `GET /health` 200.
- `Seed:DemoData` = true and `Seed:DemoPassword` = 8+ characters → `GET /api/v1/listings` gives `totalCount` 3; the database has exactly 1 member, with the Student role.
- `Seed:DemoData` = true without `Seed:DemoPassword` → 3 listings, 0 members.
- `Seed:DemoData` not set → 0 listings and 0 members (unchanged behaviour).
  Rules for this feature:
- Never hard-code a real key; use generated test strings.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

### Connection string check in Production (added in v54)
Production code: in `ValidateCampusMarketProductionConfiguration`, after the `Jwt:Key` check, Production throws `InvalidOperationException` when `ConnectionStrings:CampusMarket` is missing or whitespace; the message names `ConnectionStrings__CampusMarket` and says it must be a PostgreSQL connection string in key/value form, not a `postgresql://` URL.
Test host: `CampusMarketApiFactory` sets `ConnectionStrings:CampusMarket` with `UseSetting` to its own test database, so every other Production test passes this check. The new tests override it with `UseSetting` in their own `WithWebHostBuilder` copy (a later `UseSetting` for the same key wins).
Tests to add in `Infrastructure/ProductionConfigurationTests.cs` (three; a valid 40-character `Jwt:Key` in every one, so the connection string check is the one that fires):
- Environment Production, `ConnectionStrings:CampusMarket` = `""` → creating the client throws `InvalidOperationException` whose message mentions `ConnectionStrings__CampusMarket`.
- Environment Production, `ConnectionStrings:CampusMarket` = `"   "` → the same exception and message.
- Environment Development, `ConnectionStrings:CampusMarket` = `""` → this check does not run: `GET /health` is 200. The factory registers the DbContext on its own database whatever the setting says, so the empty setting changes only what the check would read.
- Never put a real connection string or password in a test; the factory's Testcontainers string is the only one used.



## Feature: Price feedback loop (Sara)
Endpoint: `GET /api/v1/admin/ml/price-accuracy`, Admin only. Confirm sale now saves a `SaleRecord` (suggested price from the real price model, sold price = listing price).
File: `Admin/PriceAccuracyTests.cs` (new).
Tests to add:
- no token → 401; Student token → 403.
- Admin, no sales → 200, count 0, metrics null.
- seed a seller, a buyer and a published listing; reserve as the buyer, confirm the sale as the seller (204) → the database has 1 `SaleRecord` for that listing with sold price = listing price and suggested price > 0; then Admin GET → count 1 and the record in `lastRecords`.
  Rules: if a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: CORS for the frontend (Anca)

The web frontend (`frontend/`, Vite on `http://localhost:5173`) calls the API from another origin, so the browser needs CORS. Read `CampusMarketSetup.cs` (`AddCors`, policy `CampusMarketSetup.FrontendCorsPolicy` = `"Frontend"`), `Program.cs` (`app.UseCors(...)` is the first middleware, before `UseExceptionHandler`) and `appsettings.json` (`Cors:AllowedOrigins` = `["http://localhost:5173"]`) before generating.

Production code:
- Only the origins in `Cors:AllowedOrigins` are allowed; any header and any method; `Location` is an exposed header; no credentials (the token goes in the `Authorization` header, never in a cookie).
- The test host reads the same `appsettings.json`, so `http://localhost:5173` is allowed in every test without extra setup.

File: `Cors/CorsTests.cs`, class `CorsTests : IntegrationTestBase` (fixed `SellerId` as in the other classes; `private const string FrontendOrigin = "http://localhost:5173";`).

Tests to add:
- Preflight: `OPTIONS /api/v1/auth/login` with headers `Origin: http://localhost:5173`, `Access-Control-Request-Method: POST`, `Access-Control-Request-Headers: content-type,authorization` → 204; `Access-Control-Allow-Origin` is exactly `http://localhost:5173`; `Access-Control-Allow-Methods` contains `POST`; `Access-Control-Allow-Headers` contains `authorization` (compare case-insensitively); there is no `Access-Control-Allow-Credentials` header; no member in the database.
- Preflight from an origin that is not allowed (`http://evil.example`) → still 204, but there is no `Access-Control-Allow-Origin` header (the browser then blocks the call); no member in the database.
- Logged in as `SellerId`, `POST /api/v1/listings` with a valid body and `Origin: http://localhost:5173` → 201; `Access-Control-Allow-Origin` is the origin; `Access-Control-Expose-Headers` contains `Location`; the `Location` header is set; the listing is in the database.
- No token, `GET /api/v1/members/me/favorites` with the origin → 401 ProblemDetails `Auth.Unauthorized` and `Access-Control-Allow-Origin` is the origin (the browser can only read an error when the CORS header is there).
- A seeded draft of `SellerId`, client with `ThrowingUnitOfWork` (see "Feature: Error handling (Anca)"), the seller publishes it with the origin → 500 ProblemDetails `Server.Error` and `Access-Control-Allow-Origin` is still the origin; the listing is still `Draft`.
- The same request without an `Origin` header (`GET /api/v1/listings`) → 200 and no `Access-Control-Allow-Origin` header (clients that are not browsers see no change).
- Another origin through configuration, two tests (one HTTP call each), both with `Factory.WithWebHostBuilder(b => b.UseSetting("Cors:AllowedOrigins:0", "https://campusmarket.example"))` from a private helper, disposed with `await using`: a preflight from `https://campusmarket.example` gets `Access-Control-Allow-Origin: https://campusmarket.example`; a preflight from `http://localhost:5173` gets no `Access-Control-Allow-Origin` (index 0 was replaced). This is how the deployed frontend's address is set (`Cors__AllowedOrigins__0`). Both check that no member was saved.

Rules for this feature:
- Build the preflight with `new HttpRequestMessage(HttpMethod.Options, url)` and add the headers with `request.Headers.Add(...)`; read the CORS headers from `response.Headers` with `TryGetValues`, never from `response.Content.Headers`.
- Never change `appsettings.json`, `CampusMarketApiFactory` or `IntegrationTestBase`.
- This section goes with changes made by hand before the run (`CampusMarketSetup.cs`, `Program.cs`, `appsettings.json`, the new `frontend/` folder, `README.md`, `.dockerignore`, `.github/workflows/build.yml`), so the section 10 check on `git status` also lists them.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Register rate limiting (Carina)

Production code: `CampusMarketSetup.AddCampusMarket` adds the rate limiter policy "register": a fixed window of 1 minute per IP (`context.Connection.RemoteIpAddress`, or "unknown"), with the limit from `RateLimiting:RegisterPermitLimit` (default 5). `RegisterEndpoint` uses `.RequireRateLimiting("register")`. A rejected request gets 429 (status only, from `options.RejectionStatusCode`). `CampusMarketApiFactory` sets the limit to 1000 so the other tests are not blocked; do not change the factory or `IntegrationTestBase`.

File: `Auth/RegisterRateLimitTests.cs` (new), class `RegisterRateLimitTests : IntegrationTestBase`.

Test host: start a second copy of the API with the real limit, `Factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:RegisterPermitLimit", "5"))`, the same way the Admin seed tests do; use only the client from its `CreateClient()` and dispose the copy with `await using`. In the test server every request falls in the same partition, so all of them count against one limit.

Request body: `{ name, email, password, confirmPassword }`, with a valid name, a different email for each request and a password of at least 8 characters.

Tests to add (status, body, then the database):
- 5 registrations with different emails → all 201; a 6th, valid, with a new email → 429; the database has exactly 5 members and none with the 6th email.
- 5 registrations whose passwords do not match → 400 each (they also count toward the limit); a 6th, valid → 429; the database has no members.
- with the normal factory (limit 1000), 6 registrations with different emails → all 201; the database has 6 members.

Rules for this feature:
- Check the members with `QueryDbAsync` on `db.Set<Member>()`.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Change password (Carina)

Endpoint: `POST /api/v1/auth/change-password` with `{ "currentPassword", "newPassword", "confirmNewPassword" }`, needs a token ("me" is the member in the token).

| Success | Failures |
|---|---|
| 204, empty body | 400 `Auth.InvalidCredentials` (wrong current password), 400 `Auth.WeakPassword`, 400 `Auth.PasswordsDoNotMatch`, 404 `Member.NotFound`, 401 (no token) |

The 401 is a ProblemDetails answer: check it as "Feature: Error handling (Anca)" says. The 400 and 404 come from the handler and keep `{ code, message, type }`: read them into `Error` and check `Code` and `Type`.

File: `Auth/ChangePasswordTests.cs` (new), class `ChangePasswordTests : IntegrationTestBase`.

Arrange: seed the member with a real hash, as `LoginTests` does (`new AspNetPasswordHasher().Hash("secret12")`), and log in with `AuthenticateAs(member.Id)`.

Tests to add (status, body, then the database):
- valid request → 204, empty body; in the database `AspNetPasswordHasher.Verify` accepts the new password and rejects the old one.
- after a successful change (Arrange), `POST /api/v1/auth/login` with the new password → 200 with a token; in another test, with the old password → 401.
- wrong current password → 400 `Auth.InvalidCredentials`; the stored hash is unchanged (the old password still verifies).
- new password of 7 characters → 400 `Auth.WeakPassword`; confirmation different → 400 `Auth.PasswordsDoNotMatch`; the hash is unchanged in both.
- a token of a member that is not in the database → 404 `Member.NotFound`.
- no token → 401; the member is unchanged.

### Sessions are revoked (branch fix/change-password-revokes-sessions)
Production code: `ChangePasswordHandler` revokes **every active refresh token of the member** (`RevokedAt` = now, from the API's real clock), only when the change succeeds (204), in the same `CommitAsync` as the new hash, as `ResetPassword` does. Every failure (400, 404, 401) revokes nothing. Refresh tokens of other members are never touched. The access token (JWT, 15 minutes) is not revoked: it keeps working until it expires.

Arrange: here the sessions are real: log in twice with `POST /api/v1/auth/login` (two `LoginResponse`s, check the 200 in the Arrange; 2–3 logins per test stay under the login rate limit of 5) and send the change with the **access token of the first session** (`Authorization: Bearer <first.Token>`, not `AuthenticateAs`). Another member is seeded with an active `RefreshToken.Create(other.Id, "other-refresh-token", DateTimeOffset.UtcNow)`.

Tests to add (status, body, then `db.Set<RefreshToken>()`):
- two sessions, change with the first → 204; both tokens of the member have `RevokedAt` set; the other member's token has `RevokedAt` null.
- after the change, `POST /api/v1/auth/refresh` with the refresh token of either session (`[Theory]` on the session index) → 401 `Auth.InvalidRefreshToken`, type `Validation`; still exactly 2 tokens for the member, both revoked (no new token).
- after the change, the access token used for it still works: `GET /api/v1/members/me` with it → 200 with the member's id.
- after the change, login with the new password (Arrange, 200 with a new `refreshToken`), then `POST /api/v1/auth/refresh` with that new token → 200; the new token is now revoked (rotation) and the member has one active token, the rotated one.
- wrong current password with two open sessions → 400 `Auth.InvalidCredentials`; no refresh token is revoked (the member's two and the other member's one all have `RevokedAt` null).

Rules for this feature:
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Live and ready health checks (Diana)

Production code: `Infrastructure/ML/MlModelsHealthCheck.cs`; `/health/live` (no checks) and `/health/ready` (database + ML models) in `Program.cs`.

File: `Infrastructure/HealthTests.cs` (new or add to it).

Tests to add:
- `/health/live` → 200, body "Healthy".
- `/health/ready` → 200, body "Healthy" (the models are copied to the test output).
- `/health` → 200 (unchanged).
- If MlModelsHealthCheck has lines the HTTP tests cannot reach (the Unhealthy branch), add a test that calls CheckHealthAsync with a ModelsPath folder that does not exist → Unhealthy, message lists the missing files.

## Feature: Correlation id (Diana)

Production code: `Infrastructure/Logging/CorrelationIdMiddleware.cs`, registered first in `Program.cs`.

File: `Infrastructure/CorrelationIdTests.cs` (new), class `CorrelationIdTests : IntegrationTestBase`.

Tests to add:
- `GET /api/v1/listings` without the header → the response has `X-Correlation-Id`, not empty, and it is a valid Guid.
- the same request with `X-Correlation-Id: test-123` → the response header is exactly `test-123`.
- an error response (`GET /api/v1/listings/{random guid}` → 404) also has the header.

## Feature: Listings cache (Diana)

Production code: `GetListingsEndpoint` caches for 30 s with tag "listings"; `ListingsCache.ClearAsync` is called after every successful change of a listing (create, update, delete, publish, reserve, cancel reservation, confirm sale, hide).

Important: the ASP.NET Core output cache does not store responses to requests that have an `Authorization` header. Every search in these tests is sent **without a token**; only the change (create, publish, update, reserve) is sent with a token.

File: `Listings/ListingsCacheTests.cs` (replace its tests).

Setup: every test starts with an empty cache: at the start, get `IOutputCacheStore` from `Factory.Services` and call `EvictByTagAsync(ListingsCache.Tag, ...)`, so the tests do not affect each other.

Tests to add:
- the cache is used: search without a token → change a published listing directly in the database (through the DbContext, no endpoint, for example its title) → the same search without a token still returns the old title.
- search without a token → create a listing with a token → the same search without a token (the draft is not there, and this fills the cache) → publish with a token → the same search without a token → the new listing is there.
- search without a token → update a listing's title with a token → the same search without a token → the new title is there.
- search without a token → reserve the listing with a token → the same search without a token → it is gone (no longer Active).

## Feature: Validation thresholds (Anca)

Production code (read it before generating): the two decision thresholds of the ML models are settings, chosen on the validation data when the models are trained (`ml/models/*.json`, `"settings"`), not constants.
- `Ml:Category:MinConfidence` (`CategorySuggestionOptions` in `Common/Categories/`, 0.6 in `appsettings.json`): `SuggestCategoryHandler` returns `category` null below it. `SuggestCategoryHandler.MinConfidence` does not exist any more.
- `Ml:Spam:Threshold` (`SpamDetectionOptions` in `Common/Moderation/`, 0.4 in `appsettings.json`): `SpamDetector` reports spam when the model's probability reaches it, so `PublishListing` adds the automatic report from that value.
- Both are validated at startup (`ValidateOnStart` in `Infrastructure/ML/MlServiceCollectionExtensions.cs`): a value outside 0–1 stops the API with an `OptionsValidationException` whose message names the setting.

Changes to the existing tests (keep every test and its name):
- `Listings/SuggestCategoryTests.cs`: the two tests that compare the confidence with `SuggestCategoryHandler.MinConfidence` compare it with the configured value instead: `Factory.Services.GetRequiredService<IOptions<CategorySuggestionOptions>>().Value.MinConfidence`.

File: `Infrastructure/MlThresholdsTests.cs` (new), class `MlThresholdsTests : IntegrationTestBase` (fixed `SellerId`). A different setting goes through `Factory.WithWebHostBuilder(b => b.UseSetting(...))`, disposed with `await using`, like the Admin seed tests.

Tests to add:
- The normal test host reads `appsettings.json`: `IOptions<CategorySuggestionOptions>` has the `MinConfidence` and `IOptions<SpamDetectionOptions>` the `Threshold` of `appsettings.json` (resolve them from `Factory.Services`; no HTTP call in this one, the Act is resolving the options). The expected values are read from the `appsettings.json` copied to the test output with a `ConfigurationBuilder` of its own (not through the test host), never written as numbers in the test: the thresholds are chosen again on the validation data each time a model is retrained (0.4 → 0.35 for spam in week 8, task 14). The database is empty.
- `Ml:Category:MinConfidence` = `0.99`, logged in as `SellerId`, `POST /api/v1/listings/category-suggestion` with title `"Notite Analiza matematica, an I"` → 200, `category` null, `confidence` below 0.99 and at least 0.6 (the same text gives `Notes` with the normal setting). No listing saved.
- `Ml:Spam:Threshold` = `0`, a seeded draft of `SellerId` with the normal text of `SpamOnPublishTests` (`"Manual Algebra liniara, editia 2"`, `"Putin folosit, fara sublinieri."`, `Textbook`, price 40), the seller publishes it → 204, the listing is `Active` and one automatic report exists for it (`ReporterId` null): with threshold 0 every listing counts as spam.
- `Ml:Category:MinConfidence` = `1.5` → creating the client throws `OptionsValidationException` whose message contains `Ml:Category:MinConfidence`.
- `Ml:Spam:Threshold` = `-0.1` → creating the client throws `OptionsValidationException` whose message contains `Ml:Spam:Threshold`.

Rules for this feature:
- Never assert an exact confidence or probability from the real models, only ranges.
- Never hard-code a threshold from `appsettings.json` (`Ml:Category:MinConfidence`, `Ml:Spam:Threshold`) in a test: read the configured value (the options of the host, or `appsettings.json` itself when the test checks that the host reads it). Only the values the test sets itself with `UseSetting` (`0.99`, `0`, `1.5`, `-0.1`) are written in the test.
- For the two startup failures there is no HTTP call: the Act is `CreateClient()`; check that the database has no listing.
- In a copy made with `WithWebHostBuilder`, `AuthenticateAs` does not apply: set `Authorization: Bearer` with `TestTokens.Create(SellerId)` on the copy's client, as `ErrorHandlingTests` and `CorsTests` do.
- This section goes with changes made by hand before the run (`src/`, `ml/`, the unit tests generated by the unit-testing skill and the hand-written ML tests), so the section 10 check on `git status` also lists them.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Similar listings (Anca)

Endpoint: `GET /api/v1/listings/{id}/similar`, public (no token needed). It uses the **real** similar-listings model (`ml/models/similar-listings.zip`, copied to `ml-models/` like the others; do not replace `ISimilarListingsFinder` in the test factory). Read `Features/Listings/GetSimilarListings/` and `Infrastructure/ML/SimilarListingsFinder.cs` before generating.
- 200 `{ items: [{ id, title, category, condition, price, similarity }] }`: at most 5 `Active` listings, never the listing itself, the most similar first, `similarity` between 0 and 1.
- 404 `Listing.NotFound` (handler error body `{ code, message, type }`) for an unknown id.
- The target can have any status (a draft has similar listings too).

File: `Listings/GetSimilarListingsTests.cs` (new), class `GetSimilarListingsTests : IntegrationTestBase` (fixed `SellerId`, each listing with its own fixed `CreatedAt`).

Arrange for the ranking tests: published listings of `SellerId`, condition `Good`, each with this title and description:
- `"Manual Analiza matematica, editia 2"` — `"Manual pentru anul I, cu exercitii rezolvate."` (Textbook, 40)
- `"Culegere Analiza matematica, exercitii rezolvate"` — `"Culegere pentru examen, exercitii rezolvate pe capitole."` (Textbook, 30)
- `"Laptop Lenovo ThinkPad, i5, 8GB"` — `"Laptop pentru facultate, baterie buna, 8GB RAM."` (Electronics, 1500)
- `"Laptop Dell Latitude, i7, 16GB"` — `"Laptop rapid, 16GB RAM, SSD 512GB."` (Electronics, 2200)
- `"Notite curs Structuri de date"` — `"Notite scrise de mana, cursurile din anul II."` (Notes, 20)
- `"Bicicleta de oras"` — **no description** (Other, 300)
- plus a draft textbook `"Manual Analiza matematica, editia 1"` — `"Editie mai veche, cu sublinieri."` (Textbook, 25, not published).
Both kinds of description (with text and none) must be there: `SimilarListingsFinder` handles a missing description separately.

Tests to add:
- target the published `"Manual Analiza matematica, editia 2"` → 200; at most 5 items; the first item is the other math textbook; the draft and the target are not in the list; every item is `Active` in the database; similarities between 0 and 1, in decreasing order.
- target one laptop → 200; the first item is the other laptop.
- target the draft textbook → 200; the first item is a math textbook (the draft is not a candidate of itself, but it can be a target).
- the only published listing is the target (plus a draft) → 200 with an empty `items`.
- unknown id → 404 `Listing.NotFound`.
- every call is made without a token; the database is unchanged at the end (same number of listings).

Change to an existing test (keep it and its name): `Infrastructure/HealthTests.cs`, the "models folder does not exist" test also checks that the description contains `similar-listings.zip`.

Rules for this feature:
- Never assert an exact similarity from the real model; only the order of the clear cases above and the 0–1 range.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Password reset (Sara)

Endpoints:
- `POST /api/v1/auth/forgot-password` `{ email }` → 202 with the same body for a known email and for an unknown email (so the API never leaks whether the email exists).
- `POST /api/v1/auth/reset-password` `{ token, newPassword, confirmNewPassword }` → 204 on success, or 400 ProblemDetails with `Auth.InvalidResetToken` / `Auth.WeakPassword` / `Auth.PasswordsDoNotMatch`.

File: `Auth/PasswordResetTests.cs` (new), class `PasswordResetTests : IntegrationTestBase` (fixed `SellerId`, a seeded member with a known password).

Test host: replace `IEmailSender` with a capturing fake (a `TestEmailSender` in the test project that records every email in a thread-safe list) through `ConfigureTestServices` in a host started with `Factory.WithWebHostBuilder(...)`, disposed with `await using`. The handler builds the reset link with the plain token as `?token=...`; read it from the captured email's body with a private static helper (store the terminators in a `private static readonly char[]` field — CA1861). For the expiry test, the same `WithWebHostBuilder` host also replaces `TimeProvider` with a fake that returns a fixed `Now`. The `forgot-password` endpoint shares the "login" rate limit (if configured): keep each test to a few calls, and when the test needs to call it more often, the host is a fresh copy.

Tests to add:
- `POST /auth/forgot-password` always 202:
  - registered email → 202 with the standard body, one email captured for that address.
  - unknown email → 202 with exactly the same body, no email captured, no token in the database.
- Full flow: a registered member sends `forgot-password`, the test reads the plain token from the captured email's link, then `POST /auth/reset-password` with that token and a strong new password → 204; `POST /auth/login` with the new password → 200 and returns an access token; `POST /auth/login` with the old password → 401 `Auth.InvalidCredentials`. One extra email is captured for "password changed" and its body does not contain the new password. The token row in the database has `UsedAt` set.
- Reused token: the same token used a second time → 400 ProblemDetails with `Auth.InvalidResetToken`; the member's password is not changed again and no new email is captured.
- Expired token: through a fake `TimeProvider` set to `Now + PasswordResetToken.Lifetime` (30 minutes), reset with the token → 400 ProblemDetails with `Auth.InvalidResetToken`; the member's password is unchanged and no email is captured.
- Random token (never issued) → 400 ProblemDetails with `Auth.InvalidResetToken`.
- Weak password (`""` and a 7-character value, `[Theory]`) → 400 ProblemDetails with `Auth.WeakPassword`; a confirmation different from the new password → 400 ProblemDetails with `Auth.PasswordsDoNotMatch`.
- Rate limiting (only if `forgot-password` has a configured limit): call the endpoint until the limit is reached; the next call returns 429. Check it on a fresh `WithWebHostBuilder` host so the other tests are not touched; skip this test if no limit is configured.

Rules for this feature:
- Never send a real email: the capturing `IEmailSender` is registered in every test host; never open an SMTP connection.
- Never use real time for the 30-minute boundary: the expired-token test uses the fake `TimeProvider` through `ConfigureTestServices`. For `sentAt`/`createdAt` that come from HTTP, assert that they are close to now (`BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1))`), never an exact value.
- Never put a constant array literal in an argument (CA1861): the token-extraction helper reads terminators from a `private static readonly char[]` field.
- 400 bodies are ProblemDetails, as in "Feature: Error handling (Anca)": assert on the response body's `Extensions`/`Detail` for `Code`, or on the response status plus the `Code` that the handler puts in ProblemDetails.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.


## Feature: Conversations (Anca)

Endpoints (all need a token; the member is the user in the token):

| Request | Who | Success | Failures |
|---|---|---|---|
| `POST /api/v1/listings/{listingId}/conversations`, body `{ text }` | a member who is not the seller | 201, body `{ conversationId, id, number, senderId, text, sentAt }`, `Location` ends with `/api/v1/conversations/{conversationId}`. The first message starts the conversation; if this member already has one about the listing, the message is added to it (same `conversationId`, next `number`) | 404 `Listing.NotFound`; 404 `Member.NotFound`; 400 `Conversation.OwnListing` (the seller), `Conversation.ListingNotAvailable` (draft, sold or hidden listing, only for a new conversation), `Message.Empty`, `Message.TooLong` (over 1000 characters after trim); 401 |
| `POST /api/v1/conversations/{id}/messages`, body `{ text }` | the buyer or the seller of the conversation | 201, same body and `Location` | 404 `Conversation.NotFound`; 403 `Conversation.NotParticipant` (anyone else, an Admin too; body is our `Error`); 400 `Message.Empty`, `Message.TooLong`; 401 |
| `GET /api/v1/conversations/{id}` | the buyer or the seller | 200 `{ id, listingId, listingTitle, sellerId, sellerName, buyerId, buyerName, createdAt, messages: [{ id, number, senderId, text, sentAt }] }`, messages in `number` order | 404 `Conversation.NotFound`; 403 `Conversation.NotParticipant`; 401 |
| `GET /api/v1/members/me/conversations` | any member | 200 `{ items: [{ id, listingId, listingTitle, otherMemberId, otherMemberName, lastMessage, lastMessageSenderId, lastMessageAt, messageCount }], count }`, as buyer and as seller, the latest message first; `lastMessage` and `lastMessageSenderId` are null for a conversation an offer opened with no message yet | 401 |

Read `Features/Conversations/`, `Domain/Conversations/` and `Infrastructure/Persistence/Configurations/ConversationConfiguration.cs` / `MessageConfiguration.cs` before generating. The `Conversations` table has foreign keys to `Listings` and to `Members` twice (seller and buyer), all with cascade delete, and a unique index on `(ListingId, BuyerId)`; `Messages` belong to their conversation (cascade). So the seller **and** the buyer must be seeded as members.

Files: `Conversations/StartConversationTests.cs`, `Conversations/SendMessageTests.cs`, `Conversations/GetConversationTests.cs`, `Conversations/GetMyConversationsTests.cs`, same base class and login helper as the other classes. Read the bodies into `MessageResponse`, `GetConversationResponse` and `GetMyConversationsResponse` from `Features/Conversations/`.

Arrange: seed the seller, the buyer and (when needed) another member with `Member.Create(...).Value`; a published listing is `Listing.Create(seller.Id, ...).Value` then `Publish()` (sold: `Reserve` then `ConfirmSale`). An existing conversation is `Conversation.Start(buyer.Id, listing, "text", CreatedAt).Value`, more messages with `conversation.Send(memberId, "text", CreatedAt.AddMinutes(n))`, seeded together with the members and the listing in one `SeedAsync`. Log in with `AuthenticateAs(member.Id)`.

Tests to add (status, body, then the database through `db.Set<Conversation>()` / `db.Set<Message>()`):
- `StartConversationTests`: the buyer on a published listing with `"  Mai e disponibil?  "` → 201 with number 1, the buyer as sender, the trimmed text and `Location`; one conversation (this listing, seller and buyer) and one message saved; the same buyer again → 201 with the same `conversationId` and number 2, still one conversation and two messages; a reserved listing → 201; the seller → 400 `Conversation.OwnListing`; a draft → 400 `Conversation.ListingNotAvailable`; a sold listing with no conversation → 400 `Conversation.ListingNotAvailable`; a sold listing where the buyer already has a conversation (seed it before the sale) → 201, number 2; empty text → 400 `Message.Empty`; 1001 characters → 400 `Message.TooLong`; unknown listing → 404 `Listing.NotFound`; logged in as a member that is not in the database → 404 `Member.NotFound`; no token → 401 ProblemDetails `Auth.Unauthorized`. Nothing saved in any failure.
- `SendMessageTests`: the seller answers → 201, number 2, sender the seller, `Location`; the message is saved and the conversation's `LastMessageAt` is the time of the answer; the buyer answers again → number 3; another member → 403 `Conversation.NotParticipant` with `Type` `Forbidden`; an Admin (`AuthenticateAs(AdminId, "Admin")`, as in the moderation tests) → 403; empty → 400 `Message.Empty`; unknown conversation → 404 `Conversation.NotFound`; no token → 401. No message saved in any failure.
- `GetConversationTests`: as the buyer and as the seller → 200 with every field (names and listing title), three messages in number order; another member → 403 `Conversation.NotParticipant`; unknown → 404 `Conversation.NotFound`; no token → 401. The database is unchanged after every call.
- `GetMyConversationsTests`: the seller with two conversations (two buyers) → 200, `count` 2, the latest message first, `otherMemberId`/`otherMemberName` = the buyer, `lastMessage`, `lastMessageSenderId` and `messageCount` checked; the buyer → one item with the seller as the other member; another member → empty `items`, `count` 0; no token → 401. The database is unchanged after every call.
- Cascade, in `StartConversationTests`: the seller deletes the listing (`DELETE /api/v1/listings/{id}` logged in as the seller) → 204, and its conversation and messages are gone from the database.

Rules for this feature:
- Read 400/403/404 bodies of our handlers into `Error` and check `Code` and `Type`; 401 bodies are ProblemDetails, as in "Feature: Error handling (Anca)".
- Real time is used for the messages sent through HTTP: assert that `sentAt` is close to now (`BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1))`), never an exact value.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Listing photos (Anca)

Endpoints:

| Request | Who | Success | Failures |
|---|---|---|---|
| `POST /api/v1/listings/{listingId}/photos`, `multipart/form-data` with the image in the `file` field | the seller (any listing status) | 201, body `{ id, listingId, url, contentType, sizeBytes, createdAt }` (`url` = `/api/v1/photos/{id}`), `Location` ends with `/api/v1/photos/{id}`; the file is saved on disk | 404 `Listing.NotFound`; 403 `Photo.NotSeller` (body is our `Error`); 400 `Photo.LimitReached` (already 5), `Photo.Empty` (no `file` field or an empty file), `Photo.TooLarge` (over 2 MB = 2 097 152 bytes), `Photo.InvalidFormat` (not JPEG/PNG/WebP by its first bytes, whatever the name and type sent); 401 |
| `GET /api/v1/listings/{listingId}/photos` | everyone | 200 `{ items: [...same fields...], count }` in the order they were added | 404 `Listing.NotFound` |
| `GET /api/v1/photos/{id}` | everyone | 200 with the image bytes, `Content-Type` of the photo, `Cache-Control: public, max-age=86400` | 404 `Photo.NotFound` (unknown, or the file is missing on disk) |
| `DELETE /api/v1/listings/{listingId}/photos/{photoId}` | the seller | 204; the row and the file are gone | 404 `Listing.NotFound`, `Photo.NotFound` (also a photo of another listing); 403 `Photo.NotSeller`; 401 |

Also: `DELETE /api/v1/listings/{id}` now removes the listing's photo folder from disk (the rows go by cascade).

Read `Features/Photos/`, `Domain/Photos/`, `Common/Storage/`, `Infrastructure/Storage/LocalPhotoStorage.cs` and `Infrastructure/Persistence/Configurations/PhotoConfiguration.cs` before generating. Files are stored as `<Storage:PhotosPath>/<listingId>/<photoId>.<ext>`.

Change to the test infrastructure (keep everything else): `Infrastructure/CampusMarketApiFactory.cs` sets `Storage:PhotosPath` to a new folder under `Path.GetTempPath()` (a new `Guid` in the name, one per factory), exposes it as a public `PhotosPath` property and deletes the folder (if it exists) in `Dispose`. No test may write photos into the source tree.

Files: `Photos/UploadPhotoTests.cs`, `Photos/GetListingPhotosTests.cs`, `Photos/GetPhotoFileTests.cs`, `Photos/DeletePhotoTests.cs`, same base class and login helper as the other classes. Read the bodies into `PhotoResponse` and `GetListingPhotosResponse` from `Features/Photos/`. Upload with `MultipartFormDataContent` and a `ByteArrayContent` named `file` (with a file name). Test images are byte arrays that start with the signatures (JPEG `FF D8 FF`, PNG `89 50 4E 47 0D 0A 1A 0A`, WebP `"RIFF"` + 4 bytes + `"WEBP"`) followed by zeros, as `static readonly` fields.

Arrange: seed the seller (and another member when needed) and a listing of the seller. Existing photos: upload them through the endpoint as the seller (so the file is on disk), except for the "already 5" case, where 5 `Photo.Create(...)` rows may be seeded directly (no files needed).

Tests to add (status, body, then the database through `db.Set<Photo>()` and the disk under `Factory.PhotosPath`):
- `UploadPhotoTests`: the seller uploads a PNG → 201 with `contentType` `image/png`, the size, `url` and `Location`; one row (this listing, `FileName` = `<id>.png`) and the file on disk with the same bytes; a JPEG and a WebP → 201 with their types; a draft listing → 201; a GIF sent as `image/png` with name `a.png` → 400 `Photo.InvalidFormat`; a file of 2 097 153 bytes (PNG start) → 400 `Photo.TooLarge`; exactly 2 097 152 bytes → 201; no `file` field (another field name) → 400 `Photo.Empty`; 5 photos already → 400 `Photo.LimitReached`; another member → 403 `Photo.NotSeller`; unknown listing → 404 `Listing.NotFound`; no token → 401 ProblemDetails `Auth.Unauthorized`; a JSON body instead of a form → 415. No row and no file in any failure.
- `GetListingPhotosTests`: no token, three uploaded photos → 200, `count` 3, in upload order, every field; a listing with no photo → empty `items`; photos of another listing are not returned; unknown listing → 404. The database is unchanged.
- `GetPhotoFileTests`: no token, an uploaded PNG → 200, the same bytes, `Content-Type` `image/png`, the `Cache-Control` header; unknown id → 404 `Photo.NotFound`; the row exists but the file was deleted from disk by the test → 404 `Photo.NotFound`.
- `DeletePhotoTests`: the seller deletes one of two photos → 204, the row and the file are gone, the other photo stays (row and file), then `GET /api/v1/photos/{id}` → 404; another member → 403 `Photo.NotSeller`; a photo of another listing (same seller) → 404 `Photo.NotFound`; unknown photo → 404; unknown listing → 404 `Listing.NotFound`; no token → 401. Nothing removed in any failure.
- Cascade, in `DeletePhotoTests`: the seller deletes the listing (`DELETE /api/v1/listings/{id}`) → 204, its photo rows are gone and its folder under `Factory.PhotosPath` no longer exists; deleting a listing that never had a photo → 204 (no folder, no error).

Rules for this feature:
- Read 400/403/404 bodies of our handlers into `Error` and check `Code` and `Type`; 401 bodies are ProblemDetails, as in "Feature: Error handling (Anca)".
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.


## Feature: Full coverage (Carina)

Issue #121: SonarCloud must show 100% line and branch coverage and every mutant killed. After every test project runs, these cases are still not covered (the coverage analysis of #121). Add the tests below and nothing else; keep every existing test. Read each production file named here before generating.

Production code:
- `Features/Admin/PriceAccuracy/PriceAccuracyEndpoint.cs`: `GET /api/v1/admin/ml/price-accuracy`, `RequireAuthorization("Admin")`, returns 200 with the handler's `PriceAccuracyResponse` (`count`, `mae`, `mape`, `perCategory`, `lastRecords`). It reads the records through `Infrastructure/Persistence/EfSaleRecordRepository.GetAllAsync`. `SaleRecords` has no foreign key to `Listings`, so a record can be seeded alone.
- `Features/Members/UpdateMyProfile/UpdateMyProfileEndpoint.cs`: a `NotFound` error from the handler → 404 with `Error`; any other error → 400.
- `CampusMarketSetup.cs`:
    - the `register` rate limit policy is partitioned by `context.Connection.RemoteIpAddress?.ToString() ?? "unknown"`; the existing `RegisterRateLimitTests` only use the `"unknown"` partition.
    - `ValidateCampusMarketProductionConfiguration`: in Production, `string.IsNullOrWhiteSpace(Jwt:Key)` or a key shorter than 32 characters → `InvalidOperationException`. The existing tests cover only the short key.
    - `SeedDemoDataIfRequested`: returns without seeding when the database already has a member or a listing.
    - `TrySeedDemoMember`: with a `Seed:DemoPassword` of at least 8 characters it calls `Member.Register("Demo Student", ..., hasher.Hash(password), ...)`; when that fails (an empty hash → `Member.PasswordRequired`) it returns `null`, so no member is saved and the 3 demo listings are still seeded, owned by a new random seller id.
- `Infrastructure/Mailing/SmtpEmailSender.cs`: builds a `MailMessage` and an `SmtpClient(Host, Port)` with `EnableSsl = UseSsl`; when the environment variable `Email__Username` is set it sets `NetworkCredential(Email__Username, Email__Password)`; then `SendMailAsync`.

Files and tests to add (status, body, then the database, as section 4 says):
- `Admin/PriceAccuracyTests.cs` (new), class `PriceAccuracyTests : IntegrationTestBase`, fixed `AdminId`, `OtherStudentId`, `CreatedAt`:
    - as Admin (`AuthenticateAs(AdminId, "Admin")`), two `SaleRecord`s seeded with `SeedAsync` (`SaleRecord.Create(listingId, category, condition, suggested, sold, soldAt).Value`; suggested 100 / sold 80 in `Textbook` and suggested 50 / sold 50 in `Electronics`, with different fixed `soldAt`) → 200, read into `PriceAccuracyResponse`: `count` 2, `mae` 10, `mape` 12.5, one `perCategory` row per category, `lastRecords` newest first with every field of the seeded records; the database still has exactly the 2 records.
    - as a student → 403 ProblemDetails `Auth.Forbidden`; no token → 401 ProblemDetails `Auth.Unauthorized` (as in "Feature: Error handling (Anca)"); the seeded record is unchanged in both.
- `Members/MyProfileTests.cs` (add one test): `PUT /api/v1/members/me` with a valid name, logged in as `UnknownMemberId` (never seeded) → 404 `Member.NotFound`, type `NotFound`; a seeded member is unchanged and there is still exactly one member.
- `Auth/RegisterRateLimitTests.cs` (add two tests): a copy of the API with `RateLimiting:RegisterPermitLimit` 5 **and** `TestRemoteIpStartupFilter` (register it with `ConfigureTestServices(s => s.AddSingleton<IStartupFilter, TestRemoteIpStartupFilter>())`, as `LoginTests` does); five valid registrations with `X-Test-Remote-Ip: 10.0.0.1`, then the Act: one valid registration with `X-Test-Remote-Ip: 10.0.0.2` → 201 (another IP has its own limit), 6 members; and a second test where the sixth registration comes from `10.0.0.1` → 429, 5 members and none with the sixth email. Set the header on each `HttpRequestMessage`, not on the client.
- `Infrastructure/ProductionConfigurationTests.cs` (add three tests):
    - Production with `Jwt:Key` = `"   "` (only spaces) → `CreateClient()` throws `InvalidOperationException` whose message mentions `Jwt__Key`; the database has no listing and no member.
    - `Seed:DemoData` true and a valid `Seed:DemoPassword`, with one member already seeded with `SeedAsync` → `GET /api/v1/listings` → 200, `totalCount` 0; the database still has exactly that one member and no listing.
    - `Seed:DemoData` true, a valid `Seed:DemoPassword` and `IPasswordHasher` replaced by the existing `Infrastructure/EmptyHashPasswordHasher` (singleton, as in `SeedAdminTests`) → `GET /api/v1/listings` → 200, `totalCount` 3; the database has 0 members and 3 listings, and their `SellerId` is the same for all three and is not the id of any member.
- `Infrastructure/SmtpEmailSenderTests.cs` (new), class `SmtpEmailSenderTests` (not an `IntegrationTestBase`: there is no API and no database here), with a new fake `Infrastructure/FakeSmtpServer.cs`:
    - `FakeSmtpServer`: a `TcpListener` on `IPAddress.Loopback` and port 0 (a free port chosen by the OS, read back from `LocalEndpoint`), `IAsyncDisposable`. It accepts one connection and answers the basic SMTP commands in plain text: `220` greeting; `EHLO`/`HELO` → `250` with `AUTH LOGIN` advertised; `AUTH LOGIN` (with or without the initial username) → `334` prompts, then `235`; `MAIL FROM`, `RCPT TO` → `250`; `DATA` → `354`, read until the line `.`, then `250`; `QUIT` → `221` and close. It records the decoded username and password (null when no `AUTH` came), the `MAIL FROM` and `RCPT TO` lines and the message data, and completes a `Task` when the dialog ends. One-line comment on top, like the other fakes.
    - a send without `Email__Username` → `SendAsync` completes; the server got the message with the `From`, the `To`, the subject and the body, and no `AUTH` (username null).
    - a send with `Email__Username` and `Email__Password` set → `SendAsync` completes; the server got the same message and the decoded username and password equal the two variables.
    - Options: `Options.Create(new EmailOptions { Host = "127.0.0.1", Port = server.Port, From = "noreply@campusmarket.local", UseSsl = false })`. `UseSsl` false is only for this local fake (there is no TLS on it); never use it for anything else.
    - These tests change process environment variables, so they must never run in parallel with another test: put the class in `[Collection(SmtpEnvironmentCollection.Name)]` and define `SmtpEnvironmentCollection` with `[CollectionDefinition(Name, DisableParallelization = true)]` in the same file. The constructor saves the current values of `Email__Username` and `Email__Password` and clears them; `Dispose` restores the saved values, so every test starts without the variables and nothing leaks.
    - Every wait on the server has a timeout (`WaitAsync(TimeSpan.FromSeconds(5))`), so a broken dialog fails the test instead of hanging it.

Rules for this feature:
- This section is the only exception to two general rules: `FakeSmtpServer` listens on a local port (section 7 forbids a real server for the API, which is still never started on a port), and `SmtpEmailSenderTests` opens an SMTP connection, but only to `FakeSmtpServer` on `127.0.0.1` ("Feature: Password reset (Sara)" still forbids any other SMTP connection). Never connect to a real SMTP server.
- Never change `CampusMarketApiFactory` or `IntegrationTestBase` in this feature (the temporary `PhotosPath` of "Feature: Listing photos (Anca)" is already there and stays as it is); every special setup goes through `Factory.WithWebHostBuilder(...)`, disposed with `await using`.
- Never hard-code a real JWT key or a real password; use generated test strings, as `ProductionConfigurationTests` does.
- Then run all the tests with coverage as the CI does (`dotnet test --collect:"XPlat Code Coverage" --settings coverlet.runsettings`): `PriceAccuracyEndpoint.cs`, `EfSaleRecordRepository.cs`, `UpdateMyProfileEndpoint.cs`, `CampusMarketSetup.cs`, `SmtpEmailSender.cs`, `ConfirmSaleHandler.cs` and `ResetPasswordHandler.cs` are at 100% for lines and branches. If a line or branch is still not covered, stop and report which one and why; never change `src/` and never write a test whose only purpose is to execute a line without checking its behaviour.
- Run `dotnet test tests/CampusMarket.IntegrationTests` three times in a row: the new tests must never fail.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Sorting (Diana)

File: `Listings/GetListingsTests.cs` (add to it).

Tests to add:
- `?sort=price_asc` → 200, prices in ascending order.
- `?sort=abc` → 400 `Listings.InvalidSort`.

## Feature: Notifications (Sara)
Endpoints (token needed): `GET /api/v1/members/me/notifications?unreadOnly=&page=&pageSize=`, `POST /api/v1/members/me/notifications/{id}/read` (204, 404 if not mine or unknown), `POST /api/v1/members/me/notifications/read-all` (204).
File: `Notifications/NotificationsTests.cs` (new).
Tests to add:
- seller and buyer seeded, published listing; the buyer reserves → the seller's GET has 1 unread ReservationCreated notification for that listing; the buyer's GET is empty.
- the seller confirms the sale → the buyer has 1 ListingSold notification.
- mark one as read → 204, `unreadCount` 0, `readAt` set in the database; marking someone else's → 404.
- read-all → 204, all mine read.
- no token → 401 on the three endpoints.
- the list order: seed two notifications of the seller with `Notification.Create(seller.Id, NotificationType.ReservationCreated, "...", listing.Id, createdAt)` at two fixed times (the older one first in the seed) → `GET` returns the newer first, `count` 2, `totalCount` 2, `unreadCount` 2, every field of both items; after marking the newer one as read, `?unreadOnly=true` → only the older one, `totalCount` 1, `unreadCount` 1.
- paging: `?page=0` → 400 `Notifications.InvalidPage`; `?pageSize=101` → 400 `Notifications.InvalidPageSize` (body is our `Error`); the database is unchanged.
  Rules: if a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Admin categories (Carina)

Production code (written by hand, read it before generating): `Domain/Categories/` (`ListingCategory`, `ICategoryRepository`), `Features/Categories/` (`GetCategories`, `UpdateCategory`), `Infrastructure/Persistence/EfCategoryRepository.cs`, `Infrastructure/Persistence/Configurations/ListingCategoryConfiguration.cs`, and the category check in `CreateListingHandler`, `UpdateListingHandler` and `PublishListingHandler`.

| Request | Who | Success | Failures |
|---|---|---|---|
| `GET /api/v1/categories` | everyone (no token) | 200 `{ items: [{ key, displayName, description, isActive }], count }`, in enum order (Textbook, Notes, Electronics, LabEquipment, Other), active and inactive ones | none |
| `PUT /api/v1/categories/{category}`, body `{ displayName, description?, isActive }` | Admins only (`RequireAuthorization("Admin")`) | 204, empty body; name and description saved trimmed, a blank description saved as `null` | 401 ProblemDetails `Auth.Unauthorized`; 403 ProblemDetails `Auth.Forbidden` (a member); 404 `Category.NotFound` (the key is matched by name, case-insensitive); 400 `Category.IsActiveRequired` (`isActive` missing), `Category.DisplayNameEmpty`, `Category.DisplayNameTooLong` (over `ListingCategory.MaxDisplayNameLength` = 100), `Category.DescriptionTooLong` (over `ListingCategory.MaxDescriptionLength` = 500); 409 `Category.LastActive` (deactivating the last active category) |

Listings: `POST /api/v1/listings` in an inactive category → 400 `Listing.CategoryInactive`; `PUT /api/v1/listings/{id}` that **moves** a listing into an inactive category → 400 `Listing.CategoryInactive`, while editing a listing that is already in an inactive category without changing the category succeeds (204); `POST /api/v1/listings/{id}/publish` of a draft whose category is inactive → 400 `Listing.CategoryInactive`.

Facts:
- The 5 categories are **seeded by the migration** `AddCategories` (`HasData` in `ListingCategoryConfiguration`): `Textbook` "Manuale", `Notes` "Notițe", `Electronics` "Electronice", `LabEquipment` "Echipament de laborator", `Other` "Altele", all active, description `null`. Every test database already has them; never seed or delete category rows.
- Read the bodies into `GetCategoriesResponse` / `GetCategoriesItem` and send `UpdateCategoryRequest` (its fields are nullable, so `isActive` can be left out).

Files: `Categories/GetCategoriesTests.cs`, `Categories/UpdateCategoryTests.cs`, `Listings/InactiveCategoryTests.cs` (new).

Arrange: to deactivate a category, a private helper in the test class opens a scope, loads all the categories from `CampusMarketDbContext` (tracked), calls the domain `Update(displayName, description, isActive: false, all)` on the ones to deactivate and `SaveChangesAsync`. Never deactivate through the endpoint in an Arrange.

Tests to add (status, body, then the database through `db.Set<ListingCategory>()` / `db.Set<Listing>()`):
- `GetCategoriesTests`: no token → 200, `count` 5, the 5 seeded categories in order with key, display name, description and `isActive`, all active; the database still has exactly the 5 seeded ones.
- `UpdateCategoryTests`: Admin → 204, empty body, then `GET /api/v1/categories` (in the Assert) shows the new trimmed display name, description and `isActive`; the database has the new values and the other 4 unchanged. No token → 401; a member → 403; unknown key (`Books`) → 404 `Category.NotFound`; missing `isActive` → 400 `Category.IsActiveRequired`; display name `""`, `"   "`, `null` → 400 `Category.DisplayNameEmpty`; 101 characters → 400 `Category.DisplayNameTooLong`; description of 501 characters → 400 `Category.DescriptionTooLong`; the 4 others deactivated in the Arrange, deactivating the last one → 409 `Category.LastActive` (type `Conflict`) and it stays active. Every failure: the 5 categories are unchanged.
- `InactiveCategoryTests`: create in an inactive category → 400 `Listing.CategoryInactive`, no listing; move a listing into an inactive category → 400, listing unchanged; edit a listing already in an inactive category without changing the category → 204, new values, `Version` 2; publish a draft whose category became inactive → 400, still `Draft` with `Version` 1, no report.
- Existing listings in a deactivated category (decision of week 8, task 12): deactivating a category only stops **new** listings (create, move by edit, publish draft). An `Active` listing whose category is deactivated afterwards stays visible. In `InactiveCategoryTests`, seed a published listing (`Publish()` before `SeedAsync`), then deactivate its category with the helper, then send the one HTTP call without a token: `GET /api/v1/listings` → 200, the listing is in `items` (`totalCount` 1); `GET /api/v1/listings?category=<that category>` → 200, the listing is returned; `GET /api/v1/listings/{id}` → 200 with the listing's fields and `Active`. Every test checks at the end that the listing is unchanged (`Active`, `Version` 2) and that the category is still inactive in the database.

Rules for this feature:
- A test that deactivates a category must not affect other tests: it deactivates only in its own database (every test has a fresh factory and its own database, section 3), never through a shared or static state, and never with a `WithWebHostBuilder` copy kept between tests.
- The existing publish, create and edit integration tests (`PublishListingTests`, `CreateListingTests`, `UpdateListingTests`) stay unchanged: they run with all 5 categories active, as the migration seeds them. The new cases go in `Listings/InactiveCategoryTests.cs`.
- Read 400/404/409 bodies of our handlers into `Error` and check `Code` and `Type`; 401 and 403 bodies are ProblemDetails, as in "Feature: Error handling (Anca)".
- Then run all the tests with coverage as the CI does: `Domain/Categories/`, `Features/Categories/`, `EfCategoryRepository.cs`, `ListingCategoryConfiguration.cs`, the three listing handlers, `CampusMarketSetup.cs` and `CampusMarketDbContext.cs` are at 100% for lines and branches (all test projects merged).
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Spam rules (Anca)

`Infrastructure/ML/SpamRules.cs` (new) and `Infrastructure/ML/SpamDetector.cs` (changed): on publish (`POST /api/v1/listings/{id}/publish`) a listing is spam when the **real** model's probability reaches `Ml:Spam:Threshold` **or** when one of the rules matches its title or description (compared in lower case, without diacritics, after removing email addresses): a phrase from `SpamRules.Phrases` (for example `whatsapp`, `scrie-mi pe`, `bani usor`, `castiga`, `plata in avans`), a link (`http://`, `www.`, or a word ending in `.ro/.com/.net/.org/.info/.biz/.xyz/.io/.me`), a Romanian mobile number (`07xx xxx xxx`, `+40 7…`), an `@handle`, or `!!!`. When only a rule caught it, the automatic report has `SpamProbability` = `SpamRules.RuleProbability` (0.9); when the model caught it, the model's own probability (rounded to two decimals). A spam listing gets one automatic report (`Report.IsAutomatic`, reporter null) and stays `Active`, as before.

Read `SpamRules.cs`, `SpamDetector.cs`, `Features/Listings/PublishListing/` and the existing "Feature: Spam and moderation (Anca)" tests before generating.

File: `Moderation/SpamRulesTests.cs` (new), class `SpamRulesTests : IntegrationTestBase`: seed the seller, create a draft through `Listing.Create(seller.Id, title, Category.Other, Condition.Good, 40m, CreatedAt, description)` (price 40 for every listing: the model reads the price) and seed it, then publish it with the real endpoint logged in as the seller. Check the database through `db.Set<Report>()` for that listing.

Tests to add (one listing each, 204 from publish every time):
- rule only, each rule on its own (the model does not flag these): title `"Manual de fizica"`, description `"Plata in avans"` (phrase); `"Manual de fizica"` / `"Vezi www.fizica-liceu.ro"` (link); `"Calculator Casio fx-991"` / `"Sunati la 0722 123 456"` (phone); `"Halat laborator"` / `"Mesaj la @halat_m"` (handle); `"Manual POO ieftin!!!"` / `"Stare foarte buna."` (`!!!`); `"Câștigă bani ușor"` / `"Fără investiție"` (diacritics removed before the phrases) → one automatic report with `SpamProbability` exactly 0.9. Use a `[Theory]` with the title and description as data.
- the model flags it: `"Vand cont Netflix premium ieftin"` / `"Scrie-mi pe whatsapp pentru detalii"` → one automatic report with `SpamProbability` above 0.9 (the model's value, not the rule's).
- not spam: `"Manual chimie organica"` / `"Folosit un semestru, cateva notite pe margine"`; `"Halat laborator"` / `"Marimea M, contact: ana.pop@student.ro"` (an email is not a link) → no report.

Rules for this feature:
- Never assert an exact probability from the model; only `> 0.9` for the model case and exactly `0.9` for the rule-only cases.
- Rule-only texts are checked against the model, never trusted silently: in the Arrange of the rule-only theory, resolve `PredictionEnginePool<SpamInput, SpamPrediction>` from `Factory.Services`, predict with `SpamDetector.ModelName` and the same title, description and price (40) as the listing, and assert that the probability is below the configured threshold (`IOptions<SpamDetectionOptions>`, never a number written in the test), with a `because` that says the text must be caught only by a rule. A retrained model that catches the text then fails there, with a clear message, instead of at the report's 0.9. Compare the report with `SpamRules.RuleProbability`.
- If the model already flags one of the rule-only texts, stop and report which one and its model probability; do not change `src/` and do not change the texts on your own. (Week 8, task 14: after the retraining the model gave 0.59 to `"Plata in avans prin transfer"` and 0.95 to `"Detalii pe www.manuale-ieftine.com"`; they were replaced by `"Plata in avans"` and `"Vezi www.fizica-liceu.ro"`, the same rules, model 0.19 and 0.01.)


## Feature: My listings (Diana)

Endpoint: `GET /api/v1/members/me/listings` (`Features/Members/GetMyListings/GetMyListingsEndpoint.cs`). It needs a login (`RequireAuthorization()`), takes no parameters and always answers 200 `{ items, count }`; each item is `id`, `sellerId`, `title`, `category`, `condition`, `price`, `status`, `createdAt`. It returns the listings of the logged-in member in **every** status (`Draft`, `Active`, `Reserved`, `Sold`, `Hidden`), newest `CreatedAt` first, then `Id`. It is not output-cached, so a change shows up in the next call. Failure: 401 only (no token); the 401 body is ProblemDetails `Auth.Unauthorized`, as in "Feature: Reservations (Sara)".

File: `Members/GetMyListingsTests.cs` (new), class `GetMyListingsTests : IntegrationTestBase`, with the fixed `SellerId`, `OtherStudentId` and `CreatedAt` of the other member tests. Members do not need to exist in the database to log in.

Arrange: seed listings with `SeedAsync`, built in the domain before seeding: `Listing.Create(sellerId, ...)` (`Draft`), `Publish()` (`Active`), then `Reserve(buyerId, CreatedAt)` (`Reserved`) or `Hide()` (`Hidden`). Log in with `AuthenticateAs(memberId)` before the one HTTP call.

Tests to add (status, body, then the database still has the same listings):
- no token → 401, the ProblemDetails `Auth.Unauthorized`; the database has 0 listings.
- two members with listings (two for `SellerId`, one for `OtherStudentId`), logged in as `SellerId` → 200, `count` 2, only the two ids of `SellerId`. A second test, logged in as `OtherStudentId` → 200, `count` 1, only their own id. One call per test.
- a new `Draft` listing appears immediately: the first `GET` (part of the Arrange, logged in as `SellerId`, no listings yet) → 200; then seed a `Draft` listing of `SellerId` and make the Act `GET` again → 200, `count` 1, the `Draft` listing is in `items` with status `Draft`. This also shows the response is not cached.
- a listing in another status still appears: one `Hidden` and one `Reserved` listing of the member → both in `items`, with the right `status`, `count` 2.
- order: three listings of the member with `CreatedAt`, plus 1 hour, plus 2 hours, seeded oldest first → `items` newest first, checked by id with `Equal`.

Rules for this feature:
- Read the success body into `GetMyListingsResponse`; check the order of `items` by id, not only their count.
- For 401 check the status code and the ProblemDetails code, as in the reservations tests.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Live events (Anca)

Endpoint: `GET /api/v1/members/me/events` (`Features/Members/StreamMyEvents/StreamMyEventsEndpoint.cs`), Server-Sent Events. It needs a login (`RequireAuthorization()`); without a token → 401 ProblemDetails `Auth.Unauthorized`, as in "Feature: Reservations (Sara)". With a token → 200, `Content-Type: text/event-stream`, and the response stays open. Every event is two lines and an empty line: `event: <type>` and `data: {"type":"<type>","conversationId":<guid or null>}`. Types: `ping`, `notification`, `message`.

How it works (read these files before generating): `Common/Events/LiveEvent.cs`, `ILiveEvents.cs`, `LiveEventsOptions.cs`; `Infrastructure/Events/InMemoryLiveEvents.cs`; `Infrastructure/Persistence/EfUnitOfWork.cs`.
- The **first** event of every connection is a `ping`, written right after the connection is registered. Once a test has read it, the server is subscribed and the test can trigger an event.
- After that a `ping` comes every `LiveEvents:HeartbeatSeconds` (default 25, valid 1–300, checked at start with the message `LiveEvents:HeartbeatSeconds must be between 1 and 300.`).
- `EfUnitOfWork.CommitAsync` publishes **after** the save: a new `Notification` → `notification` to its `MemberId` (`conversationId` null); a new `Message` → `message` to the **other** member of its conversation (`conversationId` = the conversation). The sender gets nothing. A member who is not in the conversation gets nothing.

File: `Members/StreamMyEventsTests.cs` (new), class `StreamMyEventsTests : IntegrationTestBase`, with a fixed `CreatedAt` and a fixed `OtherStudentId` (not seeded: a token is enough to open a stream). The seller and the buyer are seeded with `Member.Create(...)`, which makes their ids, so use `seller.Id` and `buyer.Id` (the listing, the reservation and the conversation need them to exist), as `SendMessageTests` does.

How to read the stream (private helpers in the test class, no `if` or loop inside the tests themselves):
- `OpenStreamAsync(Guid memberId)` (or with a factory argument for the heartbeat tests): a **separate** client `Factory.CreateClient()` with `Authorization: Bearer TestTokens.Create(memberId, "Student")`, `GetAsync("/api/v1/members/me/events", HttpCompletionOption.ResponseHeadersRead)`, then a `StreamReader` over `ReadAsStreamAsync()`. Keep the client and the response alive until the end of the test (`using`), so the stream is closed when the test ends.
- `ReadEventAsync(StreamReader reader, TimeSpan timeout)`: reads lines until the empty line that ends an event and returns the event name and the parsed `data` (a small private record or `JsonElement`), or `null` when the timeout (a `CancellationTokenSource(timeout)` passed to `ReadLineAsync`) runs out first. Use 5 seconds when an event is expected and 1 second when **no** event is expected. Never `Task.Delay` or `Thread.Sleep`.
- The action (reserve, send a message) is the one HTTP call of the Act, sent with the normal `Client` after `AuthenticateAs(...)`. Opening the stream and reading its first `ping` are part of the Arrange.

Arrange data with `SeedAsync` and the domain, never through another endpoint: members with `Member.Create(...)` (the reservation and conversation handlers look them up), a published listing (`Listing.Create(seller.Id, ...)` then `Publish()`), a conversation with `Conversation.Start(buyer.Id, listing, "Buna, mai e valabil?", CreatedAt).Value`.

Tests to add (status, the events, then the database):
- no token → 401, ProblemDetails `Auth.Unauthorized`; the database is unchanged.
- logged in → 200, `Content-Type` `text/event-stream`, the first event is `ping` with `conversationId` null.
- reservation: the seller's stream is open; the buyer reserves the seller's listing (`POST /api/v1/listings/{id}/reservations`) → 201; the seller's next event is `notification` with `conversationId` null; the database has the reservation and one `Notification` for the seller.
- message to the other member: the buyer's stream is open; the seller sends `POST /api/v1/conversations/{id}/messages` → 201; the buyer's next event is `message` with that conversation id; the database has 2 messages in the conversation.
- the sender gets nothing: the seller's stream is open; the seller sends a message → 201; no event on the seller's stream within 1 second; the message is saved.
- a member outside the conversation gets nothing: `OtherStudentId`'s stream is open; the seller sends a message → 201; no event within 1 second.
- two connections of the same member both get it: two streams of the buyer, both past their first `ping`; the seller sends a message → both streams get `message` with the conversation id.
- heartbeat: a factory copy with `LiveEvents:HeartbeatSeconds` = `1` (`Factory.WithWebHostBuilder(b => b.UseSetting("LiveEvents:HeartbeatSeconds", "1"))`, create its database as the base class does) → after the first `ping`, a second `ping` arrives within 5 seconds.
- invalid setting: `HeartbeatSeconds` `0` and `301` (`[Theory]`) → creating a client of that factory copy throws `OptionsValidationException` whose message contains `LiveEvents:HeartbeatSeconds must be between 1 and 300.`.

Rules for this feature:
- Never assert on the number of `ping` events or on their timing beyond "within 5 seconds".
- Never parse the stream with a regex; split the lines on `event:` / `data:` as above.
- Then run all the tests with coverage as the CI does: `StreamMyEventsEndpoint.cs`, `InMemoryLiveEvents.cs`, `LiveEvent.cs`, `EfUnitOfWork.cs` and the `LiveEvents` lines of `CampusMarketSetup.cs` are at 100% for lines and branches (all test projects merged).
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Generated images (Anca)

What changed (read these files before generating): `Common/Images/` (`IImageGenerator`, `ImagePrompt`, `GeneratedImage`, `IImageGenerationQueue`, `ImageGenerationOptions`), `Infrastructure/Images/` (`SvgImageGenerator`, `OllamaImageGenerator`, `ImageGenerationQueue`), `Infrastructure/Background/ImageGenerationService.cs`, `Features/Photos/GenerateListingImage/`, `Features/Listings/PublishListing/PublishListingEndpoint.cs`, `Features/Photos/UploadPhoto/UploadPhotoHandler.cs`, `Features/Photos/GetPhotoFile/GetPhotoFileEndpoint.cs`, the `AddImageGeneration` part of `CampusMarketSetup.cs`, migration `AddGeneratedPhotos`.
- After a successful publish (`POST /api/v1/listings/{id}/publish`) the listing id goes into the queue; `ImageGenerationService` (a hosted service, registered only when `ImageGeneration:Enabled` is true) reads the queue and, for an `Active` listing **without any photo**, saves a generated photo (`IsGenerated` true). At start the service also queues every `Active` listing (the handler skips the ones with a photo).
- Provider `Svg` (default): an `image/svg+xml` file, 800×600, the title on at most 3 lines of at most 24 characters (whole words; a longer word is cut with `…`; when the title does not fit, the third line ends with `…` without cutting a word), the category's display name under it; every text XML-escaped. Provider `Ollama`: `POST {BaseUrl}/v1/images/generations` with `model`, `prompt`, `size`, `response_format` `b64_json`; a PNG/JPEG/WebP in `data[0].b64_json` is saved as is; any failure (connection, non-2xx, bad JSON, bad base64, bytes that are not an image) → the SVG is used and a warning is logged. `ImageGeneration:Provider` other than `Svg`/`Ollama` → `OptionsValidationException` at start with `ImageGeneration:Provider must be Svg or Ollama.`.
- Upload of a real photo removes the generated photo (row and file); the generated photo does not count towards the 5-photo limit.
- `GET /api/v1/photos/{id}` now also sends `Content-Security-Policy: default-src 'none'` and `X-Content-Type-Options: nosniff`. `PhotoResponse` has a new field `isGenerated`.

**First, in `Infrastructure/CampusMarketApiFactory.cs`:** add `builder.UseSetting("ImageGeneration:Enabled", "false");` next to `ReservationExpiry:Enabled`, so the background service does not run in the other tests (with it on, 4 publish tests failed because the service saved photos while they ran). This is the only change to existing test files allowed for this feature.

Test copies of the API: like `ReservationExpiryServiceTests`, `Factory.WithWebHostBuilder(...)` with `UseSetting("ImageGeneration:Enabled", "true")` (and `Provider`, `Ollama:BaseUrl` when needed), `ConfigureLogging` with a `CapturingLoggerProvider` for the log checks, and `ConfigureTestServices` to replace `IImageGenerator` or the Ollama `HttpClient`'s handler (`services.AddHttpClient<IImageGenerator, OllamaImageGenerator>().ConfigurePrimaryHttpMessageHandler(() => fakeHandler)`) — a small private `HttpMessageHandler` in the test file that returns a given status and body and counts the calls. Never call a real Ollama. Waiting for the background service: wait for the service's own log line about that listing (`Generated image…`, `No image generated…` at Debug, so capture Debug for `ImageGenerationService` with `AddFilter<CapturingLoggerProvider>(..., LogLevel.Debug)`, or `Image generation failed…`), checked every 50 ms for at most 30 seconds (only an upper bound: a busy CI runner once needed more than 5), then read the database **once**. Never poll the database while the service may be writing: the wait is on the log line so that the test reads the saved result once the service is done, not half way. Only the generation-off test, where no service runs, reads the database after waiting. The wait helper is the only place with `Task.Delay`.

Files: `Photos/GeneratedImagesTests.cs` (new, class `GeneratedImagesTests : IntegrationTestBase`); the upload and header cases may also go there. Seed members with `Member.Create(...)` and use their ids; listings with `Listing.Create(seller.Id, ...)` (and `Publish()` when the test needs `Active` before the host starts).

Tests to add (status, body, then the database and the files):
- publish a draft (seller, generation on, SVG) → 204; once the service is done (the wait above) the listing has exactly one photo with `IsGenerated` true and `ContentType` `image/svg+xml`; `GET /api/v1/listings/{id}/photos` → `isGenerated` true; `GET /api/v1/photos/{id}` → 200, `image/svg+xml`, the body starts with `<svg`, contains the title and the category display name, and the response has the CSP and nosniff headers above.
- the title is escaped: title `<script>alert(1)</script> & Co` → the SVG contains `&lt;script&gt;` and `&amp;` and does not contain `<script>`.
- wrapping: a title of more than 3 lines of words (for example `Osciloscop digital pentru laboratorul de electronica analogica si digitala aproape nou`) → exactly 3 title lines, the third ends with `…`, no line longer than 25 characters; a title with one word of 30 letters → that line is 23 letters and `…`.
- a listing that already has a real photo when published → after the service ran (wait for a log entry or 1 s with the helper), still one photo, `IsGenerated` false.
- at start: an `Active` listing seeded **before** the host copy starts (seed through the base `Factory`, then create the copy with generation on) → it gets a generated photo; a `Draft` listing → no photo.
- upload replaces it: a listing with a generated photo (seeded with `Photo.CreateGenerated` and its file written through `IPhotoStorage` from the factory's services), the seller uploads `postman/files/listing-photo.png` → 201 with `isGenerated` false; the database has only the new photo; the generated file is gone from the photos folder, the new one is there.
- the limit ignores the generated photo: 4 real photos and 1 generated, upload → 201, 5 real photos, no generated one; 5 real and 1 generated → 400 `Photo.LimitReached`, the generated one is still there.
- Ollama answers a PNG: `Provider` `Ollama`, the fake handler returns 200 with `{"data":[{"b64_json":"<base64 of postman/files/listing-photo.png>"}]}` → the photo is `image/png`, `IsGenerated` true, the file has the same bytes; the request went to `/v1/images/generations` with `model` and `response_format` `b64_json` in its JSON body.
- Ollama fails → SVG: the fake handler returns 500; a body that is not JSON; `b64_json` that is not base64; base64 of bytes that are not an image; and four answers with no image in them: the JSON `null`, `{}`, `{"data":[]}`, `{"data":[{}]}` (one `[Theory]`) → the photo is `image/svg+xml` and a warning from `OllamaImageGenerator` was logged.
- the generator throws: replace `IImageGenerator` with a private fake that throws `InvalidOperationException` → no photo, one error logged by `ImageGenerationService`, and a second listing published after it still gets its image (the service keeps running) — the second one can use a fake that throws only the first time.
- generation off (the base `Factory`): publish → 204, no photo after 1 s.
- invalid provider: `ImageGeneration:Provider` = `Dall-E` → creating a client throws `OptionsValidationException` with the message above.

Rules for this feature:
- Never assert on exact SVG coordinates or colours; only on the texts, the escaping, the number of title lines and the content type.
- Never call a real Ollama or any network address; the Ollama base URL in the tests is `http://ollama.test/`.
- Then run all the tests with coverage as the CI does: `SvgImageGenerator.cs`, `OllamaImageGenerator.cs`, `ImageGenerationQueue.cs`, `ImageGenerationService.cs`, `GenerateListingImageHandler.cs`, `UploadPhotoHandler.cs`, `GetPhotoFileEndpoint.cs`, `PublishListingEndpoint.cs`, `Photo.cs` and the `AddImageGeneration` lines of `CampusMarketSetup.cs` are at 100% (the service's loop ends when the app stops: `ImageGenerationService` registers `queue.Complete` on the stopping token, so disposing a factory copy with generation on covers it) for lines and branches (all test projects merged).
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Observability (Sara)

Production code (read it before generating): `Infrastructure/Observability/` (`MetricsMiddleware`, `MetricsRegistry`, `MetricsRouteExtensions`, `MetricsSnapshot`, `CampusMarketMeters`) and the two lines in `Program.cs` (`UseMiddleware<MetricsMiddleware>()` right after `CorrelationIdMiddleware`, before `UseExceptionHandler`; `MapAdminMetrics()`).

Endpoint: `GET /api/v1/admin/metrics`, `RequireAuthorization("Admin")`. It reads only the in-memory `MetricsRegistry` (a singleton), never the database.

| Who | Answer |
|---|---|
| Admin (`AuthenticateAs(AdminId, "Admin")`) | 200 `application/json`, `{ endpoints: [{ route, requests, errors, averageMs, p95Ms, statusCodes }], mlPredictions: [{ model, count, averageMs }] }` |
| a member | 403 ProblemDetails `Auth.Forbidden` |
| no token | 401 ProblemDetails `Auth.Unauthorized` |

Facts:
- A bucket is keyed `"<METHOD> <route template>"`, the template as routing has it (`RoutePattern.RawText`, with its constraints, for example `GET /api/v1/listings/{id:guid}`). A request that matches no endpoint goes to `"<METHOD> (unmatched)"`. Never guess a key: find it from the code (or one run) and put it in a `const` of the test class.
- `statusCodes` keys are the status as text (`"200"`, `"404"`); `errors` counts only status `>= 500`. A 404 is counted in `requests` and `statusCodes`, never in `errors`.
- `/health`, `/health/live`, `/health/ready` and `/api/v1/admin/metrics` are never recorded.
- The middleware runs before `UseExceptionHandler`, so an exception is recorded as a 500, on the route of the request.
- ML models are `price`, `category`, `spam` (the `MetricModel` constants in `Infrastructure/ML/`).
- Every test has a fresh factory, so the registry starts empty. A copy made with `Factory.WithWebHostBuilder(...)` is another host with **its own** `MetricsRegistry`: send the requests and the metrics call through the same client.

File: `Admin/MetricsTests.cs` (new), class `MetricsTests : IntegrationTestBase`, fixed `SellerId`, `OtherStudentId`, `AdminId`, `CreatedAt`. Read the 200 body into `MetricsSnapshot` from `Infrastructure/Observability/`.

Arrange: the requests that must be counted are sent in the Arrange with `Client`, and their status is checked there (`StatusCode.Should().Be(...)`), so a wrong setup fails clearly. Log in as Admin after them (or keep the same token); the Act is the one `GET /api/v1/admin/metrics`.

Tests to add (status, body, then the database):
- no token → 401 ProblemDetails `Auth.Unauthorized`; a member → 403 ProblemDetails `Auth.Forbidden` (as in "Feature: Error handling (Anca)"). The database is unchanged (still the 5 seeded categories, 0 listings).
- Admin, the shape: after one `GET /api/v1/categories` → 200, media type `application/json`; the raw body (`JsonDocument`) has the arrays `endpoints` and `mlPredictions`, and the item has `route`, `requests`, `errors`, `averageMs`, `p95Ms` (numbers) and `statusCodes` (an object). Only that the fields exist and have the right JSON kind, never their values.
- Admin, counts: two `GET /api/v1/categories` (200) and one `GET /api/v1/listings/{unknown id}` (404 `Listing.NotFound`) → the categories bucket has `requests` 2, `errors` 0, `statusCodes` exactly `{ "200": 2 }`; the listing-by-id bucket `requests` 1, `errors` 0, `statusCodes` `{ "404": 1 }`; exactly these two buckets.
- an unknown route (`GET /api/v1/does-not-exist`, 404) → one `GET (unmatched)` bucket with `{ "404": 1 }` and `errors` 0.
- not counted: `GET /health`, `/health/live`, `/health/ready` (200) and a first `GET /api/v1/admin/metrics` as Admin → the second metrics call returns an empty `endpoints`.
- a 500 is an error: a copy with `ThrowingUnitOfWork` (see "Feature: Error handling (Anca)"), a seeded draft of `SellerId`, the seller publishes it → 500; then, with the same copy's client logged in as Admin, the metrics call → exactly one bucket, on its own route `POST /api/v1/listings/{id:guid}/publish` (in a `const`), never `POST (unmatched)`, with `requests` 1, `errors` 1, `statusCodes` `{ "500": 1 }`; the listing is still `Draft` with `Version` 1. The middleware reads the route before `next`, because `UseExceptionHandler` clears the endpoint when it handles the exception.
- ML: one `POST /api/v1/listings/price-suggestion` (real model, 200) → `mlPredictions` has exactly one item, `price` with `count` 1.

Rules for this feature:
- Never assert a real duration: `averageMs` and `p95Ms` come from the real clock. Check only that the fields are there (and are numbers); exact averages and p95 are tested by the unit-testing skill with a fake `TimeProvider`.
- Never use `Task.Delay` or `Thread.Sleep` to make a duration measurable.
- Never replace `MetricsRegistry`, `CampusMarketMeters` or `TimeProvider` in the test host for these tests.
- Then run all the tests with coverage as the CI does (`dotnet test --collect:"XPlat Code Coverage" --settings coverlet.runsettings`): every file in `Infrastructure/Observability/` is at 100% lines and branches (all test projects merged). If a line or branch is still not covered, stop and report which one and why.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Price feedback export (Carina)

Endpoint: `GET /api/v1/admin/ml/price-feedback` (`Features/Admin/PriceFeedback/`), `RequireAuthorization("Admin")`. It exports every `SaleRecord` as one CSV row in the ML dataset format, for the evaluation of the price model on real sales (`ml/data/feedback.csv`). Read `PriceFeedbackEndpoint.cs`, `PriceFeedbackHandler.cs` and `PriceFeedbackQuery.cs` before generating. It is a query: nothing is saved.

| Who | Answer |
|---|---|
| Admin (`AuthenticateAs(AdminId, "Admin")`) | 200, `Content-Type` media type `text/csv`, `Content-Disposition` `attachment` with file name `feedback.csv` (`PriceFeedbackQuery.FileName`), UTF-8 without BOM |
| a member | 403 ProblemDetails `Auth.Forbidden` |
| no token | 401 ProblemDetails `Auth.Unauthorized` |

Facts:
- The first line is always `PriceFeedbackQuery.Header` (`Title,Description,Category,Condition,Price,IsSpam,TemplateId`); lines end with `\n` (LF), never `\r\n`. No sales → the body is exactly the header and `\n`.
- One row per `SaleRecord` whose listing still exists, ordered by `SoldAt`, then `Id`: `Title` and `Description` from the **listing** (in `"…"`, an embedded `"` doubled; no description → `""`), `Category` and `Condition` from the **record**, `Price` = `SoldPrice` (invariant culture, `0.##`: `45`, `99.5`), `IsSpam` `false`, `TemplateId` `"feedback"`.
- A `SaleRecord` whose listing no longer exists is skipped. `SaleRecords` has no foreign key to `Listings`, so a record can be seeded alone (it stands for a listing that was deleted).

File: `Admin/PriceFeedbackTests.cs` (new), class `PriceFeedbackTests : IntegrationTestBase`, fixed `SellerId`, `OtherStudentId`, `AdminId`, `CreatedAt`, and `private const string Url = "/api/v1/admin/ml/price-feedback";`.

Tests to add (status, body, then the database):
- no token → 401 ProblemDetails `Auth.Unauthorized`; a member → 403 ProblemDetails `Auth.Forbidden` (as in "Feature: Error handling (Anca)"). A seeded record is unchanged.
- Admin, no sales → 200, `text/csv`, file name `feedback.csv`, the body is exactly the header and `\n`; the database has 0 `SaleRecord`s.
- Admin after a real confirmed sale: seed the buyer and a published listing of `SellerId` with a description, reserved by the buyer at `DateTimeOffset.UtcNow`; in the Arrange, the seller confirms the sale through `POST /api/v1/listings/{id}/reservations/{reservationId}/confirm` (check the 204 there), then log in as Admin; the Act is the one `GET` → exactly the header and one row with the listing's title and description, its category and condition, the listing price as the sold price, `false` and `"feedback"`; the database has exactly one `SaleRecord` for that listing.
- Admin, a record seeded with `SaleRecord.Create(...)` next to its listing, with a category and condition different from the listing's and a sold price different from the listing's price, and a description with a comma and a `"` → the row has the record's category, condition and sold price and the escaped listing text (the expected row is a literal string in the test).
- Admin, a record of a deleted listing (seeded alone) next to a record with its listing → only the row of the existing listing; both records are still in the database.

Rules for this feature:
- Read the body with `ReadAsStringAsync()` and compare it with a whole expected string built from `PriceFeedbackQuery.Header` and literal rows with `\n`; never `Environment.NewLine`, never a culture-dependent `ToString()` for the expected price.
- Read the file name from `response.Content.Headers.ContentDisposition`, never by parsing the header text.
- Then run all the tests with coverage as the CI does (`dotnet test --collect:"XPlat Code Coverage" --settings coverlet.runsettings`): every file in `Features/Admin/PriceFeedback/` is at 100% lines and branches (all test projects merged).
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.


## Feature: Publish with photos and draft (Diana)

Endpoints (commit 9371271):
- `POST /api/v1/listings`, `PUT /api/v1/listings/{id}` and the price suggestion: `category` and `condition` are required; missing (or `null`) → 400 ProblemDetails `Listing.CategoryRequired` / `Listing.ConditionRequired` (category checked first).
- `GET /api/v1/listings/{id}` and `GET /api/v1/listings/{id}/photos`: a `Draft` is visible only to its seller and to an Admin; for another member and for an anonymous caller the answer is 404 `Listing.NotFound`, the same as for an unknown id. Photos come back ordered by `position`, then `createdAt`; each item has `position` (0 = cover).
- `PUT /api/v1/listings/{id}/photos/order` (`ReorderPhotosEndpoint`), body `{ "photoIds": [...] }`, needs a login: 200 `{ items, count }` in the new order; 401 `Auth.Unauthorized` without a token; 404 `Listing.NotFound` (unknown listing, or the draft of someone else); 403 `Photo.NotSeller` (a member who is not the seller, an Admin too); 400 `Photo.OrderMismatch` (missing, extra, unknown or repeated id; a missing or `null` `photoIds` counts as an empty list).
- `POST /api/v1/listings/{id}/photos`: the `position` of the new photo is the last one + 1; when the file storage fails → 503 `Photo.StorageFailed`.
- Migration `AddPhotoPosition`: adds `Photos.Position` and numbers the existing photos from 0 in each listing by `CreatedAt`, then `Id`.

Files: add to `Listings/CreateListingTests.cs`, `Listings/UpdateListingTests.cs`, `Listings/GetListingByIdTests.cs`, `Photos/UploadPhotoTests.cs`, `Photos/GetListingPhotosTests.cs`; new `Photos/ReorderPhotosTests.cs` (class `ReorderPhotosTests : IntegrationTestBase`) and `Persistence/AddPhotoPositionMigrationTests.cs`. Seed with `SeedAsync` (listings built in the domain: `Create` = `Draft`, `Publish()` = `Active`; photos with `Photo.Create(..., position)`); log in with `AuthenticateAs`; for the Admin use the helper of the other tests.

Tests to add (status, ProblemDetails code or body, then the database state):
- Create and update without `category` → 400 `Listing.CategoryRequired`; without `condition` → 400 `Listing.ConditionRequired`; 0 listings created / the listing unchanged. The same two cases on the price suggestion.
- Draft: the seller gets 200 on `GET /listings/{id}` and on `/photos`; an Admin gets 200; another member → 404 `Listing.NotFound`; anonymous (no token) → 404 `Listing.NotFound` (not 401). An `Active` listing is 200 for anonymous.
- Reorder: success (3 photos, reversed) → 200, `items` in the new order, then the `Position` of each photo read from the `DbContext`, and `GET .../photos` returns the same order; no token → 401; unknown listing → 404; draft of another member → 404; another member on an `Active` listing → 403 `Photo.NotSeller`; a missing id, an unknown id and a repeated id → each 400 `Photo.OrderMismatch` with the positions in the database unchanged; body `{}` on a listing with photos → 400 `Photo.OrderMismatch`.
- Upload: two uploads in a row → `position` 0 then 1, in the response and in the database. Storage failure: replace only the photo storage service in the test host with one that throws → 503 `Photo.StorageFailed`, 0 photos in the database.
- Migration: migrate a separate PostgreSQL database (never the shared one) to the migration before `AddPhotoPosition` (`IMigrator.MigrateAsync("<previous migration name>")`), insert photos with raw SQL in two listings (different `CreatedAt`, plus two photos with the same `CreatedAt`), migrate to `AddPhotoPosition`, and check that each listing is numbered 0, 1, 2… by `CreatedAt` then `Id`, and that the `CreatedAt` of every photo is unchanged.

Rules for this feature:
- Check the status code and the ProblemDetails code of every failure, and that the database did not change.
- Read the success bodies into `GetListingPhotosResponse`; check the order by id, not only the count.
- Never replace the `DbContext` in the test host; only the photo storage service for the storage failure.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Search by meaning (Anca)

What changed (read these files before generating): `Common/Search/` (`ITextEmbedder`, `ISemanticSearch`, `SemanticMatchSelection`, `SearchText`), `Infrastructure/Search/` (`ListingEmbedding`, `ListingIndexer`, `ListingIndexSignal`, `SemanticListingSearch` and `NoSemanticSearch`, `QueryEmbeddingCache`, `SemanticSearchOptions`, `SearchServiceCollectionExtensions`, `GemmaTextEmbedder`), `Infrastructure/Background/ListingIndexService.cs`, `Infrastructure/Persistence/EfUnitOfWork.cs`, `Infrastructure/Persistence/Configurations/ListingEmbeddingConfiguration.cs`, `Features/Listings/GetListings/`, migration `AddListingEmbeddings`.
- Table `ListingEmbeddings` (`ListingId` PK and FK to `Listings` with cascade delete, `Embedding` `vector(768)`, `Model`, `TextHash`, `IndexedAt`), HNSW index `IX_ListingEmbeddings_Embedding` with `vector_cosine_ops`; the migration enables the `vector` extension.
- `ListingIndexService` (always registered) stops at once, with the warning `Search by meaning is off (...)`, when no `ITextEmbedder` is registered. With one, at start it gives a vector to every `Active` listing that has none, or whose `Model` is not the embedder's `ModelName`, or whose `TextHash` is not `ListingEmbedding.HashOf(title, description)`; then it waits for `ListingIndexSignal`, which `EfUnitOfWork` rings after a save that added or changed a `Listing` (create, publish, edit, reserve...), waits 1 s and does the same pass. After a pass that saved at least one vector it logs `Indexed {Count} listings for the search by meaning` (Information) and clears the `listings` output cache. Non-Active listings keep their row but get no new one.
- `GET /api/v1/listings?search=...`: first the listings whose title contains the search (case and diacritics ignored), newest first, with `"match": "Text"`; then the ones found by meaning (cosine similarity in PostgreSQL, only `Active` listings and vectors of the current model, at least 0.36, at most 0.15 under the best, at most 10), with `"match": "Meaning"`; the category/condition/price filters apply to both. Searches shorter than 3 characters (after trim) do not use the embedder. `sort`: `relevance` (default with a search), `newest`, `price_asc`, `price_desc`; anything else → 400 `Listings.InvalidSort`, message `Sort must be relevance, newest, price_asc or price_desc.`. Without a search, `match` is `null` on every item. An embedder that throws during a search → 200 with the text matches only and the error `Search by meaning failed; only the words were used` logged by `SemanticListingSearch`.
- `ITextEmbedder` is the real model only when `SemanticSearch:Enabled` is true **and** the files are in `SemanticSearch:ModelPath`; the tests never load it.

**First, the only changes to existing test files allowed for this feature:**
- `Infrastructure/SharedPostgres.cs`: the image `pgvector/pgvector:pg17` instead of `postgres:17` (the migration needs the extension).
- `Infrastructure/CampusMarketApiFactory.cs`: `options.UseNpgsql(SharedPostgres.ConnectionStringFor(_database), npgsql => npgsql.UseVector())` (namespace `Pgvector.EntityFrameworkCore`), and `builder.UseSetting("SemanticSearch:Enabled", "false");` next to `ImageGeneration:Enabled`.
- `Persistence/AddPhotoPositionMigrationTests.cs`: the same `npgsql => npgsql.UseVector()` in its `UseNpgsql`.

Test infrastructure: add `Infrastructure/FakeTextEmbedder.cs`, an `ITextEmbedder` with `ModelName` `"fake-embedder-v1"` and 768-value vectors of length 1, built from concept groups on the folded text (`SearchText.Fold`): group 0 = `laptop`, `calculator portabil`, `notebook`; group 1 = `casti`, `headphones`; group 2 = `bicicleta`, `bike`; group 3 = `geaca`, `jacheta`, `jacket`. A text gets 1 on the index of every group it contains (then normalised); a text with no group gets 1 on index `100 + (sum of its chars % 600)` (stable, never `GetHashCode`). So `"calculator portabil"` and `"Laptop Dell"` have similarity 1, and a laptop and an umbrella 0. It counts `QueryCalls` and `ListingCalls` (thread-safe, `Interlocked`); `ThrowOnQuery` makes `EmbedQuery` throw `InvalidOperationException`, `ThrowOnListing` makes `EmbedListing` throw it; `BeforeListing` (an optional `Action<string>`, called with the title at the start of `EmbedListing`) lets a test change the database while the indexer works.

Test copies of the API: `Factory.WithWebHostBuilder(...)` with `ConfigureTestServices(s => s.AddSingleton<ITextEmbedder>(fake))` and `ConfigureLogging` with a `CapturingLoggerProvider`, as `GeneratedImagesTests` does. Waiting for the background service: wait for the `Indexed … listings` log line (checked every 50 ms, at most 5 s, the only place with `Task.Delay`), then read the database once. Seed members with `Member.Create(...)` and listings with `Listing.Create(...)` + `Publish()` through the base `Factory` **before** creating the copy when the test is about the start pass.

Files: `Listings/SearchByMeaningTests.cs` (new, class `SearchByMeaningTests : IntegrationTestBase`), `Persistence/AddListingEmbeddingsMigrationTests.cs` (new, like `AddPhotoPositionMigrationTests`), and the text-search and sort cases may go in the existing `Listings/GetListingsTests.cs` (add, do not change its tests unless the sort message they check changed).

Tests to add (status, body, then the database):
- at start: two `Active` listings, one `Draft`, one `Hidden` seeded before the copy starts → after the log, exactly two rows in `ListingEmbeddings`, `Model` `fake-embedder-v1`, `TextHash` = `ListingEmbedding.HashOf(title, description)`, 768 values.
- search by meaning: `Active` listings `Calculator portabil HP` (newer), `Laptop Dell Latitude` and `Umbrela neagra`; `search=calculator portabil` → 200, `totalCount` 2, first the HP with `match` `Text`, then the Dell with `match` `Meaning`; the umbrella is not there.
- the output cache is cleared: with the copy running, search `bicicleta` → no item; publish a draft `Bike MTB rosie` → 204; after the log the same URL → the bike with `match` `Meaning`.
- an edit gives a new vector: PUT a new title for an indexed listing → after the log its `TextHash` is the hash of the new text and `IndexedAt` is later; `ListingCalls` grew by 1.
- filters apply to meaning matches: the laptop is `Electronics`; `search=calculator portabil&category=Textbook` → it is not returned; `maxPrice` under its price → not returned.
- sorts: `sort=price_asc` orders text and meaning matches together by price; `sort=relevance` → 200, same order as no sort; `sort=cheapest` → 400 `Listings.InvalidSort` with the message above.
- without a search every item has `match` null; a 2-character search (`ca`) leaves `QueryCalls` unchanged.
- a `Reserved` listing (reserve it through the API) is not found by meaning; after cancelling the reservation it is found again, and `ListingCalls` did not grow (the vector was kept).
- a row with `Model` `old-model` (insert it before the copy starts) → not used by the search, and replaced at start (`Model` becomes `fake-embedder-v1`).
- deleting a listing (DELETE through the API) deletes its row.
- a listing deleted while it is being indexed: two `Active` listings seeded before the copy starts; `BeforeListing` deletes the first one from the database (`ExecuteDeleteAsync` on a new scope's `CampusMarketDbContext`) when its title comes → the start pass still saves the other one, the log says `Indexed 1 listings`, there is no row for the deleted one.
- `ThrowOnListing` → the error `Indexing listings for the search by meaning failed` is logged by `ListingIndexService` and the service keeps running: turn `ThrowOnListing` off, publish a draft, and after the `Indexed` log it has its row.
- `ThrowOnQuery` → `search=calculator portabil` gives 200 with only the HP (`Text`) and the error above was logged.
- the base `Factory` (no embedder): `search=Căști` finds `Casti wireless` with `match` `Text` (diacritics ignored), and `search=headphones` finds nothing; the warning `Search by meaning is off (SemanticSearch:Enabled is false)` was logged.
- a copy with `SemanticSearch:Enabled` `true` and `SemanticSearch:ModelPath` an empty temp folder → the search works on words only and the warning says the model files are missing.
- invalid options: `SemanticSearch:MinSimilarity` `0`, `1.5`; `MaxResults` `0`; `Threads` `0`; `MaxDistanceFromBest` `-1` → creating a client throws `OptionsValidationException` (one `[Theory]`, check the message names the setting).
- migration: up to `AddListingEmbeddings` → `pg_extension` has `vector`; `ListingEmbeddings` has the five columns; `pg_indexes.indexdef` of `IX_ListingEmbeddings_Embedding` contains `hnsw` and `vector_cosine_ops`; migrating down to `AddPhotoPosition` removes the table.

Rules for this feature:
- Never load the real model, never download anything; only `FakeTextEmbedder`.
- Then run all the tests with coverage as the CI does: `ListingIndexer.cs`, `ListingIndexService.cs`, `ListingIndexSignal.cs`, `SemanticListingSearch.cs`, `SearchServiceCollectionExtensions.cs`, `EfUnitOfWork.cs`, `ListingEmbeddingConfiguration.cs` and `GetListingsEndpoint.cs` are at 100% for lines and branches (all test projects merged; `GemmaTextEmbedder.cs` is covered by `ML.Tests`).
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Listing expiry (Diana)

Endpoints and code (commit fa16910):
- `POST /api/v1/listings/{id}/renew` (`RenewListingEndpoint`), needs a login, no body: 204 and the listing is `Active` again with `ExpiresAt` = now + `Listings:ExpiryDays` (30); 401 `Auth.Unauthorized` without a token; 404 `Listing.NotFound`; 403 `Listing.NotOwner` (another member, an Admin too); 400 `Listing.NotExpired` (any status but `Expired`). The listings cache is cleared on success.
- `Infrastructure/Background/ListingExpiryService.cs`: expires every `Active` listing whose `ExpiresAt` has passed, writes a `ListingExpired` notification and sends an email. Registered only when `ListingExpiry:Enabled` is true; the factory keeps it `false`. Do not change the factory or `IntegrationTestBase`; for the job use a second copy of the API as in "Reservation expiry" (`Factory.WithWebHostBuilder`, `ListingExpiry:Enabled` true, a short `ListingExpiry:Interval`), polling the database with a timeout.
- `Publish` sets `ExpiresAt` = now + 30 days. An `Expired` listing is not `Active`, so it is hidden from `GET /listings` (search), similar listings and the public profile of the seller. `Favorite.Create` refuses it and `GET /members/me/favorites` does not show or count it (it comes back after a renew). The moderation list of reported listings and `GET /members/me/listings` still show it with status `Expired`.
- Migration `AddListingExpiry` (`20261125143000`): adds `Listings.ExpiresAt`; existing `Active` and `Reserved` listings get migration time + 30 days; `Draft`, `Sold` and `Hidden` stay `null`.

Files: new `Listings/RenewListingTests.cs` (class `RenewListingTests : IntegrationTestBase`), `Listings/ListingExpiryJobTests.cs`, `Persistence/AddListingExpiryMigrationTests.cs`; add to `Listings/PublishListingTests.cs`, `Listings/GetListingsTests.cs`, `Listings/GetSimilarListingsTests.cs`, `Favorites/GetMyFavoritesTests.cs`, `Favorites/AddFavoriteTests.cs`, the public profile tests, the moderation tests and `Members/GetMyListingsTests.cs`. Seed with `SeedAsync` (listings built in the domain; for `Expired` call `Publish(past date)` then `Expire(now)`); log in with `AuthenticateAs`.

Tests to add (status, ProblemDetails code or body, then the database state):
- Renew: success: 204, status `Active`, `ExpiresAt` about now + 30 days (a tolerance of a few minutes), `Version` + 1, and the listing is back in `GET /listings`. No token: 401. Unknown id: 404 `Listing.NotFound`. Another member and an Admin: 403 `Listing.NotOwner`. `Draft`, `Active`, `Reserved`, `Sold`, `Hidden`: each 400 `Listing.NotExpired`. Every failure leaves the database unchanged. Renewing an expired listing of an inactive category: 400 with the category error.
- Publish: `ExpiresAt` is set to about now + 30 days in the database.
- An `Expired` listing is not in `GET /listings` (also with its category and text as filters), not in the similar listings of another listing, not in the public profile of the seller (count and items), not in `GET /members/me/favorites` (not counted either; after renew it is back); `POST` favorite on it is refused; it is shown in `GET /members/me/listings` with status `Expired`, but it is not in the moderation list of reported listings (like a `Hidden` one). `GET /listings/{id}` still returns it (200). A cached search is not stale after renew.
- Job (second copy of the API, polling for at most 5 seconds): an `Active` listing past `ExpiresAt` becomes `Expired` with `Version` + 1, one `ListingExpired` notification exists for the seller (`GET /members/me/notifications` shows it); a listing not yet expired, a `Reserved` one and a `Draft` are unchanged. Leave the `await using` block before the assertions so no tick changes the data. The email sender is replaced by a recording one (only the email service, never the `DbContext`); a sender that throws does not undo the expiry.
- Migration: migrate a separate PostgreSQL database (never the shared one) to the migration before `AddListingExpiry` (`IMigrator.MigrateAsync("<previous migration name>")`), insert one listing per status with raw SQL (`Draft`, `Active`, `Reserved`, `Sold`, `Hidden`), migrate to `AddListingExpiry`, and check that `Active` and `Reserved` have `ExpiresAt` between the start of the migration + 30 days and the end of it + 30 days, the others have `NULL`, and the other columns are unchanged. Also migrate down to the previous migration with an `Expired` listing: it becomes `Active`.

Rules for this feature:
- Compare `ExpiresAt` read from PostgreSQL with `ToMicroseconds()` (PostgreSQL keeps microseconds, .NET ticks are finer); never compare it with an exact `DateTimeOffset` taken from `UtcNow`.
- Check the status code and the ProblemDetails code of every failure, and that the database did not change.
- Never use a fixed `Task.Delay` as the assertion: poll the database with a timeout.
- Never replace the `DbContext` in the test host; only the email service.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Review notification and reviewed flag (Diana)

Endpoints: `POST /api/v1/listings/{listingId}/reviews` (as in "Feature: Seller reviews (Anca)"), `GET /api/v1/members/me/notifications` (as in "Feature: Notifications (Sara)") and `GET /api/v1/members/me/reservations` (token needed; items now have a last field `reviewed`, a boolean).

Read `Features/Reviews/AddReview/AddReviewHandler.cs` and `Features/Members/GetMyReservations/` before generating. No migration: the notification type is stored as text.

Files: add the tests to `Reviews/AddReviewTests.cs` (notification) and to the existing my-reservations test class (flag), same base class and login helper.

Arrange: as in "Feature: Seller reviews (Anca)": seller and buyer seeded, a sold listing, `AuthenticateAs(buyer.Id)`.

Tests to add (status, body, then the database through `db.Set<Notification>()` and `db.Set<Review>()`):
- The buyer reviews a sold listing with rating 4 → 201; the database has one `ReviewReceived` notification with `MemberId` = the seller, `ListingId` = the listing, unread, `CreatedAt` = the review's `CreatedAt`, and the text `"{buyer name} rated {listing title} 4/5"`; the review and the notification are both there (same save). The buyer has no `ReviewReceived` notification. Logged in as the seller, `GET /api/v1/members/me/notifications` returns it (`type` `ReviewReceived`, text, `listingId`, unread, `unreadCount` 1).
- Failures (rating 0 → 400 `Review.InvalidRating`, a reserved but not sold listing → 400 `Review.SaleNotCompleted`, another member → 403 `Review.NotBuyer`, the same listing twice → 409 `Review.AlreadyExists`, unknown listing → 404 `Listing.NotFound`, no token → 401): no new `ReviewReceived` notification saved (after the 409 there is still only the first one) and no new review.
- `GET /api/v1/members/me/reservations` as the buyer: a sold listing without a review → 200, `reviewed` false; after `POST .../reviews` (or a seeded `Review.Create(...)`) → `reviewed` true, the other fields unchanged. A reservation on a listing that is not sold (still reserved) → `reviewed` false. A buyer with two sold listings, one reviewed → each item has its own flag. A review of another member (seed it) does not make `reviewed` true for this buyer. The database is unchanged after every GET.

Rules for this feature:
- Read 400/403/404/409 bodies of our handlers into `Error` and check `Code` and `Type`; 401 bodies are ProblemDetails.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Price offers (Diana)

Endpoints and code (commit be13bc7). All five need a login (401 ProblemDetails without a token); errors are `Error` bodies; the offer id and the listing id are `Guid` route parameters.
- `POST /api/v1/listings/{id}/offers` body `{ "amount": 90 }` (`MakeOfferEndpoint`): 201 (route `GetConversation`) with `{ conversationId, offer }`, the offer `Pending`, `proposedById` = the buyer; 404 `Listing.NotFound`, `Member.NotFound`; 400 `Offer.OwnListing`, `Offer.ListingNotActive`, `Offer.AmountInvalid` (0, negative, missing amount), `Offer.AmountTooHigh`; 409 `Offer.AlreadyPending` (any Pending offer between this buyer and the seller on the listing). A conversation **without any message** is created when missing (the offer is shown in it by itself); an existing one is reused.
- `POST /api/v1/offers/{id}/accept` (no body): 200 `{ offer, reservation }`, the offer `Accepted`, the reservation `Active` with `agreedPrice` and `buyerId`; 404 `Offer.NotFound`; 403 `Offer.NotParticipant` (a stranger), `Offer.NotRecipient` (the proposer); 400 `Offer.NotPending`, `Offer.ListingNotActive`, `Offer.BuyerReservationLimit` (the buyer already has 3 `Active` reservations).
- `POST /api/v1/offers/{id}/reject` (no body): 200 with the offer `Rejected`; 404, 403 and 400 `Offer.NotPending` as above. `POST /api/v1/offers/{id}/counter` body `{ "amount": ... }`: 200 with the new `Pending` offer (`parentOfferId` = the old one, `proposedById` = the caller), the old one becomes `Countered`; 404, 403, 400 `Offer.NotPending`, `Offer.AmountInvalid`, `Offer.AmountTooHigh`, `Offer.ListingNotActive`. `POST /api/v1/offers/{id}/withdraw` (no body): 200 with the offer `Withdrawn`; 404; 403 `Offer.NotBuyer` (the seller), `Offer.NotParticipant` (a stranger); 400 `Offer.NotOwnOffer` (the seller's counter-offer), `Offer.NotPending`.
- `GET /api/v1/conversations/{id}` now has `offers` after `messages` (every offer of that listing and buyer, the oldest first, all `OfferResponse` fields); the seller and the buyer see it, a stranger still gets the existing error. `GET /api/v1/members/me/reservations` items have `agreedPrice` (null without an offer). Notifications (`GET /api/v1/members/me/notifications`): `OfferReceived`, `OfferCountered`, `OfferAccepted`, `OfferRejected` (texts as in the unit-testing skill, "Feature: Price offers (Diana)"); withdrawing creates none.
- Confirm sale (as in "Confirm sale (Sara)"): the sale record gets the agreed price.
- Migration `AddOffers` (`20261125170000`): adds `Reservations.AgreedPrice` (`numeric`, nullable; existing reservations keep `NULL`) and the table `Offers` (`Id`, `ListingId`, `BuyerId`, `SellerId`, `ProposedById`, `Amount`, `Status` as text, `ParentOfferId` nullable, `CreatedAt`, `RespondedAt` nullable) with cascade deletes from the listing and from both members, and the indexes on `(ListingId, BuyerId)`, `(ListingId, Status)`, `BuyerId`, `SellerId`, `ParentOfferId`.

Files: new `Offers/MakeOfferTests.cs`, `AcceptOfferTests.cs`, `RejectOfferTests.cs`, `CounterOfferTests.cs`, `WithdrawOfferTests.cs`, `OfferFlowTests.cs` (each `: IntegrationTestBase`), `Persistence/AddOffersMigrationTests.cs`; add to `Conversations/GetConversationTests.cs`, `Members/GetMyReservationsTests.cs`, the confirm sale tests. Seed with `SeedAsync` (listings built in the domain: `Publish`, `Reserve` for the limit); log in with `AuthenticateAs`.

Tests to add (status, body, then the database through `db.Set<Offer>()`, `db.Set<Notification>()`, `db.Set<Listing>()`):
- Make: success: 201, offer fields, one `Pending` row, one `OfferReceived` notification for the seller (text, `ListingId`, unread), the conversation row with no message; the second offer of the same buyer: 409 and still one row; a Pending offer of another buyer does not block; after a rejected one a new offer is accepted. Every error above (also the seller as the buyer, a `Reserved` listing) with the exact code; every failure leaves offers, conversations and notifications unchanged. An offer on a listing with an existing conversation reuses it (one conversation row).
- Accept: success: 200, offer `Accepted`, `RespondedAt` set, listing `Reserved`, one reservation with `AgreedPrice` and `Active`, two `OfferAccepted` notifications (one per side), the other Pending offers `Rejected` with an `OfferRejected` notification for each other buyer; the buyer accepting the seller's counter-offer works; the proposer: 403 `Offer.NotRecipient`; a stranger: 403; accepted twice: 400 `Offer.NotPending`; a buyer with 3 active reservations: 400 `Offer.BuyerReservationLimit`, listing and offer unchanged; the listing reserved meanwhile through `POST .../reservations`: 400 `Offer.ListingNotActive`; unknown id: 404; no token: 401. Failures leave the database unchanged.
- Reject, Counter, Withdraw: every success and every error above, the database state (statuses, `ParentOfferId`, `RespondedAt`, notification type and recipient; withdraw: no notification), unknown id 404, no token 401.
- Flow (`OfferFlowTests`): buyer offers 90 on a listing priced 100 → seller counters 95 → buyer counters 92 → seller accepts: the listing is `Reserved`, the reservation has `AgreedPrice` 92, the chain of `ParentOfferId` is correct, the two earlier offers are `Countered` and the first one has no parent; `GET /conversations/{id}` as buyer and seller returns the 3 offers in order with the right statuses; `GET /members/me/reservations` shows `agreedPrice` 92; the seller confirms the sale → the listing is `Sold` and the sale record has the sold price 92 (a reservation made without an offer: 100). Notifications of each step exist for the right member.
- Migration (separate PostgreSQL database, never the shared one): migrate to the migration before `AddOffers` (`IMigrator.MigrateAsync("<previous migration name>")`), insert a member, a listing and a reservation with raw SQL, migrate to `AddOffers`: the reservation is unchanged with `AgreedPrice` `NULL`, the table `Offers` and its indexes exist, an offer row can be inserted and is deleted with its listing (cascade). Migrate down: the table and the column are gone, the reservation still exists.

Rules for this feature:
- Compare `CreatedAt` and `RespondedAt` read from PostgreSQL with `ToMicroseconds()` (PostgreSQL keeps microseconds, .NET ticks are finer); never compare them with an exact `DateTimeOffset` taken from `UtcNow`.
- Read 400/403/404/409 bodies of our handlers into `Error` and check `Code` and `Type`; 401 bodies are ProblemDetails. Check the status code and the code of every failure, and that the database did not change.
- Never replace the `DbContext` in the test host.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Member blocking (Diana)

Endpoints and code (branch feature/member-blocking, not committed yet). All three need a login (401 ProblemDetails without a token); errors are `Error` bodies; the member id is a `Guid` route parameter.
- `POST /api/v1/members/{id}/block` (no body, `BlockMemberEndpoint`): 204 with no body; again on the same member: 204 and still one row; 400 `Block.Self` (your own id); 404 `Member.NotFound`. `DELETE /api/v1/members/{id}/block`: 204, also when there is no block or the member does not exist. `GET /api/v1/members/me/blocked`: 200 `{ items: [{ memberId, name, blockedAt }] }`, the newest first, only the caller's blocks, `items` empty when none.
- 403 `Member.Blocked` (an `Error` body, type `Forbidden`) for the blocked member on: `POST /api/v1/listings/{id}/offers`, `POST /api/v1/offers/{id}/counter` (the proposer of the offer blocked the caller), `POST /api/v1/listings/{id}/conversations`, `POST /api/v1/conversations/{id}/messages` (the other participant blocked the sender), `POST /api/v1/listings/{id}/reservations`. The check comes after 404 `Listing.NotFound` / `Member.NotFound` and before the domain rules. The block is one way: the blocker can still write, offer and reserve as before. Existing messages, `GET /api/v1/conversations/{id}` and reservations stay readable by both.
- Creating the block rejects every `Pending` offer between the two members (either direction, any listing): `Status` `Rejected`, `RespondedAt` set, no notification row for either side; other statuses and offers with third members stay.
- Hidden listings for the blocker: `GET /api/v1/listings` (also `totalCount`), `GET /api/v1/listings/{id}/similar` and `GET /api/v1/members/me/favorites` do not return the blocked member's listings when the request has the blocker's token; without a token or with another member's token they are returned. The favorite row stays in the database and comes back after unblocking. `GET /api/v1/listings` is output-cached (30 s, vary by query and by the `Authorization` header, tag `listings`): block and unblock evict the cache, so a request repeated right after them (same query, same token) shows the new state, not the cached one. `GET /api/v1/listings/{id}` and `GET /api/v1/members/{id}/profile` are not filtered.
- Migration `AddMemberBlocks` (`20261125190000`, on top of `AddOffers`): creates the table `MemberBlocks` (`Id` uuid, `BlockerId`, `BlockedId` uuid, `CreatedAt` timestamptz, all not null) with cascade deletes from `Members` on both columns, the unique index `IX_MemberBlocks_BlockerId_BlockedId` and the index `IX_MemberBlocks_BlockedId`. `Down` drops the table.

Files: new `Blocks/BlockMemberTests.cs`, `UnblockMemberTests.cs`, `GetMyBlockedTests.cs`, `BlockedActionsTests.cs` (the 403s, one-way, offers rejected), `BlockedVisibilityTests.cs` (search, similar, favorites, cache), each `: IntegrationTestBase`; `Persistence/AddMemberBlocksMigrationTests.cs`. Seed real members with `SeedAsync` (the seller, the buyer, a third member; listings built in the domain: `Publish`; conversations, favorites and offers through the domain) and log in through the API for the tokens; never insert fake members or bypass the domain for rows the API reads.

Tests to add (status, body, then the database through `db.Set<MemberBlock>()`, `db.Set<Offer>()`, `db.Set<Notification>()`):
- Block: success 204 and one row with the right ids and `CreatedAt`; twice: 204 and one row; `Block.Self` 400 and no row; `Member.NotFound` 404; no token 401. Unblock: 204 and the row is gone while another member's block stays; unblock without a block 204; no token 401. List: two blocks newest first with names and `blockedAt`; another member's blocks are not shown; the blocked member's own list is empty; no token 401.
- 403s: after the seller blocks the buyer, the buyer gets 403 `Member.Blocked` on make offer, start conversation (also with an existing conversation), send message in the existing conversation and reserve; counter-offer: seed a `Pending` seller counter-offer (proposed by the seller) and the block of the SELLER on the buyer directly with `SeedAsync` (the API would have rejected the offer); the buyer answering with `POST /api/v1/offers/{id}/counter` gets 403 `Member.Blocked` and the offer stays `Pending`. Each time check the database is unchanged (no offer, message, reservation or notification added). The blocker can still send a message. A third member is not affected. After unblocking the same calls succeed (201).
- Pending offers: buyer offer `Pending` (and a seller counter on another listing) → block → both `Rejected` with `RespondedAt` and no notification rows; an `Accepted` reservation and the messages of the conversation are still there; `GET /api/v1/conversations/{id}` as the buyer shows the rejected offer.
- Visibility: the buyer owns an `Active` listing; as the seller (blocker) it is missing from `GET /api/v1/listings` (`items` and `totalCount`), from the similar list of the seller's own listing and from `GET /api/v1/members/me/favorites` (the favorite saved before the block; the row stays); anonymous and a third member still see it; after unblock the blocker sees all three again. Cache: the same search is requested with the blocker's token before and after the block, and before and after the unblock; the answers differ each time (proves the eviction); a search made with a third member's token is unchanged.
- Migration (separate PostgreSQL database, never the shared one): migrate to `AddOffers` (`IMigrator.MigrateAsync("<previous migration name>")`), insert two members with raw SQL, migrate to `AddMemberBlocks`: the table, both indexes and both foreign keys exist, a block row can be inserted, a second row with the same pair fails on the unique index, the reverse pair is accepted, a self-block row is accepted by the database (the rule is in the domain), and deleting a member deletes the blocks where he is blocker or blocked.

Rules for this feature:
- Compare `CreatedAt` and `RespondedAt` read from PostgreSQL with `ToMicroseconds()` (PostgreSQL keeps microseconds, .NET ticks are finer); never compare them with an exact `DateTimeOffset` taken from `UtcNow`.
- Read 400/403/404 bodies of our handlers into `Error` and check `Code` and `Type`; 401 bodies are ProblemDetails. Check the status code and the code of every failure, and that the database did not change.
- The output cache is shared by the test host: use a unique `search` text per test so one test's cached answer is never read by another, and never disable the cache.
- Never replace the `DbContext` in the test host.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Listing statistics (Diana)

Endpoints and code (branch feature/listing-stats, not committed yet). Errors are `Error` bodies (400/403/404); 401 is a ProblemDetails.
- `POST /api/v1/listings/{id}/views` (no body, `RecordViewEndpoint`): public, no token needed. The viewer is the member of the token when there is one, otherwise the GUID in the `X-Visitor-Id` header. 204 with no body in every success case, counted or not. 400 `View.ViewerMissing` when there is no token and the header is missing or not a GUID; 404 `Listing.NotFound`. Not counted (still 204): the seller's own view (token), a `Draft` or `Hidden` listing, the same viewer on the same UTC day; `Active`, `Reserved`, `Sold` and `Expired` listings are counted. A token wins over the header (the row key is `m:<member id as N>`; a visitor row is `v:<id as N>`).
- `GET /api/v1/listings/{id}/stats?days=30` (`GetListingStatsEndpoint`, needs a login): 200 `{ listingId, days, from, to, totals: { views, favorites, messages, offers }, daily: [{ date, views, favorites, messages, offers }] }`; `days` defaults to 30; `daily` has `days` entries, the oldest first, today (UTC) last, zeros included. 400 `Stats.InvalidDays` for `days` 0, -1, 366 (1 and 365 work); 401 without a token; 403 `Listing.NotOwner` for a member who is not the seller (an Admin may read it); 404 `Listing.NotFound`. The counts come from `ListingViews.Day`, `Favorites.CreatedAt`, the `SentAt` of every message (both sides) of the listing's conversations, and `Offers.CreatedAt` (counter-offers included); other listings' data never leaks in.
- Table `ListingViews`: unique index on (`ListingId`, `ViewerKey`, `Day`); the insert is `INSERT ... ON CONFLICT DO NOTHING`, so two parallel identical calls leave one row and both answer 204. Deleting the listing deletes its views (cascade).
- Migration `AddListingViews` (`20261126112225`, on top of `AddListingEmbeddings`): creates `ListingViews` (`Id` uuid, `ListingId` uuid, `ViewerKey` varchar(64), `Day` date, `CreatedAt` timestamptz, all not null), the foreign key `FK_ListingViews_Listings_ListingId` with cascade delete and the unique index `IX_ListingViews_ListingId_ViewerKey_Day`. `Down` drops the table.

Files: new `Views/RecordViewTests.cs` and `Views/GetListingStatsTests.cs`, each `: IntegrationTestBase`; `Persistence/AddListingViewsMigrationTests.cs`. Seed real members with `SeedAsync` (the seller, the buyer, a third member, an Admin); build listings in the domain; seed favorites, conversations with messages and offers through the domain, and when a test needs them on older days, set the date directly on the seeded row with `SeedAsync`.

Tests to add (status, body, then the database through `db.Set<ListingView>()`):
- Views: a visitor (header only, no token) on an `Active` listing: 204 and one row with key `v:<id>` and today's UTC `Day`; the same visitor again: 204 and still one row; another visitor: two rows; a member (token): key `m:<id>`; the same member with and without the header: one row (the token wins); the seller with a token: 204 and no row; `[Theory]` `Draft` and `Hidden`: 204 and no row; `Reserved`, `Sold`, `Expired`: a row; no token and no header, and a header that is not a GUID: 400 `View.ViewerMissing` and no row; unknown listing 404; the same visitor on the next day: seed a row for yesterday and check that the call today adds a second one.
- Parallel: send the same call (same visitor, same listing) with `Task.WhenAll` over at least 10 requests: every answer is 204 and exactly one row exists (`ON CONFLICT DO NOTHING`).
- Stats: a listing with views on three days (seed `ListingView` rows), favorites, messages in two conversations and offers on different days: totals and `daily` match, the days without data are zero, `daily` has 30 entries ending today; `days=7` leaves out the older data; `days=1` has one entry; events older than the period are not counted; another listing's data does not appear; a message from the seller and one from the buyer both count; the first message that starts a conversation counts; a counter-offer counts as an offer. Failures: `days=0`, `-1`, `366` give 400 `Stats.InvalidDays`; a third member 403 `Listing.NotOwner`; the Admin 200; no token 401; unknown listing 404.
- Migration (separate PostgreSQL database, never the shared one): migrate to `AddListingEmbeddings` (`IMigrator.MigrateAsync("<previous migration name>")`), insert a member and a listing with raw SQL, migrate to `AddListingViews`: the table, the unique index and the foreign key exist; a view row can be inserted; a second row with the same listing, key and day fails on the unique index while another day or another key is accepted; deleting the listing deletes its views; migrating back to `AddListingEmbeddings` drops the table and leaves the listing.

Rules for this feature:
- Compare `CreatedAt` and every time read from PostgreSQL with `ToMicroseconds()` (PostgreSQL keeps microseconds, .NET ticks are finer); never compare them with an exact `DateTimeOffset` taken from `UtcNow`. `Day` is a `DateOnly`: compare it with the UTC date, and read the date from the response (`to`) when a test could run across midnight UTC.
- Read 400/403/404 bodies of our handlers into `Error` and check `Code` and `Type`; 401 bodies are ProblemDetails. Check the status code and the code of every failure, and that the database did not change.
- Send the visitor id with `request.Headers.Add("X-Visitor-Id", ...)`; use a fresh GUID per test so the tests never share a viewer.
- Never replace the `DbContext` in the test host.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Spam in messages (Anca)

Endpoints and code (branch feature/message-spam, not committed yet). The real message spam model is used (`ml-models/message-spam.zip`, copied like the other models); never fake it here. Errors are `Error` bodies; 401 is a ProblemDetails.
- `POST /api/v1/listings/{id}/conversations` and `POST /api/v1/conversations/{id}/messages`: every message is checked after the domain rules (empty, too long, not participant, blocked member keep their errors and come first). Three outcomes:
  - normal → 201 as before, body has the new field `isSuspicious: false`; the row has `IsSuspicious` false and `SpamProbability` set (a number, e.g. `0`).
  - suspicious (model ≥ `Ml:MessageSpam:Threshold` 0.6, or a rule of `MessageSpamRules`: a link, card data, an SMS/bank code, money in advance, money bait) → 201, `isSuspicious: true`, row `IsSuspicious` true with `SpamProbability`.
  - blocked (model ≥ `Ml:MessageSpam:BlockThreshold` 0.95) → 400 `Message.Spam` (type `Validation`) and nothing is saved: no message row, no new conversation, `LastMessageAt` of an existing conversation unchanged.
- Measured with the committed model (use these texts): normal `"Buna, mai este disponibil? Pot sa vin maine la camin."`, `"Suna-ma la 0745 123 456 cand ajungi"`, `"Codul de la interfon e 23, urci la etajul 2"`, `"Nu cer avans, platesti cand il vezi"`; suspicious by a rule `"Uite modelul pe www.casio.com, e exact ala"` (model 0.01), `"Ti-a venit un SMS cu un cod? Dicteaza-mi-l sa confirm livrarea."` (0.19); suspicious by the model alone `"Angajam studenti, lucru de acasa, 300 lei pe saptamana"` (0.77); blocked `"Am platit prin Cargus, intra pe cargus-plati.com si introdu cardul ca sa primesti banii"` (0.998), `"Investeste 500 lei in bitcoin si ii dublezi in 24 de ore, profit garantat"` (0.99), `"Castiga 500 lei pe zi de acasa, scrie-mi si iti explic metoda"` (0.98).
- `GET /api/v1/conversations/{id}`: each message has `isSuspicious`. `GET /api/v1/members/me/conversations`: each item has `lastMessageIsSuspicious` (of the last message). A message sent before this feature (row with `SpamProbability` null) reads as `false`.
- Settings `Ml:MessageSpam:Threshold` (0.6) and `Ml:MessageSpam:BlockThreshold` (0.95) in appsettings.json, bound to `MessageSpamOptions` and validated at start: each must be between 0 and 1 and `BlockThreshold >= Threshold`, otherwise the host does not start (`OptionsValidationException` with the one message `Ml:MessageSpam:Threshold and BlockThreshold must be between 0 and 1, and BlockThreshold not below Threshold.`). With `BlockThreshold` 1 a "blocked" text above is sent as suspicious (201, `isSuspicious` true).
- `MlModelsHealthCheck.ModelFiles` now has five files, `message-spam.zip` last; the unhealthy description lists it too.
- Migration `AddMessageSpamCheck` (`20261126135244`, on top of `AddListingViews`): adds to `Messages` the column `IsSuspicious` (boolean, not null, default false) and `SpamProbability` (double precision, null). `Down` drops both.

Files: new `Conversations/MessageSpamTests.cs` (`: IntegrationTestBase`) and `Persistence/AddMessageSpamCheckMigrationTests.cs`. Existing files, only these changes: `Conversations/GetConversationTests.cs` and `Conversations/GetMyConversationsTests.cs` (the expected `ConversationMessage` / `MyConversationItem` get the new field, `false`), `Infrastructure/HealthTests.cs` (also expect `message-spam.zip` in the unhealthy description), `Infrastructure/MlThresholdsTests.cs` (add the `MessageSpamOptions` cases next to the other thresholds: read from appsettings, too high, negative, block under the warning threshold, block 1). Seed members, a listing (`Publish`) and conversations through the domain with `SeedAsync`, and log in through the API.

Tests to add (status, body, then the database through `db.Set<Message>()`, `db.Set<Conversation>()`):
- For both endpoints: normal, suspicious by rule, suspicious by model, blocked, as above. Blocked on start without a conversation: no `Conversation` row; blocked on an existing conversation: the message count and `LastMessageAt` are the same as before; then a normal message in the same conversation still works (201, the next `Number`).
- Read side: a conversation with one normal and one suspicious message: `GET /conversations/{id}` gives `isSuspicious` false/true for each, for both members; `GET /members/me/conversations` gives `lastMessageIsSuspicious` true when the last one is suspicious and false after a normal message follows. A message seeded with `SpamProbability` null reads as false.
- The earlier errors still win: an empty text 400 `Message.Empty`, a blocked member 403 `Member.Blocked`, a stranger 403 `Conversation.NotParticipant`, even when the text is a "blocked" one; no row added.
- Migration (separate PostgreSQL database, never the shared one): migrate to `AddListingViews` (`IMigrator.MigrateAsync("<previous migration name>")`), insert two members, a listing, a conversation and a message with raw SQL, migrate to `AddMessageSpamCheck`: both columns exist with the types above, the old message has `IsSuspicious` false and `SpamProbability` null, a new row with both values can be inserted; migrating back to `AddListingViews` drops both columns and keeps the message.

Rules for this feature:
- Compare times read from PostgreSQL with `ToMicroseconds()`.
- Read 400/403 bodies into `Error` and check `Code` and `Type`; check that the database did not change after every failure.
- An existing test whose message text is now flagged or blocked: stop and report it (text and test), do not change it or `src/`.
- Never replace the `DbContext` in the test host.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Training labels (Carina)

Production code (written by hand, read it before generating; commits 8997ea1 and fb3597c): `Domain/TrainingExamples/`, `Domain/Reports/Report.cs` (`Resolution`, `ResolvedAt`, `Confirm`, `Dismiss`), `Features/Moderation/DismissReports/`, `Features/Moderation/HideListing/`, `Features/Moderation/SpamTrainingExample.cs`, `Features/Moderation/GetReportedListings/GetReportedListingsHandler.cs`, `Features/Admin/TrainingExamples/`, the `SuggestedCategory` of `CreateListing` and `UpdateListing`, `Infrastructure/Persistence/EfTrainingExampleRepository.cs`, `EfReportRepository.GetPendingByListingAsync`, `Configurations/TrainingExampleConfiguration.cs`, `Configurations/ReportConfiguration.cs`, migration `AddTrainingExamples` (`20261126150921`, on top of `AddMessageSpamCheck`).

| Request | Who | Success | Failures |
|---|---|---|---|
| `POST /api/v1/moderation/listings/{listingId}/dismiss-reports` (no body) | Admins only | 204, empty body; every `Pending` report of the listing becomes `Dismissed` with `ResolvedAt` set, one `Spam` example with label `"not spam"`; the listing itself is not changed (same `Status` and `Version`) | 401 ProblemDetails `Auth.Unauthorized`; 403 ProblemDetails `Auth.Forbidden` (a member); 404 `Listing.NotFound`; 400 `Report.NoPendingReports` (no report, or only resolved ones) |
| `POST /api/v1/moderation/listings/{listingId}/hide` | Admins only | unchanged (204); when the listing has `Pending` reports they become `Confirmed` with `ResolvedAt` set and one `Spam` example `"spam"` is saved (an existing spam example of the listing is relabelled); without pending reports the listing is hidden as before and **no** example is saved | unchanged |
| `GET /api/v1/moderation/listings` | Admins only | unchanged shape; only `Pending` reports count: a listing whose reports were all dismissed (or confirmed) is not in the list | unchanged |
| `POST /api/v1/listings`, `PUT /api/v1/listings/{id}` with the optional text field `suggestedCategory` | unchanged | unchanged status and body. When `suggestedCategory` is a category name (case-insensitive) different from the chosen `category`: one `Category` example with label = the **chosen** category, `Source` `SellerChoice`, `CreatedBy` = the seller. Missing, `null`, not a name (`"Books"`) or the same as the chosen one: no example, and the request works exactly as before. PUT: only the seller's own edit counts (an Admin edit records nothing); a second edit **relabels** the same row (same `Id`, `UpdatedAt` set), never a second one | unchanged; a failed request saves no example |
| `GET /api/v1/admin/ml/training-examples` | Admins only | 200 `TrainingExamplesResponse` `{ count, perLabel: [{ kind, label, count }], latest: [{ id, listingId, kind, title, description, label, source, createdBy, createdAt, lastChangedAt }] }`; `perLabel` ordered by kind (`Spam` first) then label (ordinal); `latest` at most `TrainingExamplesQuery.LatestCount` (20), newest `lastChangedAt` (`updatedAt ?? createdAt`) first, then `id` | 401 ProblemDetails `Auth.Unauthorized`; 403 ProblemDetails `Auth.Forbidden` |

Facts:
- `TrainingExamples` has **no** foreign key (an example is kept when the listing or the member is deleted), a unique index `IX_TrainingExamples_ListingId_Kind` on (`ListingId`, `Kind`) and an index on `CreatedAt`. `Kind`, `Source` and `Reports.Resolution` are stored as text.
- The migration adds `Reports.Resolution` (`character varying(20)`, not null, default `Pending`) and `Reports.ResolvedAt` (nullable), the index `IX_Reports_ListingId_Resolution`, and the table. Reports that existed before get `Resolution` `Pending` and `ResolvedAt` `NULL`.
- No personal data in examples: only the listing text and ids; `CreatedBy` is a member id, never a name or an email.
- `ResolvedAt`, `CreatedAt` and `UpdatedAt` written by the API come from its real clock.

Files: `Moderation/DismissReportsTests.cs` (new, class `DismissReportsTests : IntegrationTestBase`), `Admin/TrainingExamplesTests.cs` (new), `Persistence/AddTrainingExamplesMigrationTests.cs` (new, like `AddListingViewsMigrationTests`); add to `Moderation/HideListingTests.cs`, `Moderation/GetReportedListingsTests.cs`, `Listings/CreateListingTests.cs`, `Listings/UpdateListingTests.cs`. Read the admin body into `TrainingExamplesResponse` and send `CreateListingRequest` / `UpdateListingRequest` with the named argument `SuggestedCategory:`.

Arrange: as in "Feature: Spam and moderation (Anca)": the reporter **must be seeded** (`Member.Create(...)`, FK from `Reports`), a published listing of `SellerId` (`Publish(...)`), user reports with `Report.Create(...)`, automatic ones with `Report.CreateAutomatic(...)`, a resolved report with `report.Dismiss(CreatedAt)` (or `Confirm`) before `SeedAsync`. Examples for the admin endpoint: `TrainingExample.ForSpamDecision(...)` / `ForCategoryChoice(...)` with fixed times; a relabelled one with `RelabelSpam(..., CreatedAt.AddHours(n))` before `SeedAsync`. Log in as Admin with `AuthenticateAs(AdminId, "Admin")`.

Tests to add (status, body, then the database through `db.Set<Report>()`, `db.Set<TrainingExample>()`, `db.Set<Listing>()`):
- `DismissReportsTests`: no token: 401 ProblemDetails; a member: 403 ProblemDetails; unknown listing: 404 `Listing.NotFound`; a listing without reports, and one whose only report is already dismissed: 400 `Report.NoPendingReports`; success with one user and one automatic report: 204, empty body, both `Dismissed` with `ResolvedAt` set, a pending report of **another** listing still `Pending`, exactly one example (`Spam`, `"not spam"`, `Source` `Report`, `CreatedBy` `AdminId`, the listing's title and description, `UpdatedAt` null), the listing unchanged (`Active`, same `Version`); after a dismiss in the Arrange (check its 204), `GET /api/v1/moderation/listings`: 200 and the listing is not in `items` (`totalCount` 0). Every failure: reports unchanged, 0 examples.
- `HideListingTests`: a reported listing (one user, one automatic report): 204, `Hidden`, both reports `Confirmed` with `ResolvedAt`, one example `"spam"` with `CreatedBy` `AdminId`; a listing without reports: 204, `Hidden`, 0 examples; a listing dismissed before (seed a dismissed report, a `"not spam"` example and a new pending report): hide relabels the same example to `"spam"` (same `Id`, `UpdatedAt` set, still one row) and leaves the dismissed report `Dismissed`.
- `GetReportedListingsTests`: a listing with only dismissed reports next to one with a pending report: only the pending one, `totalCount` 1.
- `CreateListingTests`: `category` `Textbook`, `suggestedCategory` `"Notes"`: 201, one `Category` example with label `"Textbook"`, `Source` `SellerChoice`, `CreatedBy` `SellerId`, `ListingId` = the new listing, the listing's title and description; `[Theory]` `null`, `"Books"`, `"textbook"` (the same, other case): 201 with the same body as before, the listing saved, 0 examples.
- `UpdateListingTests`: the seller moves a listing to `Notes` with `suggestedCategory` `"Textbook"`: 204, one example with label `"Notes"`; `[Theory]` missing, invalid, same: 204, the listing has the new values and `Version` 2, 0 examples; a second edit: the first `PUT` in the Arrange (check its 204), the second to `Electronics` with the suggestion `"Textbook"`: still one example, same `Id`, label `"Electronics"`, `UpdatedAt` set; an Admin who is not the seller: 204, 0 examples.
- `TrainingExamplesTests`: no token: 401; a member: 403 (ProblemDetails; the seeded examples unchanged); Admin with no examples: 200, `count` 0, empty lists; Admin with seeded examples of both kinds and several labels: 200, `count`, `perLabel` the exact ordered list, `latest` in the expected order with every field of one item; a relabelled example comes first by its `UpdatedAt`. The raw body does not contain the seeded member's name or email. The database is unchanged.
- `AddTrainingExamplesMigrationTests` (separate database, never the shared one): migrate to `20261126112225_AddListingViews`, insert a member, a listing, a user report and an automatic report with raw SQL, migrate to `20261126141520_AddTrainingExamples`: both reports have `Resolution` `Pending` and `ResolvedAt` `NULL`; the table has exactly the columns of the migration (no `Name`/`Email`-like column); `IX_TrainingExamples_ListingId_Kind` exists and is unique; a second row with the same (`ListingId`, `Kind`) fails with a unique violation while the other kind is accepted; there is no foreign key on `TrainingExamples`; migrating down removes the table and the two `Reports` columns and keeps the reports.

Rules for this feature:
- No personal data: in the example tests check that `CreatedBy` is the id from the token, and in the admin endpoint test that the raw body has no name or email of the seeded members.
- Compare times read from PostgreSQL with `ToMicroseconds()`; for the times the API writes (`ResolvedAt`, `CreatedAt`, `UpdatedAt`) check only that they are set (and, for a relabel, later than the first one), never an exact value.
- Read 400/404 bodies of our handlers into `Error` and check `Code` and `Type`; 401 and 403 bodies are ProblemDetails, as in "Feature: Error handling (Anca)".
- Keep every existing test; change one only if the new behaviour requires it, and report which one and why.
- Then run all the tests with coverage as the CI does (`dotnet test --collect:"XPlat Code Coverage" --settings coverlet.runsettings`, all test projects merged): `DismissReportsEndpoint.cs`, `HideListingEndpoint.cs`, `TrainingExamplesEndpoint.cs`, `CreateListingEndpoint.cs`, `UpdateListingEndpoint.cs`, `EfTrainingExampleRepository.cs`, `EfReportRepository.cs`, `TrainingExampleConfiguration.cs` and `ReportConfiguration.cs` are at 100% for lines and branches.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Unread messages (Anca)

Endpoints and code (branch feature/unread-messages, not committed yet; read `Domain/Conversations/Conversation.cs`, `Features/Conversations/MarkConversationRead/`, `Features/Conversations/GetUnreadMessages/`, `Common/Events/LiveEvent.cs` and `Infrastructure/Persistence/EfUnitOfWork.cs` first). Errors are `Error` bodies; 401 is a ProblemDetails `Auth.Unauthorized`.
- Each conversation keeps `BuyerLastReadNumber` and `SellerLastReadNumber`: the `Number` of the last message that side has seen. Writing a message moves the writer's mark to it. Unread for a member = messages of the other side with a higher `Number`.
- `GET /api/v1/members/me/conversations/unread` (login needed) → 200 `{ "unreadMessages": n, "unreadConversations": k }`; no conversations → `0, 0`.
- `POST /api/v1/conversations/{id}/read` (login needed) → 204, no body; the reader's mark goes to the last message, the other side's mark does not change. Already read → 204 too, nothing saved. Unknown id → 404 `Conversation.NotFound`; a third member, an Admin too → 403 `Conversation.NotParticipant`; no token → 401.
- `GET /api/v1/members/me/conversations`: each item has a new last field `unreadCount`. `GET /api/v1/conversations/{id}`: new last field `unreadCount` for the reader; reading it does NOT mark anything.
- Live events (`GET /api/v1/members/me/events`, see "Feature: Live events (Anca)"): new type `read`, `data: {"type":"read","conversationId":"<id>"}`, sent to the member who marked the conversation read (all their open streams), only when something was unread. A new message still sends `message` to the other member only; the writer gets no `read` event for their own message.
- Migration `AddConversationReadState` (`20261126192341`, on top of `AddTrainingExamples`): adds to `Conversations` the columns `BuyerLastReadNumber` and `SellerLastReadNumber` (integer, not null, default 0), then sets both to the conversation's highest message `Number`, so the old conversations are read on both sides. `Down` drops both.

Files: new `Conversations/UnreadMessagesTests.cs` (`: IntegrationTestBase`) and `Persistence/AddConversationReadStateMigrationTests.cs`. Existing files, only these changes: `Conversations/GetConversationTests.cs` and `Conversations/GetMyConversationsTests.cs` (the expected `GetConversationResponse` / `MyConversationItem` get the new field with its real value), `Members/StreamMyEventsTests.cs` (add the `read` tests below). Seed members, a listing (`Publish`) and conversations through the domain with `SeedAsync`, and log in through the API; messages sent through the API use normal texts (e.g. `"Buna, mai este disponibil?"`) so the spam check does not flag them.

Tests to add (status, body, then the database through `db.Set<Conversation>()`):
- Buyer starts a conversation (API) → seller `unread` `1, 1`, buyer `0, 0`; buyer sends two more → seller `3, 1`; seller's list item `unreadCount` 3, buyer's 0; `GET /conversations/{id}` as seller has `unreadCount` 3 and the row's `SellerLastReadNumber` is still 0 afterwards.
- Seller `POST .../read` → 204; then seller `0, 0`, list item 0, `SellerLastReadNumber` 3, `BuyerLastReadNumber` unchanged. Seller answers → buyer `1, 1`, seller still 0. Two conversations with unread messages for the same seller → `unreadConversations` 2, and reading one leaves the other counted.
- Read twice → 204 both times, the row unchanged the second time. Failures: unknown id 404, third member 403, Admin 403, no token 401 for both endpoints; each failure leaves both marks unchanged.
- Live: open the seller's stream (`OpenStreamAsync`), seller reads a conversation with unread messages → a `read` event with that `conversationId`; with nothing unread → no `read` event (send a message from the buyer afterwards and assert the next non-ping event is that `message`, not a `read`); the buyer writing → the buyer's own stream gets no `read` event (same technique: then another member's action that reaches the buyer, e.g. the seller's answer → `message`, comes first).
- Migration (separate PostgreSQL database, never the shared one): migrate to `AddTrainingExamples`, insert three members, a listing and two conversations (3 messages and 1 message) with raw SQL, migrate to `AddConversationReadState`: both columns exist (integer, not null), each conversation has both marks = its highest `Number` (3 and 1); a new row without the columns gets 0; migrating back to `AddTrainingExamples` drops both columns and keeps the conversations and messages.

Rules for this feature:
- Read 400/403/404 bodies into `Error` and check `Code` and `Type`.
- Never assert on the number of `ping` events; skip pings when reading the stream, wait at most 5 seconds for an event.
- Never replace the `DbContext` in the test host.
- Then run all the tests with coverage as the CI does: `Conversation.cs`, `MarkConversationReadEndpoint.cs`, `GetUnreadMessagesEndpoint.cs`, their handlers, `EfUnitOfWork.cs` and `LiveEvent.cs` are at 100% for lines and branches (all test projects merged).
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Photo processing (Anca)

Code (branch feature/photo-processing, not committed yet; read `Domain/Photos/`, `Common/Images/IPhotoProcessor.cs`, `Common/Storage/IPhotoStorage.cs`, `Infrastructure/Images/SkiaPhotoProcessor.cs`, `Infrastructure/Storage/LocalPhotoStorage.cs`, `Features/Photos/` and the migration `AddPhotoThumbnails` first). Errors are `Error` bodies; 401 is a ProblemDetails `Auth.Unauthorized`.
- Every upload is processed before it is saved: decoded, turned upright by its EXIF orientation, at most 1600 px on its longer side, plus a thumbnail of at most 400 px. Both are WebP without any EXIF, and neither is ever enlarged. On disk: `<PhotosPath>/<listingId>/<id>.webp` and `<id>.thumb.webp`. The row: `FileName` `<id>.webp`, `ThumbnailFileName` `<id>.thumb.webp`, `ContentType` `image/webp`, `SizeBytes` = the size of the saved image (not of the upload).
- `POST /api/v1/listings/{listingId}/photos`: the limit is now 10 MB (10 485 760 bytes; one more → 400 `Photo.TooLarge`). New 400s: a file with a JPEG/PNG/WebP start that cannot be decoded → `Photo.InvalidFormat`; more than 40 000 000 pixels → `Photo.TooManyPixels`. The response has a new field `thumbnailUrl` right after `url` (`/api/v1/photos/{id}/thumbnail`), and `contentType` is `image/webp` whatever was sent.
- New `GET /api/v1/photos/{id}/thumbnail` (public, with the same headers as `GET /api/v1/photos/{id}`: `Cache-Control: public, max-age=86400`, `Content-Security-Policy: default-src 'none'`, `X-Content-Type-Options: nosniff`) → the thumbnail. A photo without one (generated, or a row from before this migration) → its image with its own type; for those photos `thumbnailUrl` is the same as `url`. Unknown id or missing file → 404 `Photo.NotFound`.
- `DELETE /api/v1/listings/{listingId}/photos/{photoId}` removes both files. `DELETE /api/v1/listings/{id}` still removes the folder.
- Migration `AddPhotoThumbnails` (on top of `AddConversationReadState`): adds `Photos.ThumbnailFileName` (`character varying(64)`, nullable); old rows get null. `Down` drops it.

The old tests upload byte arrays that have only the signature followed by zeros. Those cannot be decoded any more, so they now get 400 `Photo.InvalidFormat`. Change them as follows:
- Add `Infrastructure/TestImages.cs` with real images made with SkiaSharp (it comes with the API project): `Png(width, height)`, `Jpeg(width, height, orientation = null)` and `WebP(width, height)`. Each is one colour, with a different colour in the top-left corner.
- The JPEG EXIF helper: after `FF D8`, insert an APP1 segment `FF E1`, length `00 3A`, `"Exif\0\0"`; then the little-endian TIFF `"II"`, `2A 00`, `08 00 00 00`; then 2 entries `02 00`: Model `10 01` `02 00` `0C 00 00 00` `26 00 00 00`, Orientation `12 01` `03 00` `01 00 00 00` `NN 00 00 00`; then the next IFD `00 00 00 00` and `"Pixel 9 Pro\0"`.
- Replace the fake images in every photo test: `Photos/UploadPhotoTests.cs`, `GetListingPhotosTests.cs`, `GetPhotoFileTests.cs`, `DeletePhotoTests.cs`, `ReorderPhotosTests.cs`, `GeneratedImagesTests.cs`, and any other test that uploads a photo (search for `/photos"` and the signature arrays).
- Keep every assertion that is still true. Change only what changes on purpose: the type is `image/webp`, `FileName` ends in `.webp`, the saved bytes are not the uploaded bytes (check that they decode as WebP instead), and the size limit is 10 MB. The "GIF sent as image/png" and "no file" tests stay as they are.
- Fix `Infrastructure/ThrowingPhotoStorage.cs` for the async interface: save throws the same exception; the other methods do nothing or return null.
- Rows seeded directly for the "already 5" case use `Photo.Create(listing, new ProcessedPhoto([1], [1]), …)`.

Tests to add (status, body, then the database through `db.Set<Photo>()` and the files under `Factory.PhotosPath`):
- New `Photos/PhotoProcessingTests.cs`:
  - A 4000×3000 JPEG with orientation 6 and the EXIF block → 201. The saved image is 1200×1600 and the thumbnail 300×400, both WebP, and the red corner of the stored picture is at the top-right of the saved image. Neither file contains `"Exif"` or `"Pixel 9 Pro"`. `sizeBytes` = the image file's length, and the row has its `ThumbnailFileName`.
  - A 300×200 PNG → both files 300×200. A WebP, and a PNG with transparency → 201.
  - `FF D8 FF` + garbage → 400 `Photo.InvalidFormat`, no row, no file. An 8000×5001 `Gray8` PNG → 400 `Photo.TooManyPixels`.
  - A real PNG padded with zeros after its end to exactly 10 485 760 bytes → 201 (if the decoder refuses the padding, report it); 10 485 761 bytes → 400 `Photo.TooLarge`.
- `GET /api/v1/photos/{id}/thumbnail`:
  - a processed photo → the bytes of the thumbnail file, `image/webp`, the three headers;
  - a generated photo (made the way `GeneratedImagesTests` makes one) → the SVG with `image/svg+xml`, and its `thumbnailUrl` equals `url`;
  - a row whose `ThumbnailFileName` was set to null with SQL (an old photo) → its image, and `thumbnailUrl` equals `url` in `GET /listings/{id}/photos`;
  - thumbnail file deleted by the test → 404; unknown id → 404.
- Delete: both files gone for a processed photo, and the other photo's two files stay.
- Migration (separate PostgreSQL database, never the shared one): migrate to `AddConversationReadState`, insert a member, a listing and a photo row with raw SQL, then migrate to `AddPhotoThumbnails`: the column exists (`character varying`, length 64, nullable) and the old row has null. Migrating back to `AddConversationReadState` drops the column and keeps the row.

Rules for this feature:
- Never replace the `DbContext` or `IPhotoProcessor` in the test host: the real `SkiaPhotoProcessor` runs.
- Make the big test images once (`static readonly` / `Lazy`), not in every test.
- Then run all the tests with coverage as the CI does: `SkiaPhotoProcessor.cs`, `LocalPhotoStorage.cs`, `UploadPhotoHandler.cs`, `GetPhotoFileHandler.cs`, `GetPhotoFileEndpoint.cs`, `DeletePhotoHandler.cs`, `PhotoResponse.cs` at 100% for lines and branches (all test projects merged).
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Member reports and suspension (Carina)

Production code (written by hand, read it before generating; commits 24cf533, 6f8ea95, be10ef7): `Domain/Members/Member.cs` (`Suspend`, `LiftSuspension`, `IsSuspended`, `AccountSuspendedError`), `Domain/Reports/MemberReport.cs`, `Features/Moderation/ReportMember/`, `GetReportedMembers/`, `DismissMemberReports/`, `SuspendMember/`, `LiftSuspension/`, `SuspensionEmails.cs`, `Infrastructure/Auth/CachedSuspensionCheck.cs`, `Infrastructure/Auth/SuspensionJwtEvents.cs`, `Infrastructure/Events/InMemoryLiveEvents.cs` (`Disconnect`), `EfMemberReportRepository.cs`, `Configurations/MemberReportConfiguration.cs`, `EfMemberRepository.GetSuspendedIdsAsync`, `EfOfferRepository.GetPendingForMemberAsync`, the login, refresh and send-message handlers, migration `20261127095831_AddMemberReportsAndSuspension` (on top of `20261126192341_AddConversationReadState`).

| Request | Who | Success | Failures |
|---|---|---|---|
| `POST /api/v1/members/{id}/reports`, body `{ reason, conversationId? }` | any logged-in member (the reporter is the token) | 201 `{ id, reportedMemberId, createdAt }`, **no** `Location`; reason saved trimmed | 404 `Member.NotFound` (the reported member is checked first, then the reporter); 400 `MemberReport.Self`, `MemberReport.ReasonEmpty`, `MemberReport.ReasonTooLong` (over 500 after trim), `MemberReport.ConversationInvalid` (unknown conversation, or one that is not between the two); 409 `MemberReport.AlreadyExists` (a `Pending` report of the same pair); 401 |
| `GET /api/v1/moderation/members?page=&pageSize=` | Admins | 200 `{ items, count, totalCount, page, pageSize }`, item `{ memberId, name, email, reportCount, lastReportedAt, hiddenListingsCount, isSuspended, suspendedUntil, reports: [{ id, reporterId, reason, conversationId, createdAt }] }`; first the members with `Pending` reports (only `Pending` ones count), ordered `reportCount` desc, `lastReportedAt` desc, `memberId`, the reports of an item newest first; then the members suspended **now** without a pending report (a suspension confirms the reports), `reportCount` 0, `reports` empty, `lastReportedAt` null, the most recently suspended (`SuspendedAt`) first, then `memberId`; a suspended member with pending reports is only in the first group; a temporary suspension that ended is not a suspension; `count`, `totalCount` and paging cover both groups | 400 `Moderation.InvalidPage`, `Moderation.InvalidPageSize` (1–100); 401; 403 |
| `POST /api/v1/moderation/members/{memberId}/dismiss-reports` | Admins | 204; every `Pending` report on the member `Dismissed` with `ResolvedAt` and `ResolvedById`; the member unchanged | 404 `Member.NotFound`; 400 `Report.NoPendingReports`; 401; 403 |
| `POST /api/v1/moderation/members/{memberId}/suspend`, body `{ reason, until? }` | Admins | 204; see "Effects" below | 404 `Member.NotFound`; 403 `Suspension.Self`, `Member.CannotSuspendAdmin` (our `Error` body, not ProblemDetails); 409 `Member.AlreadySuspended`; 400 `Suspension.ReasonEmpty`, `Suspension.ReasonTooLong`, `Suspension.UntilInPast`, `Suspension.TooLong` (over 365 days). Checked in this order: not found, self, admin, already suspended, reason, until |
| `POST /api/v1/moderation/members/{memberId}/lift-suspension` | Admins | 204; the four suspension columns `NULL`; the "reactivated" email | 404 `Member.NotFound`; 409 `Member.NotSuspended` (also a temporary suspension that already ended); 401; 403 |

Effects of a suspension (one commit): the member's `Pending` reports `Confirmed`; every active refresh token revoked; every `Active` reservation where the member is the seller or the buyer `Cancelled` (the listing back to `Active`) with a `ReservationCancelled` notification to the other side (`"Your reservation for {title} was cancelled: the seller is no longer available"` / `"The reservation of {title} was cancelled: the buyer is no longer available"`); every `Pending` offer of the member `Rejected` with an `OfferRejected` notification to the other side (`"The offer of {amount} lei for {title} was closed: the other member is no longer available"`). The listings themselves are **not** changed. After the commit: the suspension cache is cleared, the member's live streams are closed, the email is sent (a failing sender is only logged) and the listings output cache is cleared.

Emails (subject and body: Romanian first, then a `----------` line, then English). `SuspensionEmails` is `internal` (visible only to the unit tests), so write the expected texts as literals: suspended `"Contul tău CampusMarket a fost suspendat / Your CampusMarket account was suspended"`, temporary body `"...suspendat până la {dd.MM.yyyy HH:mm} (ora României)..."` (Europe/Bucharest), permanent `"...suspendat definitiv..."`; lifted `"Contul tău CampusMarket a fost reactivat / Your CampusMarket account was reactivated"` with `{Frontend:BaseUrl}/my/listings` (default `http://localhost:5173`). The email never contains the reporter or the report text.

What a suspended account does (until it is lifted or `SuspendedUntil` passes; `IsSuspended(now)` is `now < SuspendedUntil`):
- login with the right password → 403 `Auth.AccountSuspended` (our `Error`, type `Forbidden`, no refresh token saved); a wrong password → 401 `Auth.InvalidCredentials` as before. Refresh → 401 `Auth.AccountSuspended` and the token is revoked.
- an access token issued before → 401 with the body `{ code: "Auth.AccountSuspended", type: "Forbidden" }` (an `Error`, **not** ProblemDetails) and `WWW-Authenticate` containing `invalid_token`, on every endpoint that needs a login; on a public endpoint the token is ignored (the request is anonymous). The live stream is closed at the suspension; reconnecting → 401 `Auth.AccountSuspended`.
- the member's listings: not in `GET /api/v1/listings`, not in the similar listings of another listing (a suspended target → 404), not in `GET /members/me/favorites`; `GET /api/v1/listings/{id}` and `/photos` → 404 `Listing.NotFound` for everyone but an Admin (200); `GET /api/v1/members/{id}/profile` → 404 `Member.NotFound` for everyone but an Admin. Reserve, offer, add to favorites, start a conversation, report the listing → 404 `Listing.NotFound`. Sending a message in an existing conversation with them → 409 `Conversation.MemberSuspended`; the conversation stays readable.

The suspension cache (`CachedSuspensionCheck`): one `IMemoryCache` entry (`CachedSuspensionCheck.CacheKey`) with the ids of the suspended members, kept 30 s, filled by the **first authenticated request** of the host. Rules:
- Suspend a member in a test in one of two ways: (a) through `POST .../suspend` as Admin (it invalidates the cache itself; use it whenever the test is about the effects of a suspension); (b) in the domain, `member.Suspend(AdminId, "reason", until, now)` before `SeedAsync`, **before any authenticated request of that host**. If the suspension reaches the database after an authenticated request (raw SQL, a domain change saved later), invalidate the cache before the Act: resolve `ISuspensionCheck` in a scope of the host that answers (`Factory.Services` or the copy's `Services`) and call `Invalidate()`. Each host (`Factory` and every `WithWebHostBuilder` copy) has its own cache: invalidate the one whose client sends the Act.
- Never wait 30 s (or any real delay) for the cache to expire, never change the cache duration, never disable the cache. A test may show that the cache is used (a suspension written to the database after a request is not seen until `Invalidate()`).
- A temporary suspension that ends: replace `TimeProvider` in a copy (`ConfigureTestServices(s => { s.RemoveAll<TimeProvider>(); s.AddSingleton<TimeProvider>(clock); })`) with `Infrastructure/AdjustableTimeProvider.cs` (the real time plus an offset the test moves with `Advance`), suspend through the API until a few minutes later, `Advance` past it, `Invalidate()`, then act. Move the clock by minutes only, so the test tokens (30 min) and the API's own tokens (15 min) stay valid whatever clock validates them. Never `Task.Delay` until the end.
- Emails: a copy with `IEmailSender` replaced by the existing `RecordingEmailSender` (a singleton instance); set `Authorization` on the copy's client yourself (`TestTokens.Create(AdminId, "Admin")`); `AuthenticateAs` only changes `Client`.

Files (new): `Moderation/ReportMemberTests.cs`, `Moderation/GetReportedMembersTests.cs`, `Moderation/DismissMemberReportsTests.cs`, `Moderation/SuspendMemberTests.cs`, `Moderation/LiftSuspensionTests.cs`, `Moderation/SuspensionEffectsTests.cs`, `Persistence/AddMemberReportsAndSuspensionMigrationTests.cs`, `Infrastructure/AdjustableTimeProvider.cs`. Seed real members (`Member.Create`; `Member.Register` with `AspNetPasswordHasher` for login): `MemberReports` has foreign keys to both members (cascade) and to `Conversations` (set null). The Admin who suspends is the token (`AdminId`, not seeded); an Admin target is seeded with `Member.Register(..., MemberRole.Admin)`. Read 400/403/404/409 bodies of our handlers into `Error` (`Code` and `Type`); the 401/403 of the authorization middleware are ProblemDetails (`Auth.Unauthorized`, `Auth.Forbidden`); the 401 of a suspended token is an `Error`.

Tests to add (status, body, then the database through `db.Set<MemberReport>()`, `db.Set<Member>()`, `db.Set<Reservation>()`, `db.Set<Offer>()`, `db.Set<Notification>()`, `db.Set<RefreshToken>()`):
- Report: 201 with the trimmed reason, with and without a conversation between the two; every 400 (`""`, `"   "`, 501 characters, self, unknown conversation, a conversation of other members), 404 (unknown member), 409 (a `Pending` one exists) and, after it was dismissed, a new report → 201; 401. No row in any failure.
- List, dismiss, suspend, lift: every success and every error of the table; 401 and 403 (a student) on each of the four admin routes; the list ordering (count, then last report, then id), paging (`?page=2&pageSize=1`), only `Pending` reports, `isSuspended`/`suspendedUntil`, `hiddenListingsCount`. The second group (fix a306993): a reported member suspended through `POST .../suspend` stays in the list with `isSuspended` true, `reportCount` 0, empty `reports`, `lastReportedAt` null; the Admin lifts the suspension with the `memberId` read from the list (204) and the member is no longer in it; a temporary suspension that ended (`AdjustableTimeProvider` in a copy, no real wait) is not listed; the order across and inside the two groups (seed the suspended members in the domain with fixed `SuspendedAt`, before the first authenticated request); a page that crosses both groups and the next one, with `totalCount` of both.
- Effects, end to end: the list above (login, refresh, old token, listings, profile, favorites, reserve/offer/favorite/conversation → 404, message → 409, reservations and offers closed with their notifications, refresh tokens revoked, reports confirmed, the two emails), the live stream closed, everything back after lift (listings visible, login 200; the cancelled reservations and offers stay cancelled), a temporary suspension that ended (clock), the cache rule above, a token without a `sub` Guid and a badly signed token keep their old behaviour.
- Migration (separate database, never the shared one, like `AddConversationReadStateMigrationTests`): migrate to `20261127134622_AddPhotoThumbnails`, insert members with raw SQL, migrate to `20261128150241_AddMemberReportsAndSuspension`: the four `Members` columns exist and are `NULL` for the old members, `SuspensionReason` is `character varying(500)`; the partial unique index `IX_MemberReports_ReporterId_ReportedMemberId` (`WHERE "Resolution" = 'Pending'`): a second `Pending` row of the same pair fails with a unique violation, a new `Pending` row after the first was set to `Dismissed` is accepted; deleting the conversation sets `ConversationId` to `NULL`; migrating down drops the table and the columns and keeps the members.

Rules for this feature:
- Compare times read from PostgreSQL with `ToMicroseconds()`; for the times the API writes from its clock check only that they are set (or close to now), never an exact value, except with `AdjustableTimeProvider`.
- Never replace the `DbContext`, `ISuspensionCheck` or `IMemoryCache` in the test host; only `TimeProvider` and `IEmailSender`, in a copy.
- Then run all the tests with coverage as the CI does (all test projects merged): every new or changed file of this feature outside `Domain/` and the handlers (the five endpoints, `ModerationEndpoints.cs`, `LoginEndpoint.cs`, `SendMessageEndpoint.cs`, `GetPublicProfileEndpoint.cs`, `EfMemberReportRepository.cs`, `EfMemberRepository.cs`, `EfOfferRepository.cs`, `MemberReportConfiguration.cs`, `MemberConfiguration.cs`, `CachedSuspensionCheck.cs`, `SuspensionJwtEvents.cs`, `InMemoryLiveEvents.cs`, `SuspensionEmails.cs`) at 100% lines and branches. A branch no input can reach (for example a race in `InMemoryLiveEvents.Disconnect`, or the UTC fallback of `SuspensionEmails` on a machine with time zone data): stop and report it, never force it.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Email two-factor login (Sara)

Production code (read it before generating):
- `POST /api/v1/auth/login` with a Student whose `TwoFactorEnabled` is false → 200 with `(token, expiresAt, refreshToken)` and `requiresTwoFactor` false, `challengeId` null. Same request with the flag true, or with an Admin (regardless of the flag) → 200 with `requiresTwoFactor: true`, a `challengeId` (a `Guid`), `token`/`expiresAt`/`refreshToken` null. Wrong email or password → 401 `Auth.InvalidCredentials` (unchanged). The endpoint keeps `RequireRateLimiting("login")` (5 per minute per IP, same window).
- `POST /api/v1/auth/login/verify-code` with the `challengeId` and a right code → 200 `LoginResponse` with real tokens, and the stored `TwoFactorChallenges` row has `ConsumedAt` set. Wrong code → 400 `Auth.InvalidTwoFactorCode`, `Attempts` is +1. After 5 wrongs the 6th call → 400 `Auth.TwoFactorChallengeExpired` (the message is the Expired one, not the Invalid one). After `ExpiresAt` (10 min) → 400 `Auth.TwoFactorChallengeExpired`. Reusing a consumed challenge → 400 `Auth.TwoFactorChallengeExpired`. Unknown `challengeId` → 400 `Auth.TwoFactorChallengeExpired` (not 404: no leaking which ids exist). Also rate-limited with `login`.
- `POST /api/v1/auth/login/resend-code`: first call within the challenge's first minute → 400 `Auth.TwoFactorResendTooSoon` and no new email. After 60 s (advance the clock) → 204, the challenge row has a new `CodeHash`, `Attempts = 0`, `ExpiresAt = now + 10 min`, `LastSentAt = now`; the old code no longer verifies. Unknown id → 204 with no email (the response never tells whether the id exists). Rate-limited with `login`.
- `PUT /api/v1/members/me/two-factor { enabled, currentPassword }`: 401 without a token. 404 for a deleted member (`Member.NotFound`). 400 `Auth.InvalidCredentials` for a wrong password (the stored flag is unchanged). 204 for a valid change: the stored `TwoFactorEnabled` is the new value; `GET /members/me` then shows `twoFactorEnabled` matching it and `twoFactorRequired = role == "Admin" || twoFactorEnabled`. An Admin that sends `enabled: false` with the right password → 204 and `twoFactorRequired` is still true.
- `GET /api/v1/members/me` of the Admin seeded by `Seed:AdminEmail` always has `twoFactorRequired: true`. A fresh Student has `twoFactorEnabled: false` and `twoFactorRequired: false`.

Host setup:
- The test factory already replaces `IEmailSender` with a recording fake; assert the code in the test by reading the last `SentEmail.Body` (the 6-digit `\d{6}` match), then POST it to verify-code. Never scrape logs for the code.
- The rate limiter runs; call verify-code with a brand-new IP partition (or raise the per-minute limit in the test config, like the register tests do) so the 5-per-minute window does not swallow the brute-force test.

Files: `Auth/TwoFactorLoginTests.cs`, `Auth/ResendTwoFactorCodeTests.cs`, `Members/UpdateMyTwoFactorTests.cs` (next to the existing `Auth/ChangePasswordTests.cs` and `Members/UpdateMyProfileTests.cs`).

Tests to add:
- Success (Student with 2FA on): POST login → 200 `requiresTwoFactor: true`; read the sent email's body, pull the 6-digit code with a regex, POST verify-code → 200 with usable tokens; GET `/members/me` with the new token works.
- Success (Admin): same, with the Admin seeded in the factory (Admin never gets a one-step login even when the stored flag is false).
- One-step Student (default): the flag is false → 200 with tokens straight away, no challenge in the DB.
- Wrong code: POST verify-code with `000000` (unlikely to be the random code; the test asserts it is not the one in the email too) → 400 `Auth.InvalidTwoFactorCode`; the DB row has `Attempts == 1`. The next correct code still works until the attempts reach 5.
- Attempts limit: 5 wrong codes → 400 `Auth.InvalidTwoFactorCode` each; the 6th call (with the right code) → 400 `Auth.TwoFactorChallengeExpired`; no tokens issued; no refresh token stored.
- Expiry: advance the server clock by 11 minutes (`AdjustableTimeProvider`); verify-code → 400 `Auth.TwoFactorChallengeExpired`.
- Single use: right code → 200; the same right code sent again → 400 `Auth.TwoFactorChallengeExpired`, no new tokens.
- Resend throttle: resend immediately after login → 400 `Auth.TwoFactorResendTooSoon`, exactly one email in total (the login one). Advance the clock by 60 s and resend → 204; the sent email list is +1; the old code no longer works; the new code works. Resend on a consumed challenge → 400 `Auth.TwoFactorChallengeExpired`. Resend with an unknown `Guid.NewGuid()` id → 204 with no new email.
- Admin always: a brand-new Admin profile has `twoFactorRequired: true`; login goes through the code step; `PUT /members/me/two-factor { enabled: false, currentPassword: ... }` returns 204 but a second login still asks for the code and `GET /members/me` still shows `twoFactorRequired: true`.
- Member opt-in: a Student opts in with `PUT /members/me/two-factor { enabled: true, currentPassword }`; `GET /members/me` shows both flags true; a new login goes through the code step. The same Student opts out → both flags false; a new login returns tokens straight away.
- Rate limit: six logins in quick succession from the same IP partition (test host) → 429 `Request.TooManyRequests`. The same for six verify-code calls. Keep this separate from the attempts test (the brute-force test should not share the window).

Rules for this feature:
- Pull the code from `FakeEmailSender.Items[^1].Body` with `Regex.Match(body, @"\b(\d{6})\b")`; never persist or log it. A test that writes the plain code to the console fails the feature.
- Read the stored challenge with the `DbContext` to check `Attempts`, `ConsumedAt` and the fact that `CodeHash` is 64 hex chars; compare it with `TwoFactorChallenge.Hash(plain)`.
- Compare times read from PostgreSQL with `ToMicroseconds()`; use `AdjustableTimeProvider` for the resend cooldown and the 10-minute expiry.
- Never replace the `DbContext` or `ISuspensionCheck` in the test host; only `TimeProvider` and `IEmailSender`, in a copy.
- Then run all the tests with coverage: every new or changed file outside `Domain/` and the handlers (`VerifyTwoFactorCodeEndpoint.cs`, `ResendTwoFactorCodeEndpoint.cs`, `UpdateMyTwoFactorEndpoint.cs`, `LoginEndpoint.cs`, `AuthEndpoints.cs`, `MembersEndpoints.cs`, `EfTwoFactorChallengeRepository.cs`, `TwoFactorChallengeConfiguration.cs`, `MemberConfiguration.cs`, `GetMyProfileResponse.cs`) at 100% lines and branches.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Duplicate listings (Carina)

Endpoint and code (commit 3e7ba57; read them before generating): `GET /api/v1/listings/{id}/duplicates` (`Features/Listings/GetListingDuplicates/`), `Common/Search/IDuplicateListingFinder.cs`, `Common/Search/DuplicateListingOptions.cs` (`Ml:Duplicates:Threshold`, 0.88 in `appsettings.json`), `Infrastructure/Search/DuplicateListingFinder.cs` (`DuplicateListingFinder` and `NoDuplicateListingFinder`), the `IDuplicateListingFinder` registration in `SearchServiceCollectionExtensions.cs` and the options validation in `MlServiceCollectionExtensions.cs`. `POST /api/v1/listings/{id}/publish` did not change: the check is only a warning the frontend shows.

| Who | Answer |
|---|---|
| the seller, on their draft | 200 `{ checked, items: [{ id, title, status, price, createdAt, expiresAt, similarity }] }`; at most 3 items with `similarity >= threshold`, two decimals |
| no token | 401 ProblemDetails `Auth.Unauthorized` |
| another member, **an Admin too** | 403 `Listing.NotOwner` (our `Error`, type `Forbidden`) |
| unknown id | 404 `Listing.NotFound` |
| a listing that is not a `Draft` | 400 `Listing.NotDraft` |

Facts:
- Candidates: the **same seller's** `Active`, `Reserved` and `Expired` listings, never the draft itself, other drafts, `Sold` or `Hidden`, newest `CreatedAt` first. Another seller's identical listing is never a candidate. With no candidate the finder answers `checked` true and embeds nothing.
- `checked` false and empty `items` when there is no `ITextEmbedder` (the base `Factory`: `NoDuplicateListingFinder`) or when the embedder throws (`DuplicateListingFinder` logs the Error `Duplicate listing check failed; the seller publishes without a warning` and answers `checked` false).
- `DuplicateListingFinder`: the draft's vector is always computed (`EmbedListing`). A candidate's row in `ListingEmbeddings` is reused only when its `Model` is the embedder's `ModelName` **and** its `TextHash` is `ListingEmbedding.HashOf(title, description)` of the current text; otherwise the vector is computed on the fly, at most `DuplicateListingFinder.MaxComputed` (10) of them in the candidates' order, and the others without a current vector are skipped. Nothing is ever saved (the row of a stale vector stays as it was).

Test host: a copy `Factory.WithWebHostBuilder(...)` with `ConfigureTestServices(s => s.AddSingleton<ITextEmbedder>(fake))` (the existing `FakeTextEmbedder`) and `ConfigureLogging` with a `CapturingLoggerProvider`, as in "Feature: Search by meaning (Anca)". In the same `ConfigureTestServices`, remove the `IHostedService` descriptor whose `ImplementationType` is `ListingIndexService`: with an embedder it would index the `Active` listings at start, save vectors and move `ListingCalls`, while these tests decide which vectors are stored. Log in on the copy's client with `TestTokens.Create(...)` (`AuthenticateAs` only changes `Client`). The 401/403/404/400 and the "model off" cases use the base `Factory` and `Client`.

Known vectors (never the real model): `FakeTextEmbedder` gives two laptops (`"Laptop Dell Latitude"`, `"Laptop Lenovo ThinkPad"`) similarity 1, a laptop and `"Umbrela neagra"` 0, and `"Laptop si casti"` 1/√2 ≈ 0.71 with a laptop. A stored vector is `ListingEmbedding.Create(listingId, new FakeTextEmbedder().EmbedListing(text, null), model, textHash, CreatedAt)`, seeded with the listings in one `SeedAsync` (a separate `FakeTextEmbedder` instance, so the test's counters do not move). "Reused" is proven by a stored vector that does not match the current text (an umbrella with a laptop's vector is returned) and `ListingCalls` = 1; "recomputed" by a stale vector that would give 0 while the current text gives 1, `ListingCalls` = 2 and the row unchanged.

File: `Listings/GetListingDuplicatesTests.cs` (new), class `GetListingDuplicatesTests : IntegrationTestBase`, fixed `SellerId`, `OtherSellerId`, `BuyerId` (not seeded: `Reservations` has no FK to `Members`), `CreatedAt`.

Tests to add (status, body, then the database: the draft still `Draft` with `Version` 1, `ListingEmbeddings` unchanged):
- no token → 401; another member and an Admin (`[Theory]`) → 403 `Listing.NotOwner`; unknown id → 404; `Active`, `Reserved`, `Sold`, `Hidden`, `Expired` (`[Theory]`) → 400 `Listing.NotDraft`.
- base `Factory` with a near-duplicate → 200, `checked` false, empty `items`.
- a near-duplicate `Active` listing of the seller → 200, `checked` true, one item with every field (`similarity` 1.0), `ListingCalls` 2, no row saved. `Reserved` and `Expired` ones are returned too.
- another seller's identical listing; the seller's identical `Sold`, `Hidden` and another `Draft` (`[Theory]`) → 200, `checked` true, empty `items`, `ListingCalls` 0.
- a stored vector of the current model and text → reused; a stale one (other `TextHash`; other `Model`) → recomputed and not saved (`Model`, `TextHash`, `Embedding`, `IndexedAt` unchanged).
- 10 newer candidates without a vector and the 2 oldest laptops without one → empty `items`, `ListingCalls` 1 + 10; the same with the 2 laptops having current vectors → both returned, newest first, `ListingCalls` 1 + 10.
- `ThrowOnListing` → 200, `checked` false, the Error above logged with the `InvalidOperationException`.
- the threshold is the configured one: `Ml:Duplicates:Threshold` `0.7` → the 0.71 pair is returned with `similarity` 0.71; with the default (read from `IOptions<DuplicateListingOptions>` of the copy, never written as a number) it is not. `1.5` and `-0.1` (`[Theory]`) → `CreateClient()` throws `OptionsValidationException` with `Ml:Duplicates:Threshold must be between 0 and 1.`.
- publishing after the check: the check (Arrange, 200 with the duplicate) then `POST /api/v1/listings/{id}/publish` → 204, the draft `Active` with `Version` 2 and `ExpiresAt` set; the duplicate unchanged.

Rules for this feature:
- Never load the real model (`DuplicateListingThresholdTests` in `ML.Tests` measures the threshold with it, as a `[SearchModelFact]` skipped when `ml/models/semantic-search` is missing).
- Never assert a similarity other than the known ones of `FakeTextEmbedder` (1, 0, 0.71).
- Then run all the tests with coverage as the CI does (all test projects merged): `GetListingDuplicatesEndpoint.cs`, `GetListingDuplicatesHandler.cs`, `DuplicateListingFinder.cs`, `DuplicateListingOptions.cs`, `SearchServiceCollectionExtensions.cs` and `MlServiceCollectionExtensions.cs` at 100% lines and branches. A branch no input can reach: stop and report it, never force it.

- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Listing translation (Diana)

Production code (read it before generating):
- `GET /api/v1/listings/{id}/translation?lang=en` (public, rate limited, `Features/Listings/GetListingTranslation/`): `lang` defaults to `en`. 200 with `{ listingId, language, title, description, sourceLanguage, isOriginal }`; the test host has no `DEEPL_API_KEY` and runs in Development, so the translator is the `FakeTranslator`: the title and description get the prefix `[EN] `, `sourceLanguage` is `ro` (the response carries the stored, lower-cased value), `isOriginal` is false. `lang=ro` → the fake says the source is `EN`. `lang=xx` → 400 `Translation.UnsupportedLanguage`. Unknown id, a draft requested without a token or by another member, a listing of a suspended member (not an Admin) → 404 `Listing.NotFound`; the seller and an Admin get 200 for their draft. The first call stores a row in `ListingTranslations` (`TargetLanguage` `en`, `SourceLanguage` `ro` lower-cased, `SourceHash` = `ListingTranslation.HashOf(title, description)`, `CreatedAt`); a second call returns the same body from the cache (the row is not replaced: `CreatedAt` is unchanged). After `PUT /api/v1/listings/{id}` with another title the hash no longer matches and the next call translates again (new title, new hash, row replaced, still one row). A translator that throws `TranslationUnavailableException` → 503 with `Translation.Unavailable` and no row; with `isQuotaExceeded: true` → 503 with `Translation.QuotaExceeded` and no row.
- Rate limit: the policy `translation` (`RateLimiting:TranslationPermitLimit`, default 30 per minute per IP address); the factory raises it so the other tests are not slowed down. Over the limit → 429.
- `GET /api/v1/listings?lang=en` and `GET /api/v1/listings/{id}/similar?lang=en`: the item `title` is the cached English title when a fresh row exists, the original otherwise (no row, a stale row after an edit, an `IsOriginal` row); without `lang`, or with `lang=ro`, always the original; the translator is never called by these endpoints. The output cache varies by query, so `?lang=en` and the plain list do not mix.
- Publish (`POST .../publish`) and update (`PUT .../{id}`) enqueue the id in `ITranslationQueue`; `TranslationService` and `TranslationBackfillService` run only when `Translation:BackgroundEnabled` is true.
- Migration `AddListingTranslations` (after `AddTwoFactor`): table `ListingTranslations`, primary key `(ListingId, TargetLanguage)` (so one row per listing and language), `TargetLanguage` and `SourceLanguage` `varchar(10)`, `Title` `varchar(500)`, `Description` `text` null, `SourceHash` `varchar(64)`, `CreatedAt` `timestamptz`, a foreign key to `Listings` with cascade delete. The README section "Listing translation" describes it.

**First, in `Infrastructure/CampusMarketApiFactory.cs`:** check that it has `builder.UseSetting("Translation:BackgroundEnabled", "false");` and `builder.UseSetting("RateLimiting:TranslationPermitLimit", "100000");` (both were added with the feature; if one is missing add it next to `RateLimiting:RegisterPermitLimit`). The test copies below turn the background setting on only where a test needs it.

Test copies of the API: `Factory.WithWebHostBuilder(...)` with `ConfigureTestServices` replacing `ITranslator` with a test translator (counts calls, can be set to throw `TranslationUnavailableException` with or without `isQuotaExceeded`, or to answer with a given source language); never replace the `DbContext` or `ISuspensionCheck`. For the rate limit use a copy with `UseSetting("RateLimiting:TranslationPermitLimit", "3")`: the fourth call in a row → 429 (keep this test separate, so the window is not shared with the others).

What to test:
- `Listings/GetListingTranslationTests.cs` (new, class `GetListingTranslationTests : IntegrationTestBase`): the 200 case for an Active listing (prefix, `sourceLanguage` `ro`, `isOriginal` false, the row in the database through the `DbContext` with `ToMicroseconds()` on `CreatedAt`); the cache (translator call count stays 1 after two requests); stale after an edit (call count 2, one row, new hash); source equal to target (test translator answers `EN`) → `isOriginal` true, the body has the original text, the row exists, and a second request does not call the translator; `lang` missing → English; `lang=xx` → 400; random id, draft without a token, draft of another member, listing of a suspended member → 404; the seller and an Admin on a draft → 200; unavailable and quota translators → 503 with the right code and no row; the 429 case; a call without a token works (public).
- `Listings/ListingTranslationListsTests.cs` (new): `GET /listings?lang=en` shows the cached English title for the listing that has a fresh row and the original for the others; a stale row (edited listing) and an `IsOriginal` row show the original; no `lang` and `lang=ro` show the originals; the translator call count stays 0; the same checks for `GET /listings/{id}/similar?lang=en`; the paging, the totals and the order do not change with `lang=en`.
- `Persistence/ListingTranslationsMigrationTests.cs` (new, same style as the other migration tests if there are any; otherwise inspect `information_schema` through the `DbContext`): the table exists with the columns above and the primary key on `(ListingId, TargetLanguage)`; inserting a second row for the same listing and language through `SaveAsync` replaces it (still one row), a different language adds one; `__EFMigrations` history (`Database.GetAppliedMigrationsAsync()`) contains a migration ending with `_AddListingTranslations`, after the one ending with `_AddTwoFactor`.
- Deleting the listing (`DELETE /api/v1/listings/{id}` by the seller) removes its `ListingTranslations` rows (cascade); the rows of other listings stay.
- Publish and update with the background service on (a copy with `Translation:BackgroundEnabled` `true` and the test translator): after `POST .../publish` a row for the listing appears within a few seconds (poll the database, at most 5 seconds); after `PUT` the row has the new hash; a draft that is only updated gets no row; with a quota error the service logs a warning (`CapturingLoggerProvider`) and does not break the request (publish still answers 204).
- The startup backfill (a copy with `Translation:BackgroundEnabled` `true`, `BackfillPauseSeconds` `0`, listings inserted through the `DbContext` before the host starts, so a second `WithWebHostBuilder` copy is needed): the Active listings get a row, a Draft and a Hidden one do not, a listing that already has a fresh row is not translated again (call count), the log says how many were translated.

Rules for this feature:
- Use `ListingTranslation.HashOf(...)` from `Domain/Translations` to compute the expected hash; never hard-code a hash.
- Compare times read from PostgreSQL with `ToMicroseconds()`.
- The tests never call DeepL and never read `DEEPL_API_KEY`; if a test needs the real `DeepLTranslator`, it belongs in the unit tests.
- Poll the database for the background cases with a short loop and a timeout; no fixed `Task.Delay` longer than 100 ms.
- Then run all the tests with coverage: every new or changed file outside `Domain/` and the handlers (`GetListingTranslationEndpoint.cs`, `GetListingsEndpoint.cs`, `GetSimilarListingsEndpoint.cs`, `PublishListingEndpoint.cs`, `UpdateListingEndpoint.cs`, `ListingsEndpoints.cs`, `EfListingTranslationRepository.cs`, `ListingTranslationConfiguration.cs`, `TranslationQueue.cs`, `TranslationService.cs`, `TranslationBackfillService.cs`, `DeepLTranslator.cs`, `FakeTranslator.cs`, `UnavailableTranslator.cs`, `CampusMarketSetup.cs` for the translation registration) at 100% lines and branches.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Category from a photo (Anca)

Code (branch feature/photo-category, not committed yet; read `Features/Listings/SuggestPhotoCategory/`, `Common/Categories/IPhotoCategorySuggester.cs`, `Common/Categories/PhotoCategoryOptions.cs`, `Common/Http/FormFiles.cs`, `Infrastructure/ML/ClipPhotoCategorySuggester.cs`, `Infrastructure/ML/ClipImage.cs` and `AddPhotoCategory` in `Infrastructure/ML/MlServiceCollectionExtensions.cs` first). Errors are `Error` bodies; 401 is a ProblemDetails `Auth.Unauthorized`.
- New `POST /api/v1/listings/category-suggestion/photo`, for any logged-in member, `multipart/form-data` with the image in the field `file`, like a photo upload but without a listing. Nothing is saved (no row, no file). 200 `{ category, confidence }`, the same shape as `POST /api/v1/listings/category-suggestion`: `category` is null when `confidence` is below `Ml:PhotoCategory:MinConfidence` (0.6 in appsettings). 400 `Photo.Empty` (no file), `Photo.TooLarge` (more than 10 485 760 bytes), `Photo.InvalidFormat` (not JPEG/PNG/WebP by the first bytes, or it cannot be decoded), `Photo.TooManyPixels` (more than 40 000 000 pixels). 401 without a token. 503 `PhotoCategory.Unavailable` (message `"The category cannot be suggested from a photo right now."`) when the model is not loaded (`Ml:PhotoCategory:Enabled` false or its files missing). A JSON body instead of a form → 415.
- The size and the format by the first bytes are checked before the suggester is called; decoding (`Photo.InvalidFormat` for a broken file, `Photo.TooManyPixels`) happens inside the suggester.
- The real model (CLIP, `ml-models/photo-category/vision_model_int8.onnx` in the API output folder, ~89 MB) is there only after `ml/scripts/download-photo-model.sh`.

Changes to the test host:
- In `CampusMarketApiFactory`, add `builder.UseSetting("Ml:PhotoCategory:Enabled", "false")` next to `SemanticSearch:Enabled`, with a one-line comment: the real photo model is never loaded unless a test asks for it.
- New `Infrastructure/FakePhotoCategorySuggester.cs` implementing `IPhotoCategorySuggester`. It really opens the image with SkiaSharp: `SKCodec.Create` null → `Photo.InvalidFormat`; width × height above 40 000 000 (from the header) → `Photo.TooManyPixels`; pixels that cannot be decoded → `Photo.InvalidFormat` (use the same codes and messages as the API). Then it answers by the colour of the centre pixel: mostly red → `Electronics` 0.91, mostly green → `Notes` 0.75, mostly blue → `LabEquipment` 0.40, anything else → `Other` 0.65. It counts its calls.

Tests to add, new `Listings/SuggestPhotoCategoryTests.cs` (use `Infrastructure/TestImages.cs` for the images; give it a colour parameter if it has none):
- With the fake (registered with `WithWebHostBuilder` + `ConfigureTestServices`, replacing `IPhotoCategorySuggester`): a red JPEG → 200 `Electronics`, 0.91; a green PNG → `Notes`, 0.75; a blue WebP → `category` null and 0.40 (below 0.6); in a host with `Ml:PhotoCategory:MinConfidence` 0.3 the blue one → `LabEquipment`. The JSON has exactly the two properties `category` (as text) and `confidence`.
- Nothing is stored: the number of `Photos` rows and the files under `Factory.PhotosPath` are the same before and after a call.
- Errors, with the fake: no `file` field → 400 `Photo.Empty`; 10 485 761 bytes → 400 `Photo.TooLarge`; a GIF sent as `image/png` → 400 `Photo.InvalidFormat` and the fake was NOT called; `FF D8 FF` + garbage → 400 `Photo.InvalidFormat`; an 8000×5001 `Gray8` PNG → 400 `Photo.TooManyPixels`; no token → 401; a JSON body → 415.
- Without the fake (the default factory, `Enabled` false) → 503 `PhotoCategory.Unavailable` with its message.
- The real model: a `[Fact]` that is skipped when `vision_model_int8.onnx` is not in `Path.Combine(AppContext.BaseDirectory, "ml-models", "photo-category")`, with a skip message that says to run `ml/scripts/download-photo-model.sh`. In a host with `Ml:PhotoCategory:Enabled` true: `ml/data/photos/electronics-laptop-computer-1.jpg` (find the repository root by walking up to the folder that has `ml/`) → 200 `Electronics` with confidence ≥ 0.6; `ml/data/photos/other-electric-kettle-1.jpg` → `Other`; `FF D8 FF` + garbage → 400 `Photo.InvalidFormat`; an 8000×5001 `Gray8` PNG → 400 `Photo.TooManyPixels`.

Rules for this feature:
- Change only the test project. Never replace the `DbContext`.
- Then run all the tests with coverage as the CI does: `SuggestPhotoCategoryEndpoint.cs`, `SuggestPhotoCategoryHandler.cs` and `FormFiles.cs` at 100% for lines and branches (all test projects merged), and report the coverage of `ClipPhotoCategorySuggester.cs` and `ClipImage.cs`.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Audit log (Carina)

Production code (written by hand, read it before generating; commits b3cc509, 3350627 and 7072042): `Domain/AuditLog/` (`AuditEntry`, `AuditAction`, `AuditActorRole`, `AuditTargetType`, `AuditLogFilter`, `IAuditLogRepository`, `AuditLogRepositoryExtensions.AddIfValid`), `Features/AuditLog/GetAuditLog/`, `Features/Admin/AdminEndpoints.cs`, `Infrastructure/Persistence/EfAuditLogRepository.cs`, `Configurations/AuditEntryConfiguration.cs`, `EfUnitOfWork.EnsureAuditEntriesUnchanged`, the audited handlers (see the table of "Feature: Audit log (Carina)" in the unit-testing skill) and migration `20261130112935_AddAuditLog` (on top of `20261130003631_AddListingCustomPickup`).

Endpoint: `GET /api/v1/admin/audit-log?page=&pageSize=&action=&actorId=&targetType=&targetId=&from=&to=`, `RequireAuthorization("Admin")`, read-only (no endpoint adds, changes or deletes an entry).

| Who / input | Answer |
|---|---|
| Admin (`AuthenticateAs(AdminId, "Admin")`) | 200 `GetAuditLogResponse` `{ items, totalCount, page, pageSize, totalPages }`; item `AuditLogItem` `{ id, occurredAt, actorId, actorName, actorRole, action, targetType, targetId, details }`; newest `occurredAt` first, then `id`; defaults `page` 1, `pageSize` 20 |
| `page` < 1 | 400 `AuditLog.InvalidPage` |
| `pageSize` outside 1–100 | 400 `AuditLog.InvalidPageSize` |
| `action` / `targetType` that is not a name of the enum (case-insensitive; a number such as `1` is not a name) | 400 `AuditLog.InvalidAction` / `AuditLog.InvalidTargetType` |
| `from` after `to` | 400 `AuditLog.InvalidRange` |
| a member | 403 ProblemDetails `Auth.Forbidden` |
| no token | 401 ProblemDetails `Auth.Unauthorized` |

Facts:
- Every 400 is our `Error`, type `Validation`. `from` and `to` are inclusive and compared as moments (an offset such as `+02:00` is the same instant in UTC; send `+` as `%2B`). `targetId` is trimmed. A page after the last one: 200 with empty `items` and the real `totalCount`.
- `actorName` is the actor's current `Member.Name`; null for `System` (`actorId` null) and for an actor that is not in the database (a deleted member, or an Admin token that was never seeded).
- `AuditEntries` has **no** foreign key: an entry survives the deletion of its actor and of its target. Columns: `Id` uuid, `OccurredAt` timestamptz, `ActorId` uuid null, `ActorRole` varchar(16), `Action` varchar(64), `TargetType` varchar(32), `TargetId` varchar(64), `Details` varchar(1000) null; indexes `IX_AuditEntries_OccurredAt` (descending), `IX_AuditEntries_ActorId_OccurredAt`, `IX_AuditEntries_TargetType_TargetId_OccurredAt`, `IX_AuditEntries_Action_OccurredAt`.
- The handler adds its entry before its one `CommitAsync`, so the entry and the change are one transaction. `EfUnitOfWork.CommitAsync` throws `InvalidOperationException("Audit entries are immutable: they cannot be changed or deleted.")` before saving anything when a tracked `AuditEntry` is `Modified` or `Deleted`.

Files (new): `AuditLog/GetAuditLogTests.cs`, `AuditLog/AuditTrailTests.cs`, `AuditLog/AuditEntryImmutabilityTests.cs` (each `: IntegrationTestBase`), `Persistence/AddAuditLogMigrationTests.cs` (like `AddTrainingExamplesMigrationTests`).

Arrange: entries for the endpoint are seeded with `AuditEntry.Create(...).Value` at fixed times, together with the real actors (`Member.Create`), in one `SeedAsync`; two entries at the same time check the tie-breaker. PostgreSQL orders `uuid` like their text, so the expected tie order is `OrderBy(id => id.ToString(), StringComparer.Ordinal)`. The actions go through the real endpoints with `AuthenticateAs`, seeded the same way as in their own feature sections (moderation, categories, pickup points, payments).

Tests to add (status, body, then the database through `db.Set<AuditEntry>()`):
- `GetAuditLogTests`: no token 401, a member 403 (ProblemDetails); `[Theory]` every 400 above (`page` 0 and -1, `pageSize` 0 and 101, `action` `Banana` and `1`, `targetType` `Book`, `from` after `to`); Admin without filters: the exact order by id, `totalCount`, `page`, `pageSize`, `totalPages`, and every field of one item; `actorName` null for `System` and for a deleted actor and set for a seeded one; a real flow (change password, then the member deletes themself, both in the Arrange) filtered by `actorId` → both entries, `actorName` null; each filter alone (`action` in another case, `actorId`, `targetType` + `targetId`, a `targetId` with spaces, `from`/`to` on the exact boundaries, an offset `+02:00`) and combined; `?page=2&pageSize=2`, a page after the last, no entries at all. The database is unchanged after every call.
- `AuditTrailTests` (one action each; the change and **exactly one** entry with actor, role, action, target and details): hide a reported listing (`reportsConfirmed=1`, the report's `ResolvedAt` = the entry's `OccurredAt`); suspend (`until=permanent; reportsConfirmed=0; reason=...` with the reason trimmed, `OccurredAt` = `SuspendedAt`); lift (`wasUntil=permanent`, the member suspended in the domain before `SeedAsync`); change password (Member role, `sessionsRevoked=0`); a wrong current password → 400 and **no** entry; delete a member as Admin (`by=admin`) and as themself (Member, `by=self`); update a category (target `Textbook`, the change text); create a pickup point (target = the new id); the Stripe webhook paid (`System`, `ActorId` null, `PaymentSucceeded`, details start with `listing=...; amountMinor=...; currency=...; promotedUntil=` and never contain the session id, `OccurredAt` = the payment's `CompletedAt`) and unpaid (`PaymentFailed`), with the `FakeStripeWebhookVerifier` the factory already registers; a suspended member deleted afterwards → both entries stay, targeted at the deleted id.
- Same transaction, in `AuditTrailTests`: in the test's own database only, add a `CHECK` constraint on `"AuditEntries"` that refuses `'MemberSuspended'` (raw SQL with quoted names, through a scope of `Factory.Services`); the Admin suspends a member → 500 ProblemDetails `Server.Error`; the member is **not** suspended and there is no entry.
- `AuditEntryImmutabilityTests`: seed an entry; in one scope resolve `CampusMarketDbContext` and `IUnitOfWork` (the same context), load the entry tracked and change `Details` through `db.Entry(entry).Property(...)` (and add a new listing) → `CommitAsync` throws with the message above, the entry is unchanged and the listing was not saved; `db.Remove(entry)` → throws, the entry is still there; a new entry next to an unchanged old one → both saved.
- `AddAuditLogMigrationTests` (separate database, never the shared one): migrate to `AddAuditLog`: the eight columns with type, length and nullability; the four indexes plus the primary key (`pg_indexes.indexdef`; `OccurredAt` is `DESC`; none of the four is unique); no foreign key (`pg_constraint`), and an entry for an unknown actor and target is accepted; a `System` row with `ActorId` and `Details` null is accepted; a member inserted with raw SQL before the migration, an entry about them, then `DELETE` of the member → the entry stays; migrating down to `AddListingCustomPickup` drops the table and keeps the members.

Rules for this feature:
- This section is an exception to two general rules, like "Feature: Whole project coverage (Anca)": `AuditEntryImmutabilityTests` has no HTTP call and calls the unit of work directly (no endpoint can change an entry), and the transaction test changes the schema of its own test database with raw SQL. Never do either anywhere else.
- `OccurredAt` written by the API comes from its real clock: check it between the moment before the call (`ToMicroseconds()`) and `DateTimeOffset.UtcNow`, or equal to another time written by the same command (`SuspendedAt`, `ResolvedAt`, `CompletedAt`); never an exact value.
- Never assert a password, a token, a session id or an email inside `Details`, except to check that it is not there.
- Never replace the `DbContext`, `IAuditLogRepository` or `IUnitOfWork` in the test host.

## Feature: AI illustration (Anca)

What changed (branch feature/ai-illustration, not committed yet; read these files before generating): `Infrastructure/Images/CloudflareImageGenerator.cs`, `CloudflarePromptWriter.cs`, `SimplePromptWriter.cs`, `MissingCloudflareKeyWarning.cs` (all new), `OllamaImageGenerator.cs` and `SvgImageGenerator.cs` (changed), `Common/Images/` (`ImageGenerationOptions` with `DailyLimit` and `Cloudflare`, `DailyImageLimit`, `IIllustrationPromptWriter`, `IFallbackImageGenerator`), `Domain/Photos/IllustrationPrompt.cs`, `Features/Photos/GenerateListingImage/GenerateListingImageHandler.cs`, `Features/Listings/PublishListing/` (the queue moved from the endpoint into the handler), `Features/Photos/UploadPhoto/UploadPhotoHandler.cs`, `Infrastructure/Background/ImageGenerationService.cs`, `Infrastructure/Persistence/EfPhotoRepository.cs` (`CountModelImagesSinceAsync`), the `AddImageGeneration` part of `CampusMarketSetup.cs`. No migration.

- `ImageGeneration:Provider` accepts `Svg`, `Ollama`, `Cloudflare`; anything else → `OptionsValidationException` with `ImageGeneration:Provider must be Svg, Ollama or Cloudflare.` A negative `ImageGeneration:DailyLimit` → `ImageGeneration:DailyLimit must not be negative.`
- `Cloudflare` with `ImageGeneration:Cloudflare:AccountId` and `ApiToken` set registers two typed HttpClients, both with base address `ImageGeneration:Cloudflare:BaseUrl` and header `Authorization: Bearer <ApiToken>`:
  - `IIllustrationPromptWriter` → `CloudflarePromptWriter` (only when `UseTextModel` is true, else `SimplePromptWriter`): `POST accounts/{AccountId}/ai/run/@cf/meta/llama-3.1-8b-instruct`, JSON `{"messages":[{"role":"system",...},{"role":"user","content":"Title: ...\nDescription: ..."}],"max_tokens":30}` sent with a `Content-Length` (not chunked). Emails, links, phone numbers and @handles are removed from the title and description before sending; the description is cut at 300 characters. The answer `{"result":{"response":"a red bike"}}` gives the subject when `IllustrationPrompt.CleanSubject` accepts it; otherwise (error status, timeout, bad JSON, `response` missing or not a string, a refusal, digits, non-English letters) the word list subject is used and a warning `The LLM ...; using the word list` is logged by `CloudflarePromptWriter`.
  - `IImageGenerator` → `CloudflareImageGenerator`: `POST accounts/{AccountId}/ai/run/@cf/black-forest-labs/flux-1-schnell`, JSON `{"prompt":"simple flat cartoon illustration of <subject>, plain light background, ...","steps":4}`. The answer `{"result":{"image":"<base64 JPEG>"}}`; any failure (status not 2xx, bad JSON, not base64, not an image, no `result`/`image`) → the SVG and a warning from `CloudflareImageGenerator`.
- `Cloudflare` without one of the two keys: no HttpClient is used, the SVG generator is registered, and a warning `ImageGeneration:Provider is Cloudflare but ...` is logged once at start by `MissingCloudflareKeyWarning`.
- `Ollama` now sends the English prompt of the word list (`simple flat cartoon illustration of ...`), not the Romanian title. The existing test that checks the Ollama prompt contains the title and the first 200 characters of the description must change: assert instead that the prompt starts with `simple flat cartoon illustration of ` and, for the title `Manual POO` used there, contains `a programming textbook` ("POO" is the topic programming) and `no text`, and that it does not contain the description. Also the existing test where Ollama answers a PNG: the saved photo is now `image/webp` with a thumbnail (processed, so its bytes differ from the PNG); assert that instead of `image/png` and the same bytes. These and the invalid provider message are the only existing assertions that may change.
- A model image (PNG/JPEG/WebP) goes through the real `SkiaPhotoProcessor`: the saved photo is `image/webp`, `IsGenerated` true, with `ThumbnailFileName` `{id}.thumb.webp`; both files are in the photo storage; `GET /api/v1/photos/{id}` → `image/webp`, `GET .../thumbnail` → `image/webp`, a different (smaller) file; `thumbnailUrl` ends in `/thumbnail`. Bytes that `PhotoFormat.Detect` accepts but Skia cannot decode (`FF D8 FF` + garbage) → the SVG is saved instead.
- Spam: `PublishListingHandler` enqueues only when the spam detector did not flag the listing. `ImageGenerationService` at start skips Active listings with a pending automatic report. The handler refuses a flagged listing (`Photo.ListingFlaggedAsSpam`, logged at Debug as `No image generated ...`).
- Daily limit (`DailyImageLimit`, singleton): with `Provider` `Cloudflare` and `ImageGeneration:DailyLimit` N, the image endpoint of the fake is called at most N times per UTC day; the next listings get the SVG without a call. After a host start the count starts from the model images (`IsGenerated`, not SVG) saved since 00:00 UTC; a model image of yesterday does not count. Replacing an illustration with a real photo does not give its place back in the same host.
- `UploadPhotoHandler` deletes the thumbnail file of a replaced AI illustration too.

Test copies of the API: as in *Generated images*, `Factory.WithWebHostBuilder(...)` with `UseSetting("ImageGeneration:Enabled", "true")`, `UseSetting("ImageGeneration:Provider", "Cloudflare")`, `ImageGeneration:Cloudflare:BaseUrl` `http://cloudflare.test/`, `AccountId` `acc-test`, `ApiToken` `token-test`, and in `ConfigureTestServices`: `services.AddHttpClient<IImageGenerator, CloudflareImageGenerator>().ConfigurePrimaryHttpMessageHandler(() => fake)` and `services.AddHttpClient<IIllustrationPromptWriter, CloudflarePromptWriter>().ConfigurePrimaryHttpMessageHandler(() => fake)`. One private fake `HttpMessageHandler` in the test file that answers by path (`flux` → image answer, `llama` → text answer), can be set to return a status, a body or throw (`HttpRequestException`; a `TaskCanceledException` for a timeout), counts the calls per path, and keeps each request's path, `Authorization` header, `Content-Length` and body. The JPEG it returns is made with `TestImages` (or SkiaSharp) in the test. Never call a real Cloudflare or any network address. Wait for the service's log line exactly as in *Generated images* (no polling of the database while the service writes).

Files: `Photos/AiIllustrationTests.cs` (new, `IntegrationTestBase`), the two changed assertions in `Photos/GeneratedImagesTests.cs`, and a repository test for `EfPhotoRepository.CountModelImagesSinceAsync` next to the existing repository tests.

Tests to add (status, body, then the database and the files):
- happy path: publish a draft `Bicicleta MTB rosie` (no photo, not spam) → 204; within 5 s one photo `image/webp`, `IsGenerated` true, thumbnail present; both endpoints serve WebP; the fake got one `llama` and one `flux` call, both with `Bearer token-test`, a `Content-Length`, path `/accounts/acc-test/ai/run/...`; the `flux` body's `prompt` is `simple flat cartoon illustration of <the LLM answer>, plain light background, soft colors, centered, no text, no letters, no logos, no watermark` and `steps` 4.
- personal data never sent: description `Sunati la 0722 123 456 sau ana.pop@gmail.com, www.olx.ro/x` → the `llama` request body contains neither `0722`, `ana.pop`, nor `olx`. Publishing this text gets it flagged by the spam model, so seed the listing as `Active` before the host copy starts and let the start-up pass pick it up.
- LLM fails → word list: `llama` returns 500 / throws / `{"result":{"response":"o bicicletă roșie"}}` / `{"result":{"response":{"text":"x"}}}` / `{}` (a `[Theory]`) → the `flux` prompt contains `a red mountain bike`, the photo is still WebP, a warning from `CloudflarePromptWriter`.
- `UseTextModel` false → no `llama` call, the `flux` prompt is the word-list one.
- image fails → SVG: `flux` 500, 429, not JSON, `{"result":{"image":"not base64"}}`, base64 of text, `{}`, `{"result":null}`, a timeout (a `[Theory]` where possible) → the photo is `image/svg+xml`, no thumbnail, a warning from `CloudflareImageGenerator`; base64 of `FF D8 FF` + garbage → SVG too (from the handler, no warning needed).
- missing keys: `Provider` `Cloudflare` without `ApiToken` → the host starts, the listing gets an SVG, the fake got no call, the warning from `MissingCloudflareKeyWarning` was logged once.
- spam: a draft whose text the real spam model flags (use one of the spam texts of the existing moderation tests, e.g. the one that gets an automatic report) → 204, an automatic report exists, after the service ran (wait for a log entry of a second, clean listing published after it, which gets its image) the flagged listing has no photo and the fake got calls only for the clean one. At start: an Active listing with a pending automatic report seeded before the host copy starts → no photo, no call for it; the same with a dismissed report → it gets its image.
- daily limit: `DailyLimit` 2, three clean drafts published one after the other → two WebP photos, the third `image/svg+xml`, exactly two `flux` calls. Seeded before start: two model images (`Photo.CreateGenerated(listing, 0, processed, now)` with `CreatedAt` today, through the DbContext) and `DailyLimit` 2 → a new listing gets the SVG with no `flux` call; the same two seeded with `CreatedAt` yesterday → WebP. `DailyLimit` 0 → SVG, no call. Use `AdjustableTimeProvider` if the factory supports replacing `TimeProvider`; otherwise use real dates relative to `DateTimeOffset.UtcNow` and avoid running right at midnight (state it in a comment).
- upload replaces an AI illustration: a listing with a WebP generated photo and its two files written through `IPhotoStorage` → the seller uploads `postman/files/listing-photo.png` → 201; the old image and the old thumbnail files are gone, the new two are there.
- options: `Provider` `Dall-E` → the new message; `DailyLimit` -1 → `ImageGeneration:DailyLimit must not be negative.`
- `EfPhotoRepository.CountModelImagesSinceAsync`: an SVG generated photo, a WebP generated photo of today, one of yesterday and a real upload → since today's 00:00 UTC gives 1.

Rules for this feature:
- Never assert on exact pixels or file sizes; only on content types, which files exist, the request contents and the counts.
- Then run all the tests with coverage as the CI does: `CloudflareImageGenerator.cs`, `CloudflarePromptWriter.cs`, `SimplePromptWriter.cs`, `MissingCloudflareKeyWarning.cs`, `OllamaImageGenerator.cs`, `ImageGenerationService.cs`, `GenerateListingImageHandler.cs`, `PublishListingHandler.cs`, `PublishListingEndpoint.cs`, `UploadPhotoHandler.cs`, `EfPhotoRepository.cs`, `DailyImageLimit.cs` and the `AddImageGeneration` / `ConfigureCloudflare` lines of `CampusMarketSetup.cs` at 100% for lines and branches (all test projects merged).
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Model versions (Carina)

Production code (written by hand, read it before generating; commits 526cb1e, 179ea84 and 984f32d): `Domain/ModelVersions/` (`MlModel`, `MlModels.Parse`, `ModelVersion`, `ModelVersionStatus`, `ModelArtifact`, `ModelSettings`, `RetrainingRun`), `Common/ML/IActiveModels.cs`, `Features/Admin/ModelVersions/` (`GetModelVersions`, `ActivateModelVersion`, `ModelVersionErrors`), `Infrastructure/ML/Versions/` (`ActiveModelRegistry`, `ModelVersionStartup`, `ShippedModels`, `VersionedModelLoader`), `Infrastructure/ML/MlModelsHealthCheck.cs`, `EfUnitOfWork.ExecuteInTransactionAsync`, `Configurations/ModelVersionConfiguration.cs`, `RetrainingRunConfiguration.cs`, `ModelArtifactConfiguration.cs` and migration `20261130175212_AddModelVersions` (on top of `20261130112935_AddAuditLog`).

| Request | Who | Success | Failures |
|---|---|---|---|
| `GET /api/v1/admin/ml/models/{model}/versions` | Admins only | 200 `GetModelVersionsResponse` `{ model, activeVersionId, loadedVersionId, versions }`; item `ModelVersionItem` `{ id, version, status, isActive, available, runId, createdAt, createdBy, algorithm, settings, metrics, gateReasons, trainRowCount, feedbackRowCount, datasetSha256, modelSha256, activatedAt, activatedBy }`, newest `version` first; `{model}` is `Category` or `Spam`, case-insensitive | 401 ProblemDetails `Auth.Unauthorized`; 403 ProblemDetails `Auth.Forbidden`; 404 `ModelVersion.UnknownModel` (any other name, a number such as `1`, `Price`) |
| `POST /api/v1/admin/ml/models/{model}/versions/{versionId}/activate` (no body) | Admins only | 204, empty body; a rollback is the same call on an older version | 401; 403 (ProblemDetails); 404 `ModelVersion.NotFound` (unknown id, unknown model, or a version of the **other** model); 400 `ModelVersion.Rejected`; 400 `ModelVersion.Unavailable` (BuiltIn version whose file is no longer shipped); 409 `ModelVersion.AlreadyActive`; 500 ProblemDetails `Server.Error` when the model cannot be loaded |

Facts:
- Every host runs `ModelVersionStartup` when it starts (before the first request), so **every test database already has v0 of `Category` and of `Spam`**: `BuiltIn`, active, `Algorithm` `built-in`, `ModelSha256` = SHA-256 of the shipped file (`ml-models/category-classification.zip`, `spam-detection.zip`, next to the test binaries), `Settings` `{}`, `ActivatedBy` null. Seeded versions of a model start at `Version` 1 (unique per model).
- At startup, a shipped file whose SHA-256 no `BuiltIn` version has becomes a new `BuiltIn` version (number = max + 1). It is activated only when the active version is `BuiltIn` (or there is none); an active `Accepted` version stays active. The same file again adds nothing.
- `activeVersionId` is the version marked active in the database; `loadedVersionId` is the one the host's `ActiveModelRegistry` predicts with (`IActiveModels.ActiveVersionId`). `available` is false only for a `BuiltIn` version whose `ModelSha256` is not the shipped file's.
- Activation: the previous active version is deactivated and saved first, then the new one is activated with **one** audit entry (`ModelVersionActivated`, target `ModelVersion` = the new id, actor the Admin, `Details` `"v0 -> v1"`, `OccurredAt` = its `ActivatedAt`), in one transaction; only then the model is loaded. `ActivatedAt`/`ActivatedBy` stay on a deactivated version. The active version's `Settings` replace appsettings: `MinConfidence` → `IActiveModels.CategoryMinConfidence`, `Threshold` → `IActiveModels.SpamThreshold`.
- When the load fails (an artifact that is not an ML.NET model), the previous version is made active again in the database with a **second** entry (`"v1 -> v0 (restored: v1 could not be loaded)"`, target the previous id), the registry keeps the previous model, and the exception gives 500. A failed 400/404/409 changes nothing and writes no entry.
- `ModelArtifacts.Content` must have the SHA-256 of its version (`ModelArtifact.Create` checks it). A loadable artifact is the bytes of the shipped file; a corrupt one is any other bytes, with the version's `ModelSha256` computed from those bytes, so the load (not the SHA check) fails.
- Migration: `TrainingExamples.Price` (`numeric`, null) filled from the listing's current price (null when the listing no longer exists); tables `ModelVersions`, `RetrainingRuns`, `ModelArtifacts` (FK to `ModelVersions`, cascade); unique `IX_ModelVersions_Model_Version`; partial unique `IX_ModelVersions_Model_Active` on `Model` `WHERE "IsActive"`; `IX_RetrainingRuns_RequestedAt` (descending); `IX_RetrainingRuns_OneOpen`, created by hand, unique on a constant `WHERE "Status" IN ('Queued', 'Running')`, so at most one open run (one `Queued` plus one `Running` is refused too).

Test host: never replace `IActiveModels`, `ActiveModelRegistry`, the `DbContext` or `IUnitOfWork`. "Loaded" is read from `Factory.Services.GetRequiredService<IActiveModels>()` (a singleton of the host), not with a second HTTP call. For the startup cases, change the database with raw SQL (quoted names) and start a copy `Factory.WithWebHostBuilder(_ => { })` on the same database: its startup runs at its `CreateClient()` (Arrange), and the Act is the one `GET .../versions` with that client and a `TestTokens.Create(AdminId, "Admin")` header. A stale v0 is `UPDATE "ModelVersions" SET "ModelSha256" = '<64 x a>'`.

Helper (new): `Infrastructure/TestModelVersions.cs`: the shipped bytes and SHA-256 of a model, corrupt bytes, `Accepted(model, version, content, settings)` and `Rejected(model, version)` through `ModelVersion.CreateTrained`, `ArtifactOf(version, content)`, a fixed `RunId`, `CreatedBy`, `CreatedAt` and `StaleSha`.

Files: `Admin/GetModelVersionsTests.cs`, `Admin/ActivateModelVersionTests.cs`, `Admin/ModelVersionStartupTests.cs` (each `: IntegrationTestBase`), `Persistence/AddModelVersionsMigrationTests.cs` (like `AddAuditLogMigrationTests`); change `Infrastructure/HealthTests.cs`.

Tests to add (status, body, then the database through `db.Set<ModelVersion>()` and `db.Set<AuditEntry>()`):
- `GetModelVersionsTests`: no token 401, a member 403; `[Theory]` unknown model (`Banana`, `1`, `Price`) → 404 `ModelVersion.UnknownModel`; `[Theory]` `Category`, `category`, `SPAM` after startup → only v0 with every field, `activeVersionId` = `loadedVersionId` = v0; an `Accepted`, a `Rejected` (with its gate reason) and a stale `BuiltIn` seeded → newest first, `available` `false, true, true, true`, every field of the accepted one (`metrics` read as JSON); a Spam version is not in the Category list. The database is unchanged and there is no audit entry.
- `ActivateModelVersionTests`: 401, 403; an `Accepted` Category version with the shipped bytes and `MinConfidence` 0.55 → 204, exactly one active version (the new one), v0 inactive with its old `ActivatedAt`, `ActivatedBy` the Admin, `ActivatedAt` between before and now, loaded = the new id, `CategoryMinConfidence` 0.55, Spam untouched, one entry `"v0 -> v1"`; the same for Spam with `Threshold` 0.35 → `SpamThreshold` 0.35; rollback (activate v1 in the Arrange and check its 204, then v0) → v0 active and loaded, two entries `"v0 -> v1"`, `"v1 -> v0"`; unknown id, unknown model, the other model's version → 404 `ModelVersion.NotFound`; `Rejected` → 400 `ModelVersion.Rejected`; stale `BuiltIn` → 400 `ModelVersion.Unavailable`; v0 → 409 `ModelVersion.AlreadyActive`; every failure: v0 still active in the database and loaded, the other version untouched, no entry. Corrupt artifact → 500 ProblemDetails `Server.Error`, v0 active again in the database and loaded, the corrupt version inactive, the two entries above in order.
- `ModelVersionStartupTests`: `DELETE FROM "ModelVersions"`, restart → v0 for both models with every field above; restart with nothing changed → still one version per model, same `ActivatedAt`; stale Category v0 (Spam unchanged), restart → new `BuiltIn` v1 active and loaded, v0 inactive and `available` false, Spam still only v0; stale v0 and an `Accepted` v1 made active with SQL (deactivate v0 first), restart → new `BuiltIn` v2 not active (`ActivatedAt` null), v1 still active and loaded from its artifact. No audit entry at startup.
- `HealthTests.Given_ModelsFolderDoesNotExist_When_CheckingMlModels_Then_ReturnsUnhealthyListingAllFiles`: the check now takes the registry: build a new `ActiveModelRegistry` (nothing loaded) with the `IServiceScopeFactory` of `Factory.Services`, the same `MlOptions`, `Options.Create(new CategorySuggestionOptions())`, `Options.Create(new SpamDetectionOptions())` and `NullLogger<ActiveModelRegistry>.Instance` → `Unhealthy`, the description contains `Missing ML models: price-regression.zip, similar-listings.zip, message-spam.zip` and `No active version loaded: Category, Spam`, and no longer names `category-classification.zip` or `spam-detection.zip`. Keep the name and the database check.
- `AddModelVersionsMigrationTests` (separate database, never the shared one): the columns of the three tables (type, length, nullability) and `TrainingExamples.Price`; the indexes (`pg_indexes.indexdef`: `UNIQUE`, `WHERE "IsActive"`, `DESC`, `'Queued'`/`'Running'`); examples inserted after `AddAuditLog` → after the migration `Price` is the listing's price, null for a missing listing; a second active Category version → `23505`, inactive ones and an active Spam one accepted; a second Category v1 → `23505`; `[Theory]` an open run (`Queued`/`Running`) then another open one → `23505`, `[Theory]` `Succeeded`/`Failed`/`Interrupted` next to an open one → accepted; deleting a version deletes its artifact, an artifact for an unknown version → `23503`; migrating down to `AddAuditLog` drops the three tables and `Price` and keeps the examples and listings.

Rules for this feature:
- Never compare a model's predictions or a score: the models can be retrained. Only the ids, the flags, the settings and the audit text.
- `ActivatedAt`, the startup v0's `ActivatedAt` and `OccurredAt` come from the API's clock: between the moment before the call (`ToMicroseconds()`) and now, or equal to each other; never an exact value.
- Read 400/404/409 bodies into `Error` and check `Code` and `Type`; 401, 403 and 500 are ProblemDetails, as in "Feature: Error handling (Anca)".
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

### Coverage of the startup errors and the registry (added in v74, SonarCloud on PR #181)

Facts (read `ModelVersionStartup`, `ActiveModelRegistry`, `ShippedModels`, `ModelVersionConfiguration`, `EfModelArtifactRepository` first):
- A startup failure of one model is caught per model and logged by category `CampusMarket.Api.Infrastructure.ML.Versions.ModelVersionStartup`: `Error` `"Could not register or load the active version of the {Model} model."` with the exception. The host still starts, `loadedVersionId` is null (a failed load changes nothing in the database) and the other model is loaded. The exception messages: `"The shipped model file {file} is missing."`, `"The shipped model file of {Model} is not the one of v{N} any more (SHA-256 differs)."`, `"v{N} of {Model} has no stored model."`, `"The stored model of v{N} of {Model} does not match its SHA-256."`, `"A rejected version has no model to load."`, and `ModelVersion.CreateBuiltIn`'s `"The version number must not be negative."`.
- A missing shipped file is a `Warning` `"The shipped {Model} model file {file} is missing."` (nothing registered); with no active version left it is an `Error` `"The {Model} model has no active version; its predictions will fail."` (no exception). `Ml:ModelsPath` = `no-such-models-folder` makes both files missing; the host still starts.
- With no version active but the shipped file known, startup activates that `BuiltIn` version again (`ActivatedBy` null, new `ActivatedAt`, no audit).
- The next version number is `max + 1` without an overflow check: a `Version` of `int.MaxValue` and a new shipped SHA make `CreateBuiltIn` fail.
- Nothing loaded: `CategoryMinConfidence` / `SpamThreshold` are the appsettings values, `GetTransformer` throws `InvalidOperationException` `"No version of the {Model} model is loaded."`, and a `BuiltIn` version is `available` false when its shipped file is missing.
- After an activation the old `GetReloadToken(model)` has `HasChanged` true, the new one false, and `GetTransformer` is the new `Get(model).Transformer`; the other model's token does not change.
- After loading, the registry makes one prediction: a Category model whose `PredictedLabel` is not a `Category` name or whose `Score` is empty, or a Spam model whose `Probability` is NaN, below 0 or above 1, is refused (500 and restore through the activation, like the corrupt artifact).
- A `Settings` column holding the JSON value `null` (`'null'::jsonb`) reads as `ModelSettings.None`.

Test host: capture the logs with the existing `CapturingLoggerProvider` (`builder.ConfigureLogging(l => l.AddProvider(logs))` in the `WithWebHostBuilder` copy). For the missing-folder cases also set `Ml:Category:MinConfidence` 0.65 and `Ml:Spam:Threshold` 0.45 (not the defaults), so the fallback is visible. Read the copy's registry with `api.Services.GetRequiredService<ActiveModelRegistry>()`. Make a version active with SQL in two statements (deactivate the model's versions first, then activate one): the partial unique index is checked row by row.

Helper (new): `Infrastructure/TestMlModels.cs`: real ML.NET models built without training (`MapValue` on the empty `Description` of the check input): `CategoryWithUnknownLabel()` (`"Banana"`), `CategoryWithEmptyScore()` (`"Textbook"`, empty `Score`) and `SpamWithProbability(p)`.

Tests to add:
- `ModelVersionStartupTests`: every version inactive → v0 of both models active again and loaded; shipped files missing (v0 active) → loaded null, `available` false, a `Warning` and an `Error` per model, fallback thresholds, `GetTransformer` throws, database unchanged; no versions and files missing → no version created, the two "no active version" errors; an inactive `BuiltIn` v1 with the shipped SHA and a stale active v0 → nothing added, Category not loaded (SHA differs), Spam loaded; an active `Rejected` version; an active `Accepted` version without an artifact; an active `Accepted` version whose `ModelSha256` was changed with SQL; a stale v0 with `Version` `int.MaxValue` → nothing added, not loaded. Each checks the one startup `Error` entry and its exception message, the database and that there is no audit entry.
- `ActivateModelVersionTests`: the reload token and the transformer after an activation; `[Theory]` over the five `TestMlModels` (Category unknown label, empty score; Spam NaN, -0.5, 1.5) → 500, v0 active again and loaded, the other model untouched, the two audit entries.
- `GetModelVersionsTests`: an Accepted version whose `Settings` is set to `'null'::jsonb` → `settings` is `ModelSettings.None` in the body and in the database.
- `Persistence/ModelVersionPersistenceTests.cs` (new, `: IntegrationTestBase`): `EfModelArtifactRepository.Add` + `SaveChangesAsync` → `GetContentAsync` gives the bytes (null for an unknown id); a `RetrainingRun` (queued, started with example counts, progress, failed) saved through `db.RetrainingRuns` → every field read back (`ExampleCounts` comes back in PostgreSQL's `jsonb` format: `{"category": {"Textbook": 3}}`). This class calls a repository and the `DbContext` directly, like `RepositoryTests`, because no endpoint uses `IModelArtifactRepository.Add` or `RetrainingRuns` yet (the retraining is a later task).

- `Admin/ModelVersionUndefinedModelTests.cs` (new, `: IntegrationTestBase`; the name contains `ModelVersion` so the targeted filter runs it): the `default` arms for an undefined `MlModel` in `ShippedModels.FileName` and in `ActiveModelRegistry.LoadAndCheck`. No request reaches them (`ModelVersion.CreateBuiltIn`/`CreateTrained` refuse an undefined model, the routes go through `MlModels.Parse`, startup only loops over `Enum.GetValues<MlModel>()`), so they are covered by a direct call with `(MlModel)99`:
    - `ShippedModels.PathOf(new MlOptions(), (MlModel)99)` → `ArgumentOutOfRangeException` with `ParamName` `model`, `ActualValue` `(MlModel)99` and a message starting with `Unknown model.`.
    - an `Accepted` Category version with the shipped bytes as its artifact, then `UPDATE "ModelVersions" SET "Model" = '99'` (EF Core reads the text `"99"` back as `(MlModel)99`; check that first), read with `AsNoTracking`, then `Factory.Services.GetRequiredService<ActiveModelRegistry>().LoadAsync(version, CancellationToken.None)` → the same `ArgumentOutOfRangeException` (the bytes load and match the SHA, so the switch is reached); the registry still has v0 of both models and the database still has 2 active versions.
    - This class is the only place where a test calls the registry's `LoadAsync` directly; use it only for these arms.

Check: `dotnet test tests/CampusMarket.IntegrationTests --collect:"XPlat Code Coverage" --settings coverlet.runsettings --filter "FullyQualifiedName~ModelVersion|FullyQualifiedName~HealthTests"` → `ModelVersionStartup.cs`, `ActiveModelRegistry.cs`, `ShippedModels.cs`, `EfModelArtifactRepository.cs` and `ModelVersionConfiguration.cs` at 100% for lines and branches, and `CampusMarketDbContext.cs` line 55 covered.

## Feature: Model retraining (Carina)

Production code (written by hand, read it before generating; commits cf2b55b and b7f46a8, plus the data check of Run 76 in `ModelRetrainer.DataProblemsOf` and `RetrainingRunner.RunAsync`): `Common/ML/IRetrainingExecutor.cs`, `Common/ML/RetrainingOptions.cs`, `Common/ML/RetrainingExecutorKind.cs`, `Common/ML/GitHubRetrainingOptions.cs`, `Domain/ModelVersions/` (`QualityGate`, `RetrainingEligibility`, `RetrainingExampleCounts`, `RetrainingRun.FailBeforeStart`/`IsQueuedLongerThan`/`IsRunningLongerThan`, `IRetrainingRunRepository`), `Domain/Common/UniqueConstraintException.cs`, `Features/Admin/Retraining/` (`StartRetraining`, `GetRetrainingRuns`, `GetRetrainingRun`, `RetrainingRunItem`, `RetrainingErrors`), `Infrastructure/ML/Retraining/` (`RetrainingServiceCollectionExtensions`, `RetrainingExecutorErrors`, `DisabledRetrainingExecutor`, `RetrainingQueue`, `InProcessRetrainingExecutor`, `GitHubActionsRetrainingExecutor`, `InProcessRetrainingService`, `RetrainingRunWatchdog`, `RetrainingRunner`, `ModelRetrainer`, `RetrainingMetrics`, `TrainingThread`), `Infrastructure/ML/Versions/ModelBytes.cs` (now used by `ActiveModelRegistry.ReadModelAsync`), `Infrastructure/Persistence/EfRetrainingRunRepository.cs`, `EfUnitOfWork.CommitAsync` (the unique-index translation), and the retrainer console `ml/CampusMarket.ML.Retrainer/` (`Program.cs`, `DatabaseUrl.cs`).

| Request | Who | Success | Failures |
|---|---|---|---|
| `POST /api/v1/admin/ml/retraining` (no body) | Admins only | 202 `StartRetrainingResponse` `{ runId }`, `Location` `/api/v1/admin/ml/retraining/runs/{runId}`; the run is saved `Queued` with one audit entry, then dispatched | 401 ProblemDetails `Auth.Unauthorized`; 403 ProblemDetails `Auth.Forbidden`; 503 `Retraining.Disabled`; 409 `Retraining.AlreadyRunning`; 400 `Retraining.NotEnoughExamples`; 503 `Retraining.DispatchFailed` (the run is then `Failed`) |
| `GET /api/v1/admin/ml/retraining/runs?page=&pageSize=` | Admins only | 200 `GetRetrainingRunsResponse` `{ items, totalCount, page, pageSize, totalPages }`, newest `requestedAt` first, then `id`; defaults 1 and 20; `versions` is null on every item | 400 `Retraining.InvalidPage` (`"Page must be at least 1."`), `Retraining.InvalidPageSize` (`"Page size must be between 1 and 100."`); 401; 403 |
| `GET /api/v1/admin/ml/retraining/runs/{runId}` | Admins only | 200 `RetrainingRunItem` `{ id, status, stage, progress, requestedBy, requestedAt, startedAt, finishedAt, error, exampleCounts, models, versions }`; `versions` (Category first) only for a `Succeeded` run, empty otherwise | 404 `Retraining.RunNotFound` (`"Retraining run '{id}' was not found."`); 401; 403 |

Facts:
- The test host runs in Development, so `appsettings.Development.json` gives **every** test host `Ml:Retraining:Enabled` true and `Executor` `InProcess`, with `DataPath` `ml-data` (the real 5000-row `listings.csv`, copied next to the test binaries). So every host runs `InProcessRetrainingService` and `RetrainingRunWatchdog`. Do not change the factory: the retraining tests start a copy with their own settings.
- Start, in this order (`StartRetrainingHandler`): `executor.Unavailable()` → 503 `Retraining.Disabled` (`"Retraining is switched off on this server (Ml:Retraining:Enabled)."`; InProcess without `listings.csv` **or** `external.csv` in `DataPath`: `"The training data (listings.csv and external.csv) is not on this server (Ml:Retraining:DataPath)."`; GitHubActions with a blank `Owner`, `Repo`, `Workflow`, `Ref` or `Token`: `"Retraining through GitHub Actions is not configured (Ml:Retraining:GitHub Owner, Repo, Workflow, Ref and Token)."`). An open run → 409 `"Retraining run '{id}' is still queued or running; wait for it to finish."`, except a `Queued` run older than `QueuedTimeoutMinutes` (15), which is failed first (`RetrainingRun.QueuedTooLongMessage`). 400 only when **no** model has enough feedback (`"No model has enough feedback to be retrained. "` + every problem, Category first). The partial unique index `IX_RetrainingRuns_OneOpen` catches a run saved after the check: 409 `"Another retraining run was started at the same moment; wait for it to finish."`, nothing saved. The audit entry: Admin, `ModelRetrainingStarted`, target `RetrainingRun` = the run id, details `"Category: 3 new of 3; Spam: 4 new of 4 (not spam 2, spam 2); executor InProcess"` (`", skipped"` after a model without enough feedback; `"Spam: 0 new of 0 ()"` when it has none).
- The data check (Run 76): before the run starts, the runner loads the training data (`ModelRetrainer.Load`) and, for each model with enough feedback, `ModelRetrainer.DataProblemsOf(model)`: Category needs `MinCategories` (2) categories in its train part (the train part of `listings.csv` plus its train feedback) and `MinRowsPerClass` (1) listing that is not spam in the validation part; Spam needs 1 `'spam'` and 1 `'not spam'` row in its train part and in the validation part. A model that fails is skipped like a model without enough feedback, with the reasons `"Category: {n} categories in the training data, at least 2 needed."`, `"Category: {n} listings that are not spam in the validation data, at least 1 needed."`, `"Spam: {n} '{spam|not spam}' rows in the {training|validation} data, at least 1 needed."`. Without it, a Category fit on a single category never returned (multiclass SDCA; ML.NET cannot cancel it). When no model is left the run is `Failed` with `"No model can be retrained any more: "` + every skip reason. Because the data is loaded while the run is still `Queued`, a missing `DataPath` now fails it before start (`StartedAt` null).
- The run (`RetrainingRunner`, the same class in the API and in the retrainer): `Queued` → `Running` (`StartedAt` = the moment the examples were read = the versions' `CreatedAt`, `ExampleCounts` saved), then the stages with their progress `Loading` 10, `TrainingCategory` 15, `EvaluatingCategory` 35, `TrainingSpam` 50, `EvaluatingSpam` 75, `Saving` 90, each logged as `"Retraining run {id}: {Stage} ({Progress}%)."` (category `CampusMarket.Api.Infrastructure.ML.Retraining.RetrainingRunner`); a skipped model has no stages and the log `"Retraining run {id}: {Model} skipped: {Reason}"`. At the end, in one commit: per trained model a new version (number = max + 1) `Accepted` with its artifact, or `Rejected` with its gate reasons and no artifact; one System audit entry per version (`ModelVersionAccepted`: `"{Model} v{n} accepted by the quality gate (run {runId}, requested by {adminId}). V.microAccuracy ..."`; `ModelVersionRejected`: `"{Model} v{n} rejected by the quality gate (run {runId}): {reasons}. V.auc ..."`); the run `Succeeded`, `Stage` `Saving`, `Progress` 100. **Nothing is activated.** `Metrics` is JSON `{ current: { versionId, version, evaluation }, candidate, feedback: { feedbackWeight, holdoutPercent } }`; each evaluation has `minConfidence` or `threshold` (the active version's own setting, or appsettings for a BuiltIn one), and `validation`, `external`, `feedbackHoldout`, `test` (`auc` left out when null).
- A failure of the run makes it `Failed` with the message (`FileNotFoundException`/`InvalidOperationException`: the message only; any other type: `"{Type}: {message}"`), through `FailBeforeStart` while it is still `Queued`; a stop of the host makes it `Interrupted` (`RetrainingRunner.InterruptedByStopMessage`). Messages: `"The {Model} model has no active version to compare with."`, the `ModelBytes` ones (`"The shipped model file {file} is missing."`, `"The shipped model file of {Model} is not the one of v{N} any more (SHA-256 differs)."`, `"v{N} of {Model} has no stored model."`, `"The stored model of v{N} of {Model} does not match its SHA-256."`, `"A rejected version has no model to load."`), `"The training data (listings.csv and external.csv) was not found in '{path}'."` (before start), `"No model can be retrained any more: "` + the skip reasons.
- An example is new when `UpdatedAt ?? CreatedAt` is after the newest `CreatedAt` of the model's trained versions. `TestModelVersions.Accepted(...)` has `CreatedAt` 2026-10-01 + `version` hours, so feedback seeded with the fixed `CreatedAt` is **not** new next to a seeded trained version: seed it with `DateTimeOffset.UtcNow` there.
- The holdout is chosen by `ModelRetrainer.IsHoldout(listingId, FeedbackHoldoutPercent)` (stable, public): pick the listing ids with it so the counts are known.
- Watchdog: one check at start, then every minute **of the `TimeProvider`**: a `Queued` run older than `QueuedTimeoutMinutes` → `Failed` (`QueuedTooLongMessage`); with `GitHubActions` also a `Running` run started more than `RunningTimeoutMinutes` (90) ago → `Failed` (`RunningTooLongMessage`); an in-process `Running` run is never failed by it. `InProcessRetrainingService.StartAsync` makes an open run `Interrupted` (`InProcessRetrainingService.RestartedMessage`, log `"Retraining run {id} was interrupted: ..."`); when that fails it logs `"Could not mark the open retraining run as interrupted at startup."` and the API still starts. When the runner cannot record the outcome, the service logs `"Retraining run {id} could not be recorded."` and goes on. The in-process queue has a capacity of 1: a second dispatch while one run waits → 503 `"The retraining queue is full."`.
- GitHubActions: `POST {ApiBaseUrl}/repos/{owner}/{repo}/actions/workflows/{workflow}/dispatches` (each part trimmed and escaped, a `/` added to the base URL when missing) with `{ "ref": ..., "inputs": { "run_id": "<run id>" } }`, `Authorization: Bearer <token>`, `Accept: application/vnd.github+json`, `X-GitHub-Api-Version: 2022-11-28`, `User-Agent: CampusMarket-Retraining/1.0`. A non-2xx answer → `"GitHub refused to start the retraining workflow (HTTP {status})."`; an `HttpRequestException` or `TaskCanceledException` → `"GitHub could not be reached to start the retraining workflow."`; the log has the status or the exception **type**, never the token or the exception message.
- `EfUnitOfWork.CommitAsync` throws `UniqueConstraintException` (`ConstraintName` `IX_RetrainingRuns_OneOpen`, inner the `DbUpdateException`) only for that index; any other unique violation, a foreign key violation or a concurrency conflict keeps EF Core's exception.
- Options, validated at start (`OptionsValidationException` with the message): `FeedbackWeight` 1–100, `FeedbackHoldoutPercent` 0–90, minimums not negative, both timeouts at least 1, `GitHub:ApiBaseUrl` absolute.
- The retrainer: `--run <id>` (exit 0 `Succeeded`, 1 `Failed`/`Interrupted`, 3 not `Queued` or unknown; it prints `"Run {id}: {Status}."` or `"Run {id}: not queued, nothing done."`), `--fail <id> [--reason <text>]` (exit 0, `"Run {id} marked Failed."` or `"Run {id} was not open; nothing to do."`, default reason `"The retraining workflow ended without finishing the run."`), wrong arguments → exit 2 and the usage on stderr, no database → exit 2 `"No database: set ConnectionStrings__CampusMarket or NEON_DATABASE_URL."`. It reads only the environment (and the `appsettings.json` of its folder, as Production); its host also logs to the console. `DatabaseUrl.ToConnectionString` turns `postgres://`/`postgresql://` URLs into key/value (port 5432 by default, `SslMode` `Require` unless a valid `sslmode` says otherwise, a valid `channel_binding` read, anything else ignored) and returns any other non-blank value trimmed.

Training data (new, in the test project, copied to the output): `Retraining/Data/Small` (716 rows of `listings.csv`: 2 per non-spam template, 3 per spam pattern; and the real `external.csv`), `Retraining/Data/FewSpamPatterns` (only 3 spam patterns, so `DatasetSplit` sends every spam row to train and the validation part has no spam), `Retraining/Data/SpamOnly` (only spam rows: no median price, no listing that is not spam in validation). Never train on the real `ml-data` in a test.

Test host: a copy `Factory.WithWebHostBuilder(...)` with `Ml:Retraining:DataPath` = the absolute path of a fixture, `MinNewExamples` 2, `MinSpamPerLabel` 1, `MinCategoryExamples` 2, and a quality gate whose outcome is known: every rule loose (drops 1, minimums 0, extra FP/FN 1000) except the one that must fail, `CategoryMinValidationMicroAccuracy` or `SpamMinValidationAuc` = `1.01` (one reason, `"V.auc 0.xxx < 1.010 (the minimum)"`). The default of the tests: Category accepted, Spam rejected. Never assert a metric value: only the reason's text around it, the ranges of the chosen thresholds (0.30–0.95 and 0.05–0.95) and the counts.

Helpers (new, one class per file, a comment on top):
- `Retraining/RetrainingTestBase.cs`: the copy (`RetrainingApi`), the settings (`UseRetraining`, `GateSettings`, `UseGate`, `UseGitHub`, `UseFakeGitHub`), `AdminClient`, `StartRunAsync` (checks the 202), `WaitForRunAsync` (polls `GET /runs/{id}` every 200 ms until the run is not `Queued`/`Running`, for at most `RunTimeout` = 5 minutes: a run takes 5–30 s locally, but the training thread has a below-normal priority and a busy CI runner can starve it; the timeout message gives the last status, stage and progress), `WaitForRunInDbAsync`, `ListingIn(holdout, ...)` and the two feedback sets (3 Category examples, one in the holdout and one without a description; 4 Spam examples, 2 "spam" with one in the holdout, 2 "not spam").
- `Infrastructure/ManualTimeProvider.cs`: a clock at the real time that moves only with `Advance`; its timers fire when `Advance` passes their due time (the watchdog's `PeriodicTimer`).
- `Infrastructure/BlockingModelVersionRepository.cs` + `RetrainingProbe`: `Block()` makes `GetActiveAsync` (only the runner calls it, right after the run became `Running`) wait until `Release()`/`Throw(ex)`; the host's stop cancels the wait. `ThrowFrom(n, ex)` makes the n-th `GetByModelAsync` from then on throw (calls 1–2 are the start handler's, 3 is the runner's while the run is `Queued`).
- `Infrastructure/FaultyRetrainingRunRepository.cs` + `RetrainingRunFaults`: `HideOpenRun` (the race), `FailGetOpen`, `FailGetById` (`InvalidOperationException("Database unreachable.")`), `GetOpenCalls`.
- `Infrastructure/FakeGitHubHandler.cs`: records the method, URI, headers and body; answers a status or throws.
- Register a replacement in `ConfigureTestServices` with `RemoveAll<T>()` and the same lifetime (the repositories are scoped; the probe, the faults and the clock are singletons). The fake GitHub: `services.AddHttpClient<IRetrainingExecutor, GitHubActionsRetrainingExecutor>().ConfigurePrimaryHttpMessageHandler(() => handler)`, with `Executor` `GitHubActions` and the base URL `http://github.test/api`. The token is a generated test string.
- The retrainer is referenced by the test project with `Aliases="retrainer"` (it has its own top-level `Program`): `extern alias retrainer;` and `using retrainer::CampusMarket.ML.Retrainer;`. Its entry point runs in the test process (`typeof(DatabaseUrl).Assembly.EntryPoint`, on `Task.Run`, bounded with `WaitAsync(RunTimeout)` so a stuck retrainer fails the test instead of hanging the run), so it is measured. The connection string of the test database comes from `SharedPostgres.ConnectionStringFor(db.Database.GetDbConnection().Database)` (the DbContext's own string has no password once opened).

Files (new): `Retraining/StartRetrainingTests.cs`, `Retraining/GetRetrainingRunsTests.cs`, `Retraining/GetRetrainingRunTests.cs`, `Retraining/GitHubActionsExecutorTests.cs`, `Retraining/RetrainingWatchdogTests.cs`, `Retraining/RetrainingRunnerTests.cs`, `Retraining/RetrainerConsoleTests.cs`, `Retraining/DatabaseUrlTests.cs`, `Retraining/RetrainingConfigurationTests.cs`, `Persistence/RetrainingUnitOfWorkTests.cs`, the helpers above and the three data folders; the `.csproj` gets the retrainer reference and `<None Include="Retraining\Data\**\*.csv" CopyToOutputDirectory="PreserveNewest" />`.

Tests to add (status, body, then the database through `db.RetrainingRuns`, `db.ModelVersions`, `db.ModelArtifacts`, `db.Set<AuditEntry>()`):
- `StartRetrainingTests`: 401, 403 (ProblemDetails, no run); both feedback sets (one example's `Price` set to `NULL` with SQL) → 202 with `Location`, polled until `Succeeded`: the stages from the log in order, `Models`, the `ExampleCounts` (Category 3/3, train 2, holdout 1; Spam 4/4, train 3, holdout 1; weight 5), Category v1 `Accepted` with every field, its artifact (SHA-256 of the content = `ModelSha256`) and the metrics JSON (current = v0, with the appsettings `MinConfidence`), Spam v1 `Rejected` with one reason and no artifact, v0 still active in the database and in `IActiveModels`, the three audit entries with actor, target and details; a second run after activating both v1 (gate passing for both, `FeedbackHoldoutPercent` 0 so both holdouts are empty) → v2 measured against v1 with v1's own thresholds, only the new examples counted; only Category feedback → Spam skipped (reason, no stages, no version), and the reverse (with a Spam holdout that has only a good listing: no AUC there); no feedback → 400 with the whole message, nothing saved; a run blocked in `GetActiveAsync` → 409 with its id; the race (`HideOpenRun` and a seeded open run) → 409 without an id, nothing saved, GitHub not called; a stale `Queued` run → failed with `FinishedAt` now, the new run `Queued`; `Enabled` false → 503.
- `GetRetrainingRunsTests`: 401, 403; five runs (one per status, two with the same `RequestedAt`) → the expected order (`OrderByDescending(RequestedAt).ThenBy(Id.ToString(), Ordinal)`), the defaults, every field of a `Running` item and of a run failed before start; `?page=2&pageSize=2` (`totalPages` 3); a page after the last; no runs with `pageSize=100`; `[Theory]` the four 400s.
- `GetRetrainingRunTests`: 401, 403, 404; a `Succeeded` run → `Models` (Spam skipped with its reason) and its two versions in model order (another run's version not shown); a `Queued` run (requested **now**, so the base Factory's watchdog leaves it alone) → no stage, counts, models or versions, even with a version of its id.
- `GitHubActionsExecutorTests`: the dispatch request (URL with the escaped repo, the four headers, the body with only `run_id`), the run `Queued`, the audit details `"...; executor GitHubActions"`, the log; `[Theory]` each of the five settings blank → 503, nothing saved, GitHub not called; HTTP 422 → 503 `DispatchFailed`, the run `Failed` with the message, the audit entry kept; `[Theory]` `HttpRequestException` and `TaskCanceledException` → 503 with the type in the log; the token in no log entry in all of them. Direct calls (no request reaches them: the handler stops at `Unavailable()`): `GitHubActionsRetrainingExecutor.DispatchAsync` with incomplete settings, `DisabledRetrainingExecutor.DispatchAsync`, and `Configure` with a base URL that already ends with `/`.
- `RetrainingWatchdogTests` (`ManualTimeProvider` in the copy): a run started through the API in GitHubActions mode, `Advance(16 min)` → `Failed`, `FinishedAt` = the clock; a seeded `Running` run, `Advance(91 min)` → `Failed`; an in-process run blocked while `Running`, `Advance(91 min)`, wait until `GetOpenCalls` grows → still `Running`; `[Theory]` a `Queued` and a `Running` run when an in-process copy starts → `Interrupted`; `FailGetOpen` at start → the error log, `/health` 200, the run still `Queued`; `FailGetById` → the two error logs, the run still `Queued`.
- `RetrainingRunnerTests` (in process; change the database with SQL **after** the copy started, otherwise `ModelVersionStartup` repairs it): no active Category version; a stale BuiltIn SHA; `Ml:ModelsPath` an empty folder; an active Accepted version without artifact; an artifact whose SHA was changed; an active Rejected version; an active Accepted version with `Version` `int.MaxValue` (built with `new TrainedModel(...)`: `TestModelVersions` would overflow its `CreatedAt`) → `"The version number must not be negative."`, nothing saved; an active Category model with an empty `Score` (`TestMlModels.CategoryWithEmptyScore`) and no holdout → `Succeeded`, the active model's coverage 0, an empty holdout; `FewSpamPatterns` with Spam feedback only → Spam skipped (`"Spam: 0 'spam' rows in the validation data, at least 1 needed."`), the run `Failed` with both skip reasons, no version; `SpamOnly` with both feedback sets (the only "Notes" example in the holdout, one price `NULL`) → both models skipped with their data reasons (`"Category: 1 categories ..."`, `"Category: 0 listings that are not spam ..."`, `"Spam: 0 'not spam' rows in the validation data ..."`), `Failed` within the polling limit, no `TrainingCategory` stage, no version; `ThrowFrom(3, new OperationCanceledException(...))` → failed before start with `"OperationCanceledException: ..."`; a failure while `Running` → `Failed`; the run closed or deleted with SQL before the failure → left as it is, nothing recreated; the copy disposed while blocked → `Interrupted`; the queue full (run 1 blocked, runs 1 and 2 closed with SQL) → 503 and the third run `Failed`, then run 2 is skipped (`"... was not started: it is Failed (expected Queued)."`).
- `RetrainerConsoleTests` (`[Collection]` with `DisableParallelization = true`: the environment and the console are process-wide; save and restore every variable. xUnit runs such a collection alone, after all the parallel classes, so its trainings never compete with the other retraining classes; a TRX log of the filter shows no overlap): `--run` on a `Queued` run → exit 0 and the same run state and versions (every field except the ids, the times and the model's SHA-256; plus the metrics JSON) as the in-process worker on a second `CampusMarketApiFactory` with the same feedback; `[Theory]` `--fail` without a reason and with a trailing `--reason` → the default reason; `--fail --reason` on a `Running` run; `[Theory]` `--fail` on a finished and on an unknown run → nothing to do; `[Theory]` `--run` on a `Running` and on an unknown run → exit 3; a stale `Queued` run → exit 1; no feedback → exit 1 with `"No model can be retrained any more: "` and the skip reasons; a `DataPath` that does not exist → exit 1, failed before start; `NEON_DATABASE_URL` (`postgresql://...?sslmode=disable`: the test container has no TLS) → works, the password not printed; no database → exit 2; `[Theory]` four wrong argument lists → exit 2 and the usage. Check the printed result with "contains the line" (the host's console logs come first).
- `DatabaseUrlTests` (no API, no database, like `SmtpEmailSenderTests`): blank → null; key/value → trimmed; a Neon URL with an escaped user, password and database, `sslmode` and `channel_binding`; `POSTGRES://` without port, password or query; `[Theory]` the query settings (valid and invalid `sslmode`/`channel_binding`, another key, an entry without `=`, an empty entry).
- `RetrainingConfigurationTests`: `[Theory]` the ten invalid settings → `CreateClient()` throws `OptionsValidationException` with the message; `[Theory]` a data folder without any CSV and one with only `listings.csv` → 503.
- `RetrainingUnitOfWorkTests`: a second open run committed through `IRetrainingRunRepository` + `IUnitOfWork` → `UniqueConstraintException` (name, message, inner `DbUpdateException` with `23505`); a duplicate v0 (`IX_ModelVersions_Model_Version`) → the `DbUpdateException` is kept; an artifact without its version (`23503`) → kept; a concurrent edit of a listing → `DbUpdateConcurrencyException` kept.

Rules for this feature:
- This section is an exception to the general rules, like "Feature: Whole project coverage (Anca)": `RetrainingUnitOfWorkTests` and the direct executor tests have no HTTP call; `RetrainerConsoleTests` runs the retrainer's entry point and sets environment variables (only in its non-parallel collection); the polling helpers use `Task.Delay` (never as an assertion). Never do these anywhere else.
- Times written by the API: between the moment before the call (`ToMicroseconds()`) and now, or equal to another time of the same run (`StartedAt` = the versions' `CreatedAt`), or equal to `ManualTimeProvider.GetUtcNow().ToMicroseconds()`.
- Never replace the `DbContext`, `IUnitOfWork`, `RetrainingRunner` or `IActiveModels`; only the repositories (decorated, with the real EF one inside), `TimeProvider` and the GitHub `HttpClient` handler, in a copy. Never call GitHub or any network address.
- Then run the new classes with coverage as the CI does (`--collect:"XPlat Code Coverage" --settings coverlet.runsettings`), merged with the retraining unit tests (`--filter "FullyQualifiedName~Retraining|FullyQualifiedName~QualityGate|FullyQualifiedName~UniqueConstraint"` in `CampusMarket.UnitTests`): every new file of the feature at 100% lines and branches, and the changed lines of `ActiveModelRegistry.cs`, `EfUnitOfWork.cs`, `MlServiceCollectionExtensions.cs` and `CampusMarketSetup.cs` covered. Lines no input can reach (list them, never force them): in `RetrainingRunner` the failure branches of `Start`, `ReportProgress`, `Complete`, `ModelArtifact.Create` and of `FailIfOpenAsync` (each is called right after its state was checked), `history.Count == 0` (the model has an active version), `SkipReason ?? ""` and `Error ?? ""` (always set); `feedbackWeight < 1` in `ModelRetrainer.Load` (the options allow 1–100); the normal end of the `await foreach` in `InProcessRetrainingService` (the queue is never completed, the loop ends only by cancellation); the Ctrl+C and SIGTERM handlers of the retrainer's `Program.cs`.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Admin dashboard (Carina)

Production code (written by hand, read it before generating; commit 9557645): `Common/Admin/` (`IDashboardStatsReader`, `DashboardCounts` and its records), `Common/Observability/IRequestMetricsSummary.cs`, `Features/Admin/Dashboard/` (`DashboardErrors`, `GetDashboard/` endpoint, handler, query, response), `Features/Admin/AdminEndpoints.cs`, `Infrastructure/Observability/RequestMetricsSummary.cs`, `Infrastructure/Persistence/EfDashboardStatsReader.cs`, `Infrastructure/Persistence/CachedDashboardStatsReader.cs` and the registrations in `CampusMarketSetup` (`IRequestMetricsSummary` singleton; `EfDashboardStatsReader` and `IDashboardStatsReader` → `CachedDashboardStatsReader` scoped). No migration.

Endpoint: `GET /api/v1/admin/dashboard?period=`, `RequireAuthorization("Admin")`, read-only.

| Who / input | Answer |
|---|---|
| Admin, `period` `today`, `7d` or `30d`; missing or empty = `7d` | 200 `GetDashboardResponse` `{ period, from, to, generatedAt, listings { byStatus { draft, active, reserved, sold, hidden, expired }, new, promotedNow }, members { total, new, suspendedNow, admins }, reports { pendingListingReports, reportedListingsPending, pendingMemberReports, reportedMembersPending, newInPeriod }, messages { sent, suspicious, newConversations }, trade { sales, salesTotal, activeReservations, newReservations, pendingOffers, newOffers, acceptedOffers }, payments { pending, succeeded, failed, collected [{ currency, amountMinor }] }, reviews { count, averageRating }, ml { activeVersions [{ model, version, status, activatedAt }], lastRetraining { id, status, stage, progress, requestedAt, finishedAt } }, system { health, checks [{ name, status }], requestsSinceStart, errorsSinceStart, errorRate } }` |
| any other `period` (case-sensitive: `7D`, `TODAY`, `1d`, a space) | 400 `Dashboard.InvalidPeriod`, message ending `use one of: today, 7d, 30d.` |
| a member | 403 ProblemDetails `Auth.Forbidden` |
| no token | 401 ProblemDetails `Auth.Unauthorized` |

Facts:
- The window is in UTC: `from` is 00:00 UTC of today (`today`), of 6 days ago (`7d`) or of 29 days ago (`30d`); `to` is the handler's `TimeProvider.GetUtcNow()`. "New" numbers count rows with their date `>= from` (a row exactly at `from` counts, one microsecond before does not); "now" numbers compare with `to`.
- Listings: every status counted (Draft included); `new` by `CreatedAt`; `promotedNow` is `PromotedUntil > now` (a promotion ending exactly now is over). Members: `total` all rows, `new` by `CreatedAt`, `admins` by `Role`, `suspendedNow` = `SuspendedAt` set and (`SuspendedUntil` null or `now < SuspendedUntil`): permanent and running suspensions count, one that ended or ends exactly now does not.
- Reports: pending listing reports (automatic ones included) and the number of distinct listings they are about; the same for member reports with distinct reported members; `newInPeriod` = listing reports + member reports created in the period, resolved ones included.
- Messages: `sent` and `suspicious` (`IsSuspicious`) by `SentAt` in the period, whatever the conversation's age; `newConversations` by `CreatedAt`.
- Trade: `sales`/`salesTotal` from `SaleRecords` by `SoldAt`; `activeReservations` now (any age), `newReservations` by `CreatedAt` (any status); `pendingOffers` now, `newOffers` by `CreatedAt`, `acceptedOffers` = `Accepted` with `RespondedAt` in the period. Accepting an offer also creates a reservation (`Offer.Accept` → `Listing.Reserve`).
- Payments: `pending`/`succeeded`/`failed` count payments **created** in the period; `collected` sums `AmountMinor` of `Succeeded` payments **completed** in the period (also when created before it), per currency (stored lower case), in ordinal order; a currency with nothing collected is left out.
- Reviews: `count` and `averageRating` by `CreatedAt`, rounded to 2 decimals (5, 5, 4 → 4.67); `averageRating` null when there is none.
- Empty database: every number 0, `collected` empty, `averageRating` null, `lastRetraining` null; but `activeVersions` has v0 `BuiltIn` of `Category` and `Spam` (every host registers them at startup, see "Feature: Model versions (Carina)"). `Seed:AdminEmail` is empty in the tests, so there is no member.
- ML: one entry per model with an active version (in `MlModel` order: Category, Spam), read from the database; `lastRetraining` is the run with the newest `RequestedAt`.
- System: `CheckHealthAsync` of every registered check (`CampusMarketDbContext` and `ml-models`, both Healthy in the test host), ordered by name (ordinal: upper case first); `requestsSinceStart`/`errorsSinceStart` add up the host's `MetricsRegistry` (errors = 5xx; 4xx are not errors); the dashboard call itself is recorded after its answer, so it is not in its own numbers; `errorRate` = errors / requests rounded to 4 decimals, 0 without requests.
- Cache: `CachedDashboardStatsReader` keeps the `DashboardCounts` of a period in `IMemoryCache` under `admin:dashboard:{period}` for 30 s (`CacheDuration`; the entry is expired at exactly 30 s); `generatedAt` is the `now` of the call that counted them. ML, health and request totals are read on every call. A `null` entry counts as missing.

Test host: `Admin/DashboardTestBase.cs : IntegrationTestBase` with `DashboardApi(configure)`: a copy `Factory.WithWebHostBuilder(...)` on the same database whose `TimeProvider` is replaced by a `ManualTimeProvider` started at a fixed `Now` (Monday 2026-11-30 15:30 UTC) and whose `MemoryCacheOptions.Clock` is the same clock (`TimeProviderCacheClock`), so the windows are exact and the cache expires only with `Clock.Advance`. The JWTs keep working (they are checked against the real time). `AdminClient(api)` adds an Admin token; `ReadDashboardAsync` checks the 200 and reads the body. The 401/403/400 tests use the base `Client`.

Helpers (new or changed): `Infrastructure/ManualTimeProvider.cs` gets an optional start moment (default: the real time, as before); `Infrastructure/TimeProviderCacheClock.cs` (new): the `ISystemClock` of the cache, read from a `TimeProvider`.

Files (new): `Admin/DashboardTestBase.cs`, `Admin/GetDashboardTests.cs`, `Admin/DashboardStatsTests.cs`, `Admin/DashboardCacheTests.cs`.

Tests to add (status, body, then the database: the call wrote nothing):
- `GetDashboardTests`: no token 401, a member 403 (ProblemDetails, `instance` = the URL); `[Theory]` invalid periods → 400; empty database → every field above for `7d` (`from` 2026-11-24, `to` = `generatedAt` = `Now`); `?period=` empty → `7d`; `[Theory]` `today`/`7d`/`30d` → `from` 2026-11-30, 2026-11-24, 2026-11-01; Category v1 activated through the activate endpoint and two finished retraining runs → `activeVersions` with `activatedAt` read from the database, `lastRetraining` the newer run (`Failed`, stage `TrainingCategory`, progress 15); a copy with `ThrowingUnitOfWork`: a 200, a 401 and a publish answering 500 → 3 requests, 1 error, `errorRate` 0.3333; a copy with `Ml:ModelsPath` = `no-such-models-folder` → `Unhealthy`, `ml-models` Unhealthy; a copy with an extra `Degraded` check named `AA-degraded` → overall `Degraded`, the checks in ordinal order.
- `DashboardStatsTests` (7d unless said): listings in every status (Reserved and Sold through `Reserve`/`ConfirmSale`, Hidden, Expired through `Publish` + `Expire`), promoted until now + 1 day, until exactly now and until yesterday; `[Theory]` per period a listing and a member one microsecond before `from`, at `from` and at `Now` → 2 new of each; members with an Admin (`Member.Register(..., MemberRole.Admin)`), a permanent, a running, an ended and an ending-now suspension; pending and resolved listing and member reports (two pending about the same listing/member, an automatic one); two conversations (one started before the period) with messages on both sides of `from`, two suspicious (`RecordSpamCheck`); a conversation with only old messages → 0 (the table is not empty); sales, reservations (active old/new, cancelled new, completed old) and offers (pending old/new, rejected new, accepted at `from`, accepted before) → the whole `trade`; nine payments (pending, succeeded and failed, created and completed on both sides of `from`, currencies `ron` (one sent as `RON`), `usd`, `eur`, and `gbp` only failed) → counts and `collected` `eur`, `ron`, `usd`; reviews 5, 5, 4 in the period and 1 before → 3 and 4.67.
- `DashboardCacheTests`: a second call 29 s later after a new listing, an activated Category v1 (two `ExecuteUpdateAsync`: deactivate first, because of the partial unique index) and an extra health check switched to Unhealthy → same numbers and `generatedAt`, new `to`, the new active version, `Unhealthy`, one more request; 30 s later → counted again (`generatedAt` = the new now); `7d` cached, a new listing, `today` 10 s later → counted with the new listing, then `7d` without a period → still the cached entry; a `null` entry set with `IMemoryCache.Set<DashboardCounts?>` → counted and the entry replaced.
- Seeding rules: members referenced by a foreign key are seeded first (listing reports → reporter; member reports → both members; conversations, offers and reviews → seller and buyer), and those listings are created with the seeded seller's `Id`; never set an entity's `Id` by reflection. Times on the edge are `From` and `From.AddTicks(-10)` (one microsecond, the PostgreSQL precision).

Rules for this feature:
- Only `TimeProvider` and `MemoryCacheOptions.Clock` (and, in the tests that need them, `IUnitOfWork` → `ThrowingUnitOfWork` or one extra health check) are replaced, in a copy; never `IDashboardStatsReader`, `EfDashboardStatsReader`, the `DbContext` or `IRequestMetricsSummary`. Never wait for the cache: move the clock.
- `IMemoryCache` is touched directly only to put the `null` entry (like `SuspensionEffectsTests`); never to remove an entry.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

Check: `dotnet test tests/CampusMarket.IntegrationTests --collect:"XPlat Code Coverage" --settings coverlet.runsettings --filter "FullyQualifiedName~CampusMarket.IntegrationTests.Admin.GetDashboardTests|FullyQualifiedName~CampusMarket.IntegrationTests.Admin.DashboardStatsTests|FullyQualifiedName~CampusMarket.IntegrationTests.Admin.DashboardCacheTests"` → `EfDashboardStatsReader.cs`, `CachedDashboardStatsReader.cs`, `GetDashboardEndpoint.cs`, `GetDashboardHandler.cs`, `RequestMetricsSummary.cs` and `DashboardErrors.cs` at 100% lines and branches; nothing in them is unreachable.

## Feature: Live review fixes (Diana)

- `POST /api/v1/listings/{id}/offers` no longer writes a message. A new conversation has **no** `Message` row. `MakeOfferTests` asserts `conversation.Messages.Should().BeEmpty()`; never assert on `Am făcut o ofertă de …` again.
- `GET /api/v1/members/me/conversations`: `lastMessage` and `lastMessageSenderId` are nullable.
  - `GetMyConversationsTests` seeds `Conversation.Open(member, listing, CreatedAt.AddMinutes(20))` for a fourth member.
  - Expect one item with `lastMessage` null, `lastMessageSenderId` null, `lastMessageIsSuspicious` false, `messageCount` 0, `unreadCount` 0 and `lastMessageAt` equal to the open time.
  - Check that the row still has no message and that the other messages are unchanged.
- The review after a sale reached through an offer (`OfferFlowTests`):
  - Setup: offer 90, the seller accepts, the seller confirms (204).
  - Act: the buyer calls `POST /listings/{id}/reviews` `{ rating: 5, comment }`.
  - Expect 201 and a `Review` row with the buyer as reviewer and the seller.
  - `GET /members/me/reservations` gives the item `Completed`, `agreedPrice` 90, `reviewed` true.
  - This is a flow test, like the other two in the class: several HTTP calls, with the setup calls asserted where they matter.
- No new endpoint and no model change (`dotnet ef migrations has-pending-model-changes` reports none).

## Feature: ML model catalog (Carina)

Production code (written by hand, read it before generating; commit 34181b2): `Common/ML/IMlModelCatalog.cs` (`IMlModelCatalog`, `MlModelStatus`, `MlModelMetric`, `MlModelKeys`), `Features/Admin/ModelCatalog/GetMlModels/` (endpoint, handler, query, response), `Infrastructure/ML/MlModelCatalog.cs`, `Infrastructure/ML/RegisteredOnnxModel.cs`, the registrations in `MlServiceCollectionExtensions` (`IMlModelCatalog` singleton; the `PhotoCategory` marker in `AddPhotoCategory`) and `SearchServiceCollectionExtensions` (the `SemanticSearch` marker), and the csproj, which now copies every `ml/models/*.json` to `ml-models/`. No database, no migration.

| Request | Who | Success | Failures |
|---|---|---|---|
| `GET /api/v1/admin/ml/models` | Admins only | 200 `GetMlModelsResponse` `{ items }`; item `MlModelItem` `{ key, file, loaded, retrainable, algorithm, trainedAt, metrics [{ name, value }] }` | 401 ProblemDetails `Auth.Unauthorized`; 403 ProblemDetails `Auth.Forbidden` |

Facts:
- Always seven items, in this order, with these `file` values: `Category` `category-classification.zip`, `Spam` `spam-detection.zip`, `MessageSpam` `message-spam.zip`, `PriceRegression` `price-regression.zip`, `SimilarListings` `similar-listings.zip`, `PhotoCategory` `photo-category/vision_model_int8.onnx`, `SemanticSearch` `semantic-search/model_q4.onnx`. `retrainable` is true only for `Category` and `Spam`. The handler never fails.
- `loaded`: `Category`/`Spam` = `IActiveModels.ActiveVersionId(model)` is not null (the registry, **not** the file: a Category v1 loaded from its artifact is loaded with no `.zip` in the folder; a Spam v1 without artifact is not loaded with the `.zip` there); the other three `.zip` models = the file exists in `Ml:ModelsPath`; `PhotoCategory`/`SemanticSearch` = a `RegisteredOnnxModel` marker with that key is registered. A marker is added only when the **real** `ClipPhotoCategorySuggester` / `GemmaTextEmbedder` was registered (`Enabled` true and their files exist); never for `NoPhotoCategorySuggester`, no embedder, or a fake registered in `ConfigureTestServices`. The catalog never resolves the ONNX services.
- Metadata (`<model>.json` in `Ml:ModelsPath`, only for the five `.zip` models; the ONNX models always have `algorithm` null, `trainedAt` null, `metrics` empty): `algorithm` = the string `algorithm`; `trainedAt` = the string `trainedAt` parsed with the invariant culture, a date without offset read as UTC; `metrics` = only these names from the object `testMetrics`, in this order, each only when it is a finite JSON number: Category `macroF1`, `macroAccuracy`, `accuracyAtMinConfidence`; Spam and MessageSpam `f1AtThreshold`, `auc`, `precision`; PriceRegression `mae`, `mape`, `r2`; SimilarListings `precisionAt5`, `randomPrecisionAt5`. Other metrics in the file are ignored.
- A missing `.json` gives null/null/empty and **no** log. A file that is not JSON (`JsonException`) or cannot be opened (`IOException`, `UnauthorizedAccessException`) gives the same and one `Warning` of category `CampusMarket.Api.Infrastructure.ML.MlModelCatalog`: `"The ML metadata file {file name} could not be read; its model is shown without metadata."` with the exception. A JSON value that is not an object, or a field of the wrong type (a number for `algorithm`, `"last week"` for `trainedAt`, an array for `testMetrics`, `null`, `"1.0"` or `1e400` for a metric), is simply left out, without a log.
- The real `.json` files are next to the test binaries (`ml-models/`), copied there through the API project reference.

Test host: the 401/403/200 tests use the base `Client` and the real `ml-models` folder (CLIP and Gemma are off in `CampusMarketApiFactory`, so both ONNX models are not loaded and there is no marker). Every other case is a copy `Factory.WithWebHostBuilder(...)` with `Ml:ModelsPath` = an absolute temp folder of the test (deleted in `Dispose`), into which the test copies the shipped `.zip` files it needs (keep `category-classification.zip` and `spam-detection.zip` unless the case is about the registry) and writes its own `.json` files; logs through `CapturingLoggerProvider`; the Admin client through `TestHelpers.LoggedInClient(api, AdminId, "Admin")` (the helper now takes an optional role). An unopenable file is the `.json` held open by the test with `FileShare.None` during the Act (an `IOException` on Windows and on Linux). The real ONNX registration: `Ml:PhotoCategory:Enabled` and `SemanticSearch:Enabled` true, their `ModelPath` = temp folders with **empty** placeholder files (`ClipPhotoCategorySuggester.ModelFile`, `GemmaTextEmbedder.Files`), `photo-category-prompts.json` copied into the models folder, and `ListingIndexService` removed from the hosted services (it would build the embedder at start and fail on the placeholders, like in `GetListingDuplicatesTests`). Never put a real ONNX model in a test and never resolve `IPhotoCategorySuggester` / `ITextEmbedder` there.

Files (new): `Admin/GetMlModelsTests.cs`, `Admin/MlModelCatalogTests.cs` (both `: IntegrationTestBase`); `Infrastructure/TestHelpers.cs` gets the optional `role` of `LoggedInClient`.

Tests to add (status, body, then the database: still the two v0 versions and no audit entry; the endpoint writes nothing):
- `GetMlModelsTests`: no token 401, a Student 403 (ProblemDetails, `instance` = the URL); an Admin → 200 with the seven keys and files in order, `retrainable` `true, true, false, false, false, false, false`, `loaded` `true, true, true, true, true, false, false`, the metadata of the five `.zip` models equal to what the real `.json` next to the test binaries says (read the file in the test, never write the numbers: the models can be retrained), the ONNX models without metadata, no `RegisteredOnnxModel` in `Factory.Services`.
- `MlModelCatalogTests`: only the two versioned `.zip` and no `.json` → every metadata empty, `loaded` `true, true, false, false, false, false, false`, no warning; not JSON (Category), a JSON array (Spam), a locked file (MessageSpam) → metadata empty, models still loaded, exactly two warnings in order (Category `JsonException`, MessageSpam `IOException`); fields missing or of the wrong type in each file (a date without offset → UTC, a date with `+02:00` → the same instant, the metrics in another order with one more → the fixed order, a metric that is a string, `null` or `1e400` left out) → only the valid fields, no warning; an active Category v1 with its artifact and no Category `.zip`, an active Spam v1 without artifact and the Spam `.zip` there (activate with SQL in two statements, before the copy starts) → Category loaded, Spam not, equal to the copy's `IActiveModels`; the fakes (`FakePhotoCategorySuggester` after `RemoveAll`, `FakeTextEmbedder`) → both ONNX models not loaded, no marker; the real registration with placeholders → both loaded, their file, not retrainable, no metadata, the two markers, and the request still 200 (the services were not built).

Rules for this feature:
- Never compare with a hard-coded metric or date of the real files; read the real `.json` in the test.
- Never change `ml/models/` or the real `ml-models` folder of the test output; write only into the test's temp folder.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

Check: `dotnet test tests/CampusMarket.IntegrationTests --collect:"XPlat Code Coverage" --settings coverlet.runsettings --filter "FullyQualifiedName~CampusMarket.IntegrationTests.Admin.GetMlModelsTests|FullyQualifiedName~CampusMarket.IntegrationTests.Admin.MlModelCatalogTests"` → `MlModelCatalog.cs`, `RegisteredOnnxModel.cs`, `GetMlModelsEndpoint.cs`, `GetMlModelsHandler.cs`, `GetMlModelsResponse.cs` and `IMlModelCatalog.cs` at 100% for lines and branches; nothing in them is unreachable. (`ReadMetadataAsync` returns once, after its `try`/`catch`: a `return` inside the `await using` block left the closing `}` of the `try` as a line no input reaches.)

## Feature: OWASP data exposure fixes (Carina)

Production code (written by hand, read it before generating; commit 8300322): `Domain/Listings/Listing.cs` (`IsVisibleTo`), `Features/Members/GetMemberById/` (endpoint, handler, query, response), `Features/Members/GetMembers/GetMembersEndpoint.cs`, `Features/Listings/GetSimilarListings/` (endpoint, handler, query). The other single-listing reads (`GetListingById`, `GetListingPhotos`, `GetListingOgImage`, `GetListingShare` and the `/og` page) already called `IsVisibleTo`, so they follow the new rule without a change. No migration.

This feature changes facts of earlier sections:
- `GET /api/v1/members/{id}`: the `email` is returned only to the member themself (the token's member id) and to an Admin. For another member and for an anonymous caller the property is **absent** from the JSON (`JsonIgnore` `WhenWritingNull`; `GetMemberByIdResponse.Email` is `string?`), not an empty string. Still public: no token → 200 without the email.
- `GET /api/v1/members`: `RequireAuthorization("Admin")`. No token → 401 ProblemDetails `Auth.Unauthorized`; a member → 403 ProblemDetails `Auth.Forbidden`; an Admin → 200 as before. The "`GetMembers` has no failure path" note of section 5 no longer applies.
- `Listing.IsVisibleTo`: a `Hidden` listing is private like a `Draft`: its seller and an Admin get 200, another member and an anonymous caller get 404 `Listing.NotFound` (our `Error`, the same as an unknown id, never 401/403) on `GET /api/v1/listings/{id}`, `/photos`, `/og-image`, `/share`, `/og` and `/similar`.
- `GET /api/v1/listings/{id}/similar` now checks the visibility of the **target**: a `Draft` (or `Hidden`) target gives 404 to others and 200 to its seller and an Admin. "The target can have any status" of "Feature: Similar listings (Anca)" holds only for its seller and an Admin.

Changes to existing tests (keep their names and their database checks):
- `Members/GetMemberByIdTests.cs`: the 200 test logs in as the member themself (`AuthenticateAs(member.Id)`), so the body still equals the seeded member with the email.
- `Members/GetMembersTests.cs`: the two 200 tests log in as `AdminId` with `"Admin"`.
- `Listings/GetSimilarListingsTests.cs`: the draft-target test logs in as `SellerId`.

Tests to add (status, body, then the database):
- `Members/GetMemberByIdTests.cs`: an Admin → 200 with the email; another member (`OtherStudentId`) and an anonymous caller → 200, the raw body (`ReadAsStringAsync`) does not contain the email, `JsonDocument` has no `email` property, and the body read into `GetMemberByIdResponse` has `Email` null and the other fields of the member. The member is unchanged in the database.
- `Members/GetMembersTests.cs`: no token → 401 and a student → 403, ProblemDetails (media type `application/problem+json`, `Status`, `Code`, `Instance` `/api/v1/members`, `TraceId`); the raw body has no member email; the seeded member is unchanged.
- `Listings/GetSimilarListingsTests.cs`: the draft target asked anonymously and by `OtherStudentId` → 404 `Listing.NotFound`; the draft still `Draft` with the same `Version`, still 7 listings.
- `Listings/HiddenListingVisibilityTests.cs` (new, class `HiddenListingVisibilityTests : IntegrationTestBase`): a seeded seller (`Member.Create`), a listing of `seller.Id` published (`Publish(...)`) with one generated SVG photo (`Photo.CreateGenerated(listing, 0, "<svg/>"u8.ToArray(), PhotoFormat.Svg, CreatedAt)`, so `/og-image` answers a branded JPEG without a file on disk), then `Hide()`, all in one `SeedAsync`. One `[Theory]` per caller with `[MemberData]` over the six routes (`""`, `/photos`, `/og-image`, `/share`, `/og`, `/similar`): another member and anonymous → 404 `Listing.NotFound`; the seller and an Admin → 200 with a non-empty body. Plus one `[Fact]`: the seller's `GET /api/v1/listings/{id}` reads into `GetListingByIdResponse` with status `Hidden`. Every test checks that the listing is still `Hidden` with the same `Version` and still has its one photo.

Rules for this feature:
- A 404 for a private listing is checked like an unknown id: our `Error` with `Code` `Listing.NotFound` and `Type` `NotFound`, never a 401 or a 403.
- "The email is not returned" is checked on the raw JSON (the property is absent and the address appears nowhere), not only on the deserialized `null`.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Profile picture (Diana)

Production code: `PUT` / `DELETE /api/v1/members/me/avatar` (signed in; multipart field `file`) and the public `GET /api/v1/members/{id}/avatar/{avatarId}` and `/thumbnail`. New column `Members.AvatarId` (migration `AddMemberAvatar`). The files are under `<PhotosPath>/<memberId>/`.

Tests (`Members/AvatarTests.cs`, real images from `TestImages`):
- Upload of a JPEG with EXIF → 200, `AvatarId` saved, both URLs public WebP without EXIF, the public profile has the `avatarUrl`.
- Replace then remove: each old URL → 404, remove → 204, column null, no file left.
- GIF → 400 `Photo.InvalidFormat`, nothing saved; no token → 401 on upload and remove.

## Feature: Member search (Anca)

Production code (written by hand, read it before generating): `Features/Members/GetMembers/` (endpoint, handler, query, request, response), `Domain/Members/MemberSearchFilter.cs`, `Domain/Members/MemberSort.cs`, `Infrastructure/Persistence/EfMemberRepository.cs` (`SearchAsync`: `ILIKE` with `%` `_` `\` escaped, `COUNT`, `ORDER BY`, `OFFSET`/`LIMIT` in PostgreSQL). No migration.

This feature changes facts of earlier sections:
- `GET /api/v1/members?q=&page=&pageSize=&sort=` is no longer Admin only: any logged-in member gets 200 (`RequireAuthorization()`). No token → 401 ProblemDetails `Auth.Unauthorized`. The 403 for a student of "Feature: OWASP data exposure fixes (Carina)" no longer applies.
- The body is `{ items, count, totalCount, page, pageSize, totalPages }`; each item `{ id, name, email, avatarUrl, memberSince }`. `email` is there **only for an Admin**; for a member the property is absent from the JSON (`JsonIgnore` `WhenWritingNull`).
- It can return 400 (our `Error`, not ProblemDetails): `Members.InvalidPage` (page < 1), `Members.InvalidPageSize` (outside 1..100), `Members.QueryTooLong` (`q` longer than 100 characters after trim), `Members.InvalidSort` (not `name`, `name_desc`, `newest`, `oldest`).

What the search does:
- A member: `q` matches part of the **name only**, case-insensitive; the suspended members and the members the caller blocked are left out (a member who blocked the caller is not). An Admin: `q` matches the name **or** the email, and the suspended and blocked members are there.
- No `q` (or only spaces) → every member (with the same exclusions). `%` and `_` in `q` are plain characters.
- Sort: `name` (default) and `name_desc` by name, then id; `newest` / `oldest` by `CreatedAt`, then id.

Changes to existing tests (`Members/GetMembersTests.cs`, keep names and database checks where the behaviour is the same):
- The two 200 tests stay with the Admin token; they now also check `totalCount`, `page` 1, `pageSize` 20, `totalPages`.
- The student 403 test is replaced by a student 200 test (new name) whose raw body has no `email` property and no address.

Tests to add (in `Members/GetMembersTests.cs`, or a new `Members/MemberSearchTests.cs` if the file grows past ~400 lines; shared seed helpers once, rule "never copy helpers"):
- A student: `q=ANA` finds "Ana Popescu" and "Bogdan Ana", not "Ion Ionescu"; a part of an email (`q=ion@student`) finds nothing; a suspended member (`Suspend` through the domain, seeded) and a member the caller blocked (`MemberBlock` seeded) are not in the result, a member who blocked the caller is.
- An Admin: the part of an email finds its member; the suspended and the blocked members are in the result; every item has its email.
- `q` with `%` (`q=100%25`) and with `_` matches only the names that contain those characters literally.
- Each sort over 3 members with different names and `CreatedAt` → the exact order of ids; equal names ordered by id.
- Paging: 5 matching members, `pageSize=2` → `page=3` has 1 item, `totalCount` 5, `totalPages` 3; `page=4` → no items, same totals.
- 400 for `page=0`, `pageSize=0`, `pageSize=101`, `sort=abc`, a `q` of 101 characters (each with `Code` and `Type` `Validation`); a `q` of 100 characters with spaces around → 200.
- After every request the members in the database are unchanged (count and one seeded member).

Rules for this feature:
- Seed members with `Member.Create(name, email, createdAt)` and fixed dates; log in with `AuthenticateAs(id)` / `AuthenticateAs(id, "Admin")` with a seeded member id for the student cases (the blocks use that id).
- "No email" is checked on the raw JSON (the property is absent and the address appears nowhere), not only on a deserialized `null`.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Security headers and forwarded headers (Carina)

Production code (written by hand, read it before generating; commit 1587c5c, plus the change of Run 84): `Infrastructure/Security/SecurityHeadersMiddleware.cs`, the `ForwardedHeadersOptions` block in `CampusMarketSetup.AddCampusMarket`, and in `Program.cs` `app.UseForwardedHeaders()` (the first middleware) then `app.UseMiddleware<SecurityHeadersMiddleware>()`. No endpoint, no migration.

Facts:
- Every response (200, 404, the 500 written by `UseExceptionHandler`) gets `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: strict-origin-when-cross-origin` and a `Content-Security-Policy`. They are written in `Response.OnStarting`, so the exception handler cannot clear them.
- The CSP is `default-src 'none'; frame-ancestors 'none'` (`SecurityHeadersMiddleware.ApiContentSecurityPolicy`, `internal`: write it as a literal) when the path starts with the segment `/api`, `/health` or `/openapi`, case-insensitive (`/API/v1/...` and `/HEALTH` too; `/apiary` is not an API path). Every other path (the SPA pages such as `/profile`, `/scalar`) gets `object-src 'none'; base-uri 'self'; frame-ancestors 'none'`. The OG share page `/api/v1/listings/{id}/og` is under `/api`, so it gets the strict one and still answers 200 `text/html`.
- `Strict-Transport-Security: max-age=31536000` only when the environment is `Production`; the test host (Development) never sends it.
- An endpoint's own value wins: the middleware adds each header only when the response does not have it yet (`TryAdd`). `GET /api/v1/photos/{id}` keeps its own CSP `default-src 'none'` and still gets the other three headers from the middleware.
- Forwarded headers: `X-Forwarded-For` and `X-Forwarded-Proto`, `ForwardLimit` 1, so only the **last** entry of each is used (a client's own first entry is ignored), and only when the connection comes from loopback (the default) or a CIDR range of `ForwardedHeaders:KnownNetworks` (`ForwardedHeaders__KnownNetworks__0` on Render). From any other address both headers are ignored. A malformed range (`not-a-network`) throws `FormatException` when the host starts.
- The `login` rate limit is partitioned by `Connection.RemoteIpAddress`, so behind a trusted proxy each forwarded client IP has its own limit.

Test host:
- The connection address comes from `TestRemoteIpStartupFilter` (`X-Test-Remote-Ip`). What the app ended up with is read from `Infrastructure/ForwardedRequestProbe.cs` (new): an `IStartupFilter` registered as a singleton **instance** that, after the rest of the pipeline, records `Connection.RemoteIpAddress` and `Request.Scheme` of each request. Both filters run before `Program.cs`'s middleware, so the probe sees the values `UseForwardedHeaders` set. Register both in a `Factory.WithWebHostBuilder(...)` copy (`ConfigureTestServices`), with `UseSetting("ForwardedHeaders:KnownNetworks:0", ...)` when a test needs a range; dispose it with `await using`.
- Production for HSTS: a copy with `UseEnvironment("Production")` and a generated 40-character `Jwt:Key`, like `ProductionConfigurationTests`.
- The 500: a copy with `ThrowingUnitOfWork`, the seller publishes a seeded draft, as in "Feature: Error handling (Anca)".
- There is no `wwwroot` in the tests: a frontend path answers 404 through the SPA fallback (it still has the headers); `/scalar` answers 200.

Files (new): `Security/SecurityHeadersTests.cs`, `Security/ForwardedHeadersTests.cs` (both `: IntegrationTestBase`), `Infrastructure/ForwardedRequestProbe.cs`.

Tests to add (status, headers or body, then the database):
- `SecurityHeadersTests`: `GET /api/v1/categories` → 200, the four headers with their exact values (each `ContainSingle`), no `Strict-Transport-Security`; an unknown route → 404 ProblemDetails `Route.NotFound` with the four headers; the 500 → ProblemDetails `Server.Error` with the four headers, the listing still `Draft` with `Version` 1; `[Theory]` API paths (`/api/v1/categories`, `/health`, `/health/live`, `/openapi/v1.json`, `/API/v1/categories`, `/HEALTH`) → the strict CSP; `[Theory]` frontend paths (`/profile`, `/listings/123`, `/apiary`, `/scalar`) → the page CSP and the other three headers; the OG page of a published listing → 200 `text/html` with the strict CSP; a photo uploaded by the seller, then `GET /api/v1/photos/{id}` without a token → its own CSP `default-src 'none'` kept, the other three headers added; Production → `GET /health` 200 with HSTS `max-age=31536000` and the four headers. Every test checks that the database is unchanged (the 5 seeded categories, 0 listings, the one photo).
- `ForwardedHeadersTests`: from `127.0.0.1` with `X-Forwarded-For` and `X-Forwarded-Proto: https` → the probe has the forwarded IP and `https`; from `10.1.2.3` with `KnownNetworks` `10.0.0.0/8` → the same; `[Theory]` an untrusted connection (`198.51.100.20` with no range, `192.168.1.5` outside `10.0.0.0/8`) → the connection IP and `http`; `X-Forwarded-For: 6.6.6.6, 203.0.113.7` from loopback → `203.0.113.7`; five wrong-password logins from one forwarded IP, then the right password from another forwarded IP behind the same loopback proxy → 200; the sixth from the first IP → 429 ProblemDetails `Request.TooManyRequests` (the member count stays 1); `KnownNetworks` `not-a-network` → `CreateClient()` throws `FormatException`.

Rules for this feature:
- Read the headers from `response.Headers` with `GetValues(...).ContainSingle()`; never from `response.Content.Headers`.
- Never assert the IP or scheme through a log line; use the probe.
- Never change `Program.cs`, `CampusMarketApiFactory` or `IntegrationTestBase`.
- Then run the two classes with coverage as the CI does: `SecurityHeadersMiddleware.cs` and the `ForwardedHeadersOptions` lines of `CampusMarketSetup.cs` at 100% for lines and branches.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Saved searches (Anca)

Production code (written by hand, read it before generating): `Domain/SavedSearches/`, `Features/SavedSearches/` (endpoints under `/api/v1/members/me/saved-searches`, the `CheckSavedSearches` command run by the job), `Infrastructure/Persistence/EfSavedSearchRepository.cs`, `Configurations/SavedSearchConfiguration.cs` and `SavedSearchMatchConfiguration.cs`, migration `AddSavedSearches` (tables `SavedSearches`, `SavedSearchMatches`), `Infrastructure/Background/SavedSearchAlertService.cs` and `SavedSearchAlertOptions.cs` (`SavedSearchAlerts:Enabled`, default true; `SavedSearchAlerts:Interval`, default 5 minutes).

Test host: the job must not run in the other tests. Add **one line** to `CampusMarketApiFactory`, next to the other background services: `builder.UseSetting("SavedSearchAlerts:Enabled", "false");` (with a one-line comment). This is the only change allowed outside the new files. The tests of the job turn it on in a `Factory.WithWebHostBuilder(...)` copy, like `ListingExpiryServiceTests`.

The endpoints (all need a token: 401 ProblemDetails `Auth.Unauthorized` without one):
- `POST /api/v1/members/me/saved-searches` with `{ keyword, category, condition, minPrice, maxPrice }` → 201, `Location` ending with `/api/v1/members/me/saved-searches`, body `{ id, keyword, category, condition, minPrice, maxPrice, createdAt }` (keyword trimmed, enums as text). 400 with our `Error` (`Code`, `Type` `Validation`): `SavedSearch.NoCriteria`, `SavedSearch.KeywordTooLong` (101 characters after trim), `SavedSearch.InvalidPrice`, `SavedSearch.InvalidPriceRange`, `SavedSearch.LimitReached` (the member has 20). An unknown enum text (`"category": "Furniture"`) → 400 ProblemDetails `Request.Invalid`. The same criteria again (keyword in another case) → 409 `SavedSearch.AlreadyExists`.
- On create, the Active listings that already match (not the member's own, not a draft, not from a suspended or blocked seller) are written to `SavedSearchMatches`, without a notification.
- `GET /api/v1/members/me/saved-searches` → 200 `{ items, count }`, only the caller's searches, newest first.
- `DELETE /api/v1/members/me/saved-searches/{id}` → 204 and the search and its `SavedSearchMatches` rows are gone (cascade); someone else's or a missing id → 404 `SavedSearch.NotFound` (the other member's search is still in the database).
- Cascades: deleting a listing (`DELETE /api/v1/listings/{id}` by its seller) removes its `SavedSearchMatches` rows; the unique index on (search, listing) rejects a second row for the same pair (`DbUpdateException` when saved directly through the DbContext).

The check (`ICommandHandler<CheckSavedSearchesCommand, int>`, resolved from `Factory.Services.CreateScope()`): it finds the listings each search matches now and that are not in `SavedSearchMatches`, writes one match row each and one `Notification` per member and listing (`Type` `SavedSearchMatch`, `Message` `"New listing for your saved search: {title}"`, `ListingId`), and returns the number of notifications. With Push not configured (the test host) no push is sent and nothing fails.

Files (new): `SavedSearches/SavedSearchesTests.cs` (the endpoints), `SavedSearches/CheckSavedSearchesTests.cs` (the check against PostgreSQL), `Infrastructure/SavedSearchAlertServiceTests.cs` and `Infrastructure/FakeCheckSavedSearchesHandler.cs` (like `FakeExpireListingsHandler`).

Tests to add (status and body, then the database):
- `SavedSearchesTests`: each case of the endpoint list above, each 400 also checking that no `SavedSearches` row was written; the baseline rows on create (one matching listing of another member → 1 row; own, draft and non-matching listings → none); GET with two members' searches → only the caller's, newest first; DELETE → 204 plus search and match rows gone; DELETE of another member's → 404 and the row still there; DELETE twice → 404; the listing-delete cascade.
- `CheckSavedSearchesTests`: a listing published after the search was saved (title `"Calculator CĂSIO"`, keyword `"casio"`) → returns 1, one notification row with type, message and listing id, one new match row; a second run → returns 0, no new rows; a listing that matched when the search was saved → no notification; a listing found by two searches of the same member → 2 match rows, 1 notification; the searches of a suspended member → nothing written; a listing of a seller the member blocked → nothing for that member; two members with the same search → one notification each.
- `SavedSearchAlertServiceTests` (copy the shape of `ListingExpiryServiceTests`, never its helpers by copy-paste if a shared one fits): with `SavedSearchAlerts:Enabled` true and a short `Interval`, the fake handler is called at start and again on the next tick; a failure result is logged as an error and the service keeps running; an exception is logged and the service keeps running; with `Enabled` false the service is not registered.
- `RepositoryTests` or a new class: `GetMatchedListingIdsAsync` for two searches returns each one's listing ids and leaves out a search without matches; `GetForMemberAsync` with another member's id → null.

Rules for this feature:
- Seed through the domain (`Member.Create`, `Listing.Create` then `Publish`, `SavedSearch.Create`, `MemberBlock.Create`, `Member.Suspend`), with fixed dates.
- Never change `src/`, `Program.cs` or `IntegrationTestBase`; the factory gets only the one line above.
- Then run the new classes with coverage as the CI does: `EfSavedSearchRepository.cs`, the two configurations, `SavedSearchAlertService.cs`, `SavedSearchAlertOptions.cs`, the four endpoints and `SavedSearchesEndpoints.cs` at 100% for lines and branches.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Code review part 2 (Carina)

Production code (a refactor, no new behaviour; commit 5736a0f, read it with `git show` before generating): Infrastructure no longer depends on Features. The background services of the slices moved into their slice: `ListingExpiryService` and `ListingExpiryOptions` to `Features/Listings/ExpireListings/`, `ReservationExpiryService` and `ReservationExpiryOptions` to `Features/Listings/ExpireReservations/`, `TranslationService` and `TranslationBackfillService` to `Features/Listings/GetListingTranslation/`, `ImageGenerationService` to `Features/Photos/GenerateListingImage/`; the shared loop `PeriodicExpiryService` to `Common/Background/`. `ListingIndexService` stays in `Infrastructure/Background/` and clears the search cache through the new `Common/Listings/IListingsCache` (`ListingsCache` is now a class registered as a singleton; its static `ClearAsync(IOutputCacheStore, ...)` and `Tag` are unchanged). `ITranslator.IsAvailable` (default `true`, `false` only for `UnavailableTranslator`) replaces the `is UnavailableTranslator` check of the backfill. No endpoint, no migration, no change of behaviour.

What changes for the integration tests: a logger's category is the full name of its class, so the log categories of the moved services changed (`CampusMarket.Api.Infrastructure.Background.<Service>` → `CampusMarket.Api.Features.<Slice>.<Service>`). The tests that filter the captured logs by the old text found nothing and waited until their timeout.

Changes to existing tests (the only ones allowed; keep every test, its name and its other assertions):
- `Infrastructure/ListingExpiryServiceTests.cs`, `Infrastructure/ReservationExpiryServiceTests.cs`, `Listings/ListingTranslationBackgroundTests.cs` (`ServiceCategory` and `BackfillCategory`), `Photos/AiIllustrationTests.cs`, `Photos/GeneratedImagesTests.cs`: the category is `private static readonly string ServiceCategory = typeof(<Service>).FullName!;` (with the `using` of the service's new namespace) instead of a `const` string, so a later move of the class changes the category with it. `SearchByMeaningTests` keeps its `const` for `ListingIndexService`: that class did not move.
- The other categories written as text (`CloudflareImageGenerator`, `OllamaImageGenerator`, `ModelVersionStartup`, ...) did not change; do not touch them in this run.

Checks:
- Every test that asserts a log entry of these services still fails when the entry is missing: run the five classes once with the category changed on purpose (for example `"Missing." + typeof(...).FullName!`), check that every test asserting a log entry fails, then restore the files. The tests that still pass do not need the entry (option validation, uploads, generation off, rows polled in the database) or assert that **no** `Error` entry exists; for those `typeof` is what keeps them meaningful, because a wrong category makes an absence check pass silently.
- Coverage, all test projects merged as the CI measures it (unit tests filtered to the moved services, plus the integration classes that run them: the five above, `ListingExpiryJobTests`, `ReservationExpiryTests`, `SearchByMeaningTests`, `ListingsCacheTests`, `GetListingTranslationTests`): `ImageGenerationService.cs`, `TranslationService.cs`, `TranslationBackfillService.cs`, `ListingExpiryService.cs`, `ReservationExpiryService.cs`, `PeriodicExpiryService.cs`, `ListingIndexService.cs`, `ListingsCache.cs` and `UnavailableTranslator.cs` at 100% lines and branches. Add an integration test only for a line or branch that is still not covered; none was (Run 85).

Rules for this feature:
- In a new or changed test, never write the log category of a class of the API as a string; use `typeof(<Class>).FullName!`.
- Do not change `src/` or `tests/CampusMarket.UnitTests`. If a test fails because the API behaves differently after the refactor, stop and report it.

## Feature: Weekly digest (Anca)

Production code (written by hand, read it before generating): `Features/WeeklyDigest/` (endpoint `PUT /api/v1/members/me/weekly-digest`, the `SendWeeklyDigests` command run by `WeeklyDigestService`, options `WeeklyDigest:Enabled`, default true, and `WeeklyDigest:Interval`, default 1 hour), `Domain/Members/Member.cs` (digest fields), `Domain/Favorites/Favorite.cs` (`KnownPrice`), the new repository methods in `EfMemberRepository.GetDigestDueAsync`, `EfFavoriteRepository.GetByMemberForUpdateAsync`, `EfNotificationRepository.GetListingIdsAsync`, `EfOfferRepository.GetLostByBuyerAsync`, `MemberConfiguration` and `FavoriteConfiguration`, migration `AddWeeklyDigest` (columns `Members.WeeklyDigestEnabled`, `Members.DigestPeriodStart`, `Favorites.KnownPrice`; it sets `KnownPrice` of the existing favorites to the listing's price), `Infrastructure/Mailing/SmtpEmailSender.cs` (`SendHtmlAsync`: the text as the body and the HTML as an alternate view), `GET /api/v1/members/me` (new `weeklyDigestEnabled`).

Test host: the job must not run in the other tests. Add **one line** to `CampusMarketApiFactory`, next to `SavedSearchAlerts:Enabled`: `builder.UseSetting("WeeklyDigest:Enabled", "false");` (with a one-line comment). This is the only change allowed outside the new files, besides `RecordingEmailSender` below. The tests of the job turn it on in a `Factory.WithWebHostBuilder(...)` copy, like `SavedSearchAlertServiceTests`.

`RecordingEmailSender` (test host): add `SendHtmlAsync` that records the email with its HTML part (keep `SendAsync`, `Sent`, `Attempts` and `Throws` as they are; the existing tests must not change).

The endpoint (needs a token: 401 ProblemDetails `Auth.Unauthorized` without one):
- `PUT /api/v1/members/me/weekly-digest` with `{ "enabled": true }` → 204, the row has `WeeklyDigestEnabled` true and `DigestPeriodStart` set; again with `true` → 204 and `DigestPeriodStart` unchanged; `{ "enabled": false }` → 204, false and null. `GET /api/v1/members/me` returns `weeklyDigestEnabled` (false for a new member, then true).
- A member deleted after the token was issued → 404 `Member.NotFound`.

The digest (`ICommandHandler<SendWeeklyDigestsCommand, int>`, resolved from a scope of a factory copy that uses `RecordingEmailSender` and a `TimeProvider` you control, against PostgreSQL):
- A member opted in 8 days ago (seed `DigestPeriodStart` through `SetWeeklyDigest` with a date 8 days before the handler's now) with: a favorite whose listing's price changed after it was saved (`Listing.UpdateDetails`), a favorite whose price did not change, a `SavedSearchMatch` notification inside the period for an Active listing, one before the period, one for a listing that is now Reserved, a buyer offer rejected inside the period, one rejected before it, a Pending offer and a withdrawn one → returns 1; one email to the member with subject `"Rezumatul tău săptămânal CampusMarket"`, a text and an HTML part that contain only the changed favorite (old and new price), the Active listing and the rejected offer inside the period; in the database `DigestPeriodStart` = now and the changed favorite's `KnownPrice` = the new price.
- A second run at the same time → 0, no new email.
- A member opted in 6 days ago, one with the digest off, and a suspended member with a due digest → no email; the suspended member's `DigestPeriodStart` is unchanged.
- A due member with nothing to tell → 0, no email, but `DigestPeriodStart` moved to now.
- With `RecordingEmailSender` throwing → returns 0, the period still moved (the commit happened before the email), nothing else fails.
- The migration backfill: a favorite inserted with `KnownPrice` NULL is not reported (null old price) and gets the current price.
- `GetLostByBuyerAsync` leaves out the seller's counter-offers that the buyer rejected (`ProposedById` the seller).

`SmtpEmailSender.SendHtmlAsync` against `FakeSmtpServer` (in the existing `SmtpEmailSenderTests` class or a new one in the same collection): the message reaches the server as `multipart/alternative` with a `text/plain` part (the text) and a `text/html` part (the HTML).

Files (new): `WeeklyDigest/UpdateMyWeeklyDigestTests.cs`, `WeeklyDigest/SendWeeklyDigestsTests.cs`, `Infrastructure/WeeklyDigestServiceTests.cs` and `Infrastructure/FakeSendWeeklyDigestsHandler.cs` (like `SavedSearchAlertServiceTests` and `FakeCheckSavedSearchesHandler`: called at start and on the next tick, a failure result logged as an error, an exception logged, `Enabled` false → not registered).

Rules for this feature:
- Seed through the domain (`Member.Create`, `SetWeeklyDigest`, `Listing.Create` then `Publish`, `Favorite.Create`, `Offer.Make` then `Reject`/`Counter`/`Withdraw`, `Notification.Create`, `Member.Suspend`), with fixed dates.
- In a new test, never write the log category of a class of the API as a string; use `typeof(<Class>).FullName!`.
- Never change `src/`, `Program.cs` or `IntegrationTestBase`; the factory gets only the one line above.
- Then run the new classes with coverage as the CI does: `UpdateMyWeeklyDigestEndpoint.cs`, `WeeklyDigestEndpoints.cs`, `UpdateMyWeeklyDigestRequest.cs`, `WeeklyDigestService.cs`, `SmtpEmailSender.cs` and the four new repository methods at 100% for lines and branches.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.

## Feature: Per-account login lockout (Carina)

Production code (written by hand, read it before generating; commits cc3ec72, ca7e0c6 (frontend label only) and f707f6a): `Domain/Members/Member.cs` (`FailedLoginCount`, `FirstFailedLoginAt`, `LockedUntil`, `IsLockedOut`, `RecordFailedLogin`, `ClearFailedLogins`), `Common/Auth/LockoutOptions.cs` (section `Auth:Lockout`: `MaxFailedAttempts` 5, `FailureWindow` and `LockoutDuration` 15 minutes, validated at start), `Features/Auth/Login/LoginHandler.cs`, `Features/Auth/ResetPassword/ResetPasswordHandler.cs`, `AuditAction.AccountLocked`, `MemberConfiguration.cs` and migration `20261210143214_AddAccountLockout` (on top of `20261210112425_AddWeeklyDigest`).

Facts:
- `POST /api/v1/auth/login`: the 5th wrong password within the window of the **first** one locks the account until now + `LockoutDuration`; the counter and `FirstFailedLoginAt` go back to 0 / null. A failure after the window of the first one starts a new count of 1.
- A locked account answers 401 `Auth.InvalidCredentials` (type `Validation`) to **every** login, the right password included, with a body identical to the one of a wrong password; the lock is checked before the password, the suspension and any 2FA challenge (a locked Admin gets no challenge and no email). Failures while locked change nothing and write no audit entry.
- At `LockedUntil` (or after) the lock is over: the right password → 200 and the three columns are cleared; a successful login always clears earlier failures.
- Unknown emails (and Google-only accounts) are never tracked: nothing is saved.
- A successful `POST /api/v1/auth/reset-password` clears the lock and the failures.
- The locking failure writes exactly one `AuditEntry` in the same commit: `ActorId` null, `ActorRole` `System`, `Action` `AccountLocked`, `TargetType` `Member`, `TargetId` = the member id, `Details` `lockedUntil={LockedUntil:O}` (written from the in-memory value, so compare it after `ToMicroseconds()` with the saved `LockedUntil`).
- The per-IP `login` rate limit (`RateLimiting:LoginPermitLimit`, 5 per minute) runs before the handler and is independent: a locked account stays locked from another IP; a 429 changes nothing in the database.
- Migration: `Members.FailedLoginCount` (`integer`, not null, default 0), `FirstFailedLoginAt` and `LockedUntil` (`timestamp with time zone`, nullable); existing members get 0 / null / null. `Down` drops the three columns and keeps the members.

Changes to existing tests (keep their names and intent): five wrong passwords now lock the account, so in `Auth/LoginTests.Given_FiveAttemptsFromOneIp_When_LoggingInFromAnotherIp_Then_Returns200` and `Security/ForwardedHeadersTests.Given_ClientsBehindTheSameProxy_When_OneExhaustsTheLoginLimit_Then_AnotherClientStillLogsIn` the five failures are made on a **second** seeded account, and the other client logs in with the first one (200; the member count is 2). The 429 tests are unchanged: the rate limiter answers before the handler.

Test host: one private helper in the test class starts a copy `Factory.WithWebHostBuilder(...)` with `TimeProvider` replaced by `AdjustableTimeProvider` (move it with `Advance` by `FailureWindow` or `LockoutDuration` read from the copy's `IOptions<LockoutOptions>`, never a number written in the test and never a real wait), `IEmailSender` replaced by `RecordingEmailSender`, `TestRemoteIpStartupFilter`, and `RateLimiting:LoginPermitLimit` raised (1000) so the per-IP limit never answers 429 unless the test is about it (then the real 5, or 6 to reach the 6th login after the lock). A password reset token is seeded with `PasswordResetToken.Create(member.Id, DateTimeOffset.UtcNow)` next to the member, never requested through `forgot-password`.

Files: `Auth/LoginLockoutTests.cs` and `Persistence/AddAccountLockoutMigrationTests.cs` (new, like `AddMemberReportsAndSuspensionMigrationTests`); the two changes above.

Tests to add (status, body, then the database through `db.Set<Member>()`, `db.Set<AuditEntry>()`, `db.Set<RefreshToken>()`, `db.Set<TwoFactorChallenge>()`):
- 4 failures then a 5th → 401, locked (`LockedUntil` between before + duration and now + duration), counter 0, first null; 3 then a 4th → count 4, not locked, no audit.
- Locked, the right password → 401 with the raw body equal to the wrong-password body, `LockedUntil` unchanged, no refresh token.
- Locked, `Advance(LockoutDuration)`, the right password → 200 with tokens, the three columns cleared, one refresh token.
- 4 failures, `Advance(FailureWindow)`, one more → count 1 from the new time, not locked, no audit.
- Unknown email 5 times then once more → the same body, the seeded member untouched, no audit.
- A locked Admin with the right password → 401, no challenge, no email, no refresh token.
- Locked, reset password → 204 and the lock cleared, the new hash verifies; a second test logs in with the new password after the reset → 200.
- Locked, more failures → exactly one `AccountLocked` entry with every field; `OccurredAt` between before and now, `LockedUntil` = `OccurredAt` + duration, the details parsed and compared after `ToMicroseconds()`.
- Per-IP and per-account together: locked from 10.0.0.1, the right password from 10.0.0.2 (real limit) → 401; limit 6, the 6th login after the lock → 401 (not 429); limit 6, a 7th → 429 ProblemDetails `Request.TooManyRequests`, the lock and the one audit entry unchanged; another account locked from the same IP → this account logs in (200), only the other one is locked.
- Migration: columns with type, nullability and default `0`; the old member has 0 / null / null; a member inserted without the columns gets the defaults; the timestamps are stored; down to `AddWeeklyDigest` drops the columns and keeps the member.

Rules for this feature:
- Every refused login checks `Code` `Auth.InvalidCredentials` and `Type` `Validation`; a lock never changes the answer.
- Compare times read from PostgreSQL with `ToMicroseconds()`; the times the API writes are checked against the `AdjustableTimeProvider`, never with `BeCloseTo`.
- Never replace the `DbContext`, `IUnitOfWork` or `IAuditLogRepository`; only `TimeProvider` and `IEmailSender`, in a copy.
- If a test fails because the API behaves differently from this list, stop and report it; do not change `src/`.
