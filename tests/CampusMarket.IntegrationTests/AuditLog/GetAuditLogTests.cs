using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.ChangePassword;
using CampusMarket.Api.Features.AuditLog.GetAuditLog;
using CampusMarket.Api.Infrastructure.Auth;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.AuditLog;

public sealed class GetAuditLogTests : IntegrationTestBase
{
    private const string Url = "/api/v1/admin/audit-log";

    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid OtherStudentId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    // An actor that was a member once and is not in the database any more.
    private static readonly Guid DeletedMemberId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid PaymentId = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    // The five seeded entries of SeedLogAsync, by name.
    private sealed record SeededLog(
        Member Moderator, Member Student,
        AuditEntry Deleted, AuditEntry Suspended, AuditEntry Password, AuditEntry Payment, AuditEntry Category);

    private static AuditEntry Entry(
        DateTimeOffset occurredAt, Guid? actorId, AuditActorRole role, AuditAction action,
        AuditTargetType targetType, string targetId, string? details = null) =>
        AuditEntry.Create(new AuditEntry.NewAuditEntry(occurredAt, actorId, role, action, targetType, targetId, details)).Value;

    // Arrange: two real actors and five entries at fixed times. Payment and Category share the newest time,
    // so their order comes from the tie-breaker (Id).
    private async Task<SeededLog> SeedLogAsync()
    {
        var moderator = Member.Create("Maria Ionescu", "maria@campus.test", CreatedAt).Value;
        var student = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
        var log = new SeededLog(
            moderator,
            student,
            Deleted: Entry(CreatedAt.AddMinutes(30), DeletedMemberId, AuditActorRole.Member,
                AuditAction.PasswordChanged, AuditTargetType.Member, DeletedMemberId.ToString(), "sessionsRevoked=0"),
            Suspended: Entry(CreatedAt.AddHours(1), moderator.Id, AuditActorRole.Admin,
                AuditAction.MemberSuspended, AuditTargetType.Member, student.Id.ToString(),
                "until=permanent; reportsConfirmed=0; reason=Inselatorie"),
            Password: Entry(CreatedAt.AddHours(2), student.Id, AuditActorRole.Member,
                AuditAction.PasswordChanged, AuditTargetType.Member, student.Id.ToString(), "sessionsRevoked=1"),
            Payment: Entry(CreatedAt.AddHours(3), null, AuditActorRole.System,
                AuditAction.PaymentSucceeded, AuditTargetType.Payment, PaymentId.ToString()),
            Category: Entry(CreatedAt.AddHours(3), moderator.Id, AuditActorRole.Admin,
                AuditAction.CategoryUpdated, AuditTargetType.Category, "Textbook", "description changed"));
        await SeedAsync(moderator, student, log.Deleted, log.Suspended, log.Password, log.Payment, log.Category);
        return log;
    }

    // Newest first, then by Id: PostgreSQL orders uuid like their text, so the expected tie order is the ordinal one.
    private static List<Guid> NewestFirst(SeededLog log) =>
        [.. new[] { log.Payment.Id, log.Category.Id }.OrderBy(id => id.ToString(), StringComparer.Ordinal),
            log.Password.Id, log.Suspended.Id, log.Deleted.Id];

    private Task<int> EntryCountAsync() => QueryDbAsync(db => db.Set<AuditEntry>().CountAsync());

    private static async Task<GetAuditLogResponse> ReadOkAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<GetAuditLogResponse>(Json))!;
    }

    [Fact]
    public async Task Given_NoToken_When_GettingAuditLog_Then_Returns401()
    {
        // Arrange
        await SeedLogAsync();

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Status.Should().Be(401);
        problem.Code.Should().Be("Auth.Unauthorized");
        problem.Instance.Should().Be(Url);
        problem.TraceId.Should().NotBeEmpty();

        (await EntryCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_Student_When_GettingAuditLog_Then_Returns403()
    {
        // Arrange
        await SeedLogAsync();
        AuthenticateAs(OtherStudentId);

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Status.Should().Be(403);
        problem.Code.Should().Be("Auth.Forbidden");
        problem.Instance.Should().Be(Url);
        problem.TraceId.Should().NotBeEmpty();

        (await EntryCountAsync()).Should().Be(5);
    }

    [Theory]
    [InlineData("?page=0", "AuditLog.InvalidPage")]
    [InlineData("?page=-1", "AuditLog.InvalidPage")]
    [InlineData("?pageSize=0", "AuditLog.InvalidPageSize")]
    [InlineData("?pageSize=101", "AuditLog.InvalidPageSize")]
    [InlineData("?action=Banana", "AuditLog.InvalidAction")]
    [InlineData("?action=1", "AuditLog.InvalidAction")]
    [InlineData("?targetType=Book", "AuditLog.InvalidTargetType")]
    [InlineData("?from=2026-10-02T00:00:00Z&to=2026-10-01T00:00:00Z", "AuditLog.InvalidRange")]
    public async Task Given_InvalidFilter_When_GettingAuditLog_Then_Returns400(string query, string code)
    {
        // Arrange
        await SeedLogAsync();
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync(Url + query);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be(code);
        (await EntryCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_Entries_When_AdminGetsAuditLogWithoutFilters_Then_Returns200NewestFirstThenById()
    {
        // Arrange
        var log = await SeedLogAsync();
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        var body = await ReadOkAsync(response);
        body.TotalCount.Should().Be(5);
        body.Page.Should().Be(1);
        body.PageSize.Should().Be(20);
        body.TotalPages.Should().Be(1);
        body.Items.Select(i => i.Id).Should().Equal(NewestFirst(log));

        var suspended = body.Items.Single(i => i.Id == log.Suspended.Id);
        suspended.Should().Be(new AuditLogItem(
            log.Suspended.Id, log.Suspended.OccurredAt, log.Moderator.Id, "Maria Ionescu", AuditActorRole.Admin,
            AuditAction.MemberSuspended, AuditTargetType.Member, log.Student.Id.ToString(),
            "until=permanent; reportsConfirmed=0; reason=Inselatorie"));

        (await EntryCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_SystemAndDeletedActors_When_AdminGetsAuditLog_Then_ActorNameIsNullForThem()
    {
        // Arrange
        var log = await SeedLogAsync();
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        var body = await ReadOkAsync(response);
        var payment = body.Items.Single(i => i.Id == log.Payment.Id);
        payment.ActorId.Should().BeNull();
        payment.ActorRole.Should().Be(AuditActorRole.System);
        payment.ActorName.Should().BeNull();

        var deleted = body.Items.Single(i => i.Id == log.Deleted.Id);
        deleted.ActorId.Should().Be(DeletedMemberId);
        deleted.ActorName.Should().BeNull();

        body.Items.Single(i => i.Id == log.Password.Id).ActorName.Should().Be("Ana Popescu");
        body.Items.Single(i => i.Id == log.Category.Id).ActorName.Should().Be("Maria Ionescu");

        (await EntryCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_MemberWhoChangedPasswordAndDeletedThemself_When_AdminFiltersByThatActor_Then_EntriesRemainWithoutActorName()
    {
        // Arrange
        var hasher = new AspNetPasswordHasher();
        var member = Member.Register("Ana Popescu", "ana@student.ro", hasher.Hash("secret12"), CreatedAt).Value;
        await SeedAsync(member);
        AuthenticateAs(member.Id);
        var change = await Client.PostAsJsonAsync(
            "/api/v1/auth/change-password", new ChangePasswordRequest("secret12", "new-secret34", "new-secret34"), Json);
        change.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var delete = await Client.DeleteAsync($"/api/v1/members/{member.Id}");
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"{Url}?actorId={member.Id}");

        // Assert
        var body = await ReadOkAsync(response);
        body.TotalCount.Should().Be(2);
        body.Items.Select(i => i.Action).Should().BeEquivalentTo(
            [AuditAction.PasswordChanged, AuditAction.MemberDeleted]);
        body.Items.Should().OnlyContain(i => i.ActorId == member.Id && i.ActorName == null
            && i.ActorRole == AuditActorRole.Member && i.TargetId == member.Id.ToString());

        (await QueryDbAsync(db => db.Set<Member>().AnyAsync(m => m.Id == member.Id))).Should().BeFalse();
        (await EntryCountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task Given_Entries_When_FilteringByActionInAnyCase_Then_ReturnsOnlyThatAction()
    {
        // Arrange
        var log = await SeedLogAsync();
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"{Url}?action=memberSUSPENDED");

        // Assert
        var body = await ReadOkAsync(response);
        body.TotalCount.Should().Be(1);
        body.Items.Select(i => i.Id).Should().Equal(log.Suspended.Id);

        (await EntryCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_Entries_When_FilteringByActor_Then_ReturnsOnlyThatActorNewestFirst()
    {
        // Arrange
        var log = await SeedLogAsync();
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"{Url}?actorId={log.Moderator.Id}");

        // Assert
        var body = await ReadOkAsync(response);
        body.TotalCount.Should().Be(2);
        body.Items.Select(i => i.Id).Should().Equal(log.Category.Id, log.Suspended.Id);

        (await EntryCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_Entries_When_FilteringByTargetTypeAndTargetId_Then_ReturnsOnlyThatTarget()
    {
        // Arrange
        var log = await SeedLogAsync();
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"{Url}?targetType=member&targetId={log.Student.Id}");

        // Assert
        var body = await ReadOkAsync(response);
        body.TotalCount.Should().Be(2);
        body.Items.Select(i => i.Id).Should().Equal(log.Password.Id, log.Suspended.Id);

        (await EntryCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_Entries_When_FilteringByTargetIdWithSpaces_Then_TargetIdIsTrimmed()
    {
        // Arrange
        var log = await SeedLogAsync();
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"{Url}?targetType=Category&targetId=%20Textbook%20");

        // Assert
        var body = await ReadOkAsync(response);
        body.TotalCount.Should().Be(1);
        body.Items.Select(i => i.Id).Should().Equal(log.Category.Id);

        (await EntryCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_Entries_When_FilteringByFromAndTo_Then_BothLimitsAreInclusive()
    {
        // Arrange
        var log = await SeedLogAsync();
        AuthenticateAs(AdminId, "Admin");

        // Act: from = the time of Suspended, to = the time of Password.
        var response = await Client.GetAsync($"{Url}?from=2026-10-01T10:00:00Z&to=2026-10-01T11:00:00Z");

        // Assert
        var body = await ReadOkAsync(response);
        body.TotalCount.Should().Be(2);
        body.Items.Select(i => i.Id).Should().Equal(log.Password.Id, log.Suspended.Id);

        (await EntryCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_Entries_When_FilteringWithANonUtcOffset_Then_TheSameMomentIsUsed()
    {
        // Arrange
        var log = await SeedLogAsync();
        AuthenticateAs(AdminId, "Admin");

        // Act: 14:00 at +02:00 is 12:00 UTC, the time of Payment and Category.
        var response = await Client.GetAsync($"{Url}?from=2026-10-01T14:00:00%2B02:00");

        // Assert
        var body = await ReadOkAsync(response);
        body.TotalCount.Should().Be(2);
        body.Items.Select(i => i.Id).Should().BeEquivalentTo([log.Payment.Id, log.Category.Id]);

        (await EntryCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_Entries_When_CombiningFilters_Then_EveryFilterApplies()
    {
        // Arrange
        var log = await SeedLogAsync();
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync(
            $"{Url}?action=PasswordChanged&targetType=Member&from=2026-10-01T10:00:00Z");

        // Assert
        var body = await ReadOkAsync(response);
        body.TotalCount.Should().Be(1);
        body.Items.Select(i => i.Id).Should().Equal(log.Password.Id);

        (await EntryCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_FiveEntries_When_GettingSecondPageOfTwo_Then_ReturnsThirdAndFourthEntries()
    {
        // Arrange
        var log = await SeedLogAsync();
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"{Url}?page=2&pageSize=2");

        // Assert
        var body = await ReadOkAsync(response);
        body.TotalCount.Should().Be(5);
        body.Page.Should().Be(2);
        body.PageSize.Should().Be(2);
        body.TotalPages.Should().Be(3);
        body.Items.Select(i => i.Id).Should().Equal(log.Password.Id, log.Suspended.Id);

        (await EntryCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_FiveEntries_When_GettingPageAfterTheLast_Then_ReturnsNoItemsAndTheTotal()
    {
        // Arrange
        await SeedLogAsync();
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"{Url}?page=4&pageSize=2");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Should().BeEmpty();
        body.TotalCount.Should().Be(5);
        body.Page.Should().Be(4);
        body.TotalPages.Should().Be(3);

        (await EntryCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_NoEntries_When_AdminGetsAuditLog_Then_Returns200Empty()
    {
        // Arrange
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Should().BeEmpty();
        body.TotalCount.Should().Be(0);
        body.TotalPages.Should().Be(0);

        (await EntryCountAsync()).Should().Be(0);
    }
}
