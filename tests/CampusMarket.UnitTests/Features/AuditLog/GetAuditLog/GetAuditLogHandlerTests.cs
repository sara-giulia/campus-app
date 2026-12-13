using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.AuditLog.GetAuditLog;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.AuditLog.GetAuditLog;

public class GetAuditLogHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid DeletedMemberId = new("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private const string TargetId = "11111111-1111-1111-1111-111111111111";
    private const string OtherTargetId = "22222222-2222-2222-2222-222222222222";

    private static AuditEntry Entry(
        DateTimeOffset occurredAt,
        Guid? actorId = null,
        AuditActorRole role = AuditActorRole.System,
        AuditAction action = AuditAction.PaymentSucceeded,
        AuditTargetType targetType = AuditTargetType.Payment,
        string targetId = TargetId,
        string? details = null) =>
        AuditEntry.Create(new AuditEntry.NewAuditEntry(occurredAt, actorId, role, action, targetType, targetId, details)).Value;

    private static AuditEntry AdminEntry(DateTimeOffset occurredAt, Guid adminId, AuditAction action = AuditAction.ListingHidden) =>
        Entry(occurredAt, adminId, AuditActorRole.Admin, action, AuditTargetType.Listing);

    private static GetAuditLogHandler BuildHandler(FakeAuditLogRepository auditLog, FakeMemberRepository? members = null) =>
        new(auditLog, members ?? new FakeMemberRepository());

    private static Member SeedAdmin(FakeMemberRepository members)
    {
        var admin = Member.Register("Root Admin", "root@ubb.ro", "hashed:secret12", Now, MemberRole.Admin).Value;
        members.Items[admin.Id] = admin;
        return admin;
    }

    [Fact]
    public async Task Given_EmptyLogAndDefaultQuery_When_Handling_Then_ReturnsEmptyFirstPageAndAsksWithoutFilters()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.TotalCount.Should().Be(0);
        result.Value.Page.Should().Be(1);
        result.Value.PageSize.Should().Be(20);
        result.Value.TotalPages.Should().Be(0);
        auditLog.LastFilter.Should().Be(new AuditLogFilter());
        auditLog.LastPage.Should().Be(1);
        auditLog.LastPageSize.Should().Be(20);
    }

    [Fact]
    public async Task Given_OneSystemEntry_When_Handling_Then_MapsEveryFieldWithoutActorName()
    {
        var auditLog = new FakeAuditLogRepository();
        var entry = Entry(Now, details: "listing=x; amountMinor=1000; currency=ron");
        auditLog.Items.Add(entry);
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Items.Should().ContainSingle().Subject;
        item.Id.Should().Be(entry.Id);
        item.OccurredAt.Should().Be(Now);
        item.ActorId.Should().BeNull();
        item.ActorName.Should().BeNull();
        item.ActorRole.Should().Be(AuditActorRole.System);
        item.Action.Should().Be(AuditAction.PaymentSucceeded);
        item.TargetType.Should().Be(AuditTargetType.Payment);
        item.TargetId.Should().Be(TargetId);
        item.Details.Should().Be("listing=x; amountMinor=1000; currency=ron");
        result.Value.TotalCount.Should().Be(1);
        result.Value.TotalPages.Should().Be(1);
    }

    [Fact]
    public async Task Given_EntryOfExistingAdmin_When_Handling_Then_ReturnsTheAdminsCurrentName()
    {
        var members = new FakeMemberRepository();
        var admin = SeedAdmin(members);
        var auditLog = new FakeAuditLogRepository();
        auditLog.Items.Add(AdminEntry(Now, admin.Id));
        var handler = BuildHandler(auditLog, members);

        var result = await handler.HandleAsync(new GetAuditLogQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Items.Should().ContainSingle().Subject;
        item.ActorId.Should().Be(admin.Id);
        item.ActorName.Should().Be("Root Admin");
    }

    [Fact]
    public async Task Given_EntryOfDeletedMember_When_Handling_Then_ActorNameIsNull()
    {
        var auditLog = new FakeAuditLogRepository();
        auditLog.Items.Add(AdminEntry(Now, DeletedMemberId));
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Items.Should().ContainSingle().Subject;
        item.ActorId.Should().Be(DeletedMemberId);
        item.ActorName.Should().BeNull();
    }

    [Fact]
    public async Task Given_SameActorTwiceAndSystemEntry_When_Handling_Then_LooksUpTheActorOnce()
    {
        var members = new FakeMemberRepository();
        var admin = SeedAdmin(members);
        var auditLog = new FakeAuditLogRepository();
        auditLog.Items.Add(AdminEntry(Now, admin.Id));
        auditLog.Items.Add(AdminEntry(Now.AddMinutes(-1), admin.Id));
        auditLog.Items.Add(Entry(Now.AddMinutes(-2)));
        var handler = BuildHandler(auditLog, members);

        var result = await handler.HandleAsync(new GetAuditLogQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.ActorName).Should().Equal("Root Admin", "Root Admin", null);
        members.GetByIdCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_EntriesSeededOldestFirst_When_Handling_Then_ReturnsNewestFirst()
    {
        var auditLog = new FakeAuditLogRepository();
        var oldest = Entry(Now.AddHours(-2));
        var middle = Entry(Now.AddHours(-1));
        var newest = Entry(Now);
        auditLog.Items.AddRange([oldest, middle, newest]);
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(newest.Id, middle.Id, oldest.Id);
    }

    [Fact]
    public async Task Given_FiveEntries_When_AskingPageTwoOfSizeTwo_Then_ReturnsTheThirdAndFourthNewestAndThreePages()
    {
        var auditLog = new FakeAuditLogRepository();
        var entries = new[]
        {
            Entry(Now), Entry(Now.AddMinutes(-1)), Entry(Now.AddMinutes(-2)), Entry(Now.AddMinutes(-3)), Entry(Now.AddMinutes(-4))
        };
        auditLog.Items.AddRange(entries);
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(Page: 2, PageSize: 2), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(entries[2].Id, entries[3].Id);
        result.Value.TotalCount.Should().Be(5);
        result.Value.Page.Should().Be(2);
        result.Value.PageSize.Should().Be(2);
        result.Value.TotalPages.Should().Be(3);
        auditLog.LastPage.Should().Be(2);
        auditLog.LastPageSize.Should().Be(2);
    }

    [Fact]
    public async Task Given_FourEntriesAndPageSizeTwo_When_Handling_Then_ReturnsTwoPages()
    {
        var auditLog = new FakeAuditLogRepository();
        auditLog.Items.AddRange([Entry(Now), Entry(Now.AddMinutes(-1)), Entry(Now.AddMinutes(-2)), Entry(Now.AddMinutes(-3))]);
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(PageSize: 2), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(4);
        result.Value.TotalPages.Should().Be(2);
    }

    [Fact]
    public async Task Given_ThreeEntriesAndPageSizeOne_When_Handling_Then_ReturnsThreePages()
    {
        var auditLog = new FakeAuditLogRepository();
        auditLog.Items.AddRange([Entry(Now), Entry(Now.AddMinutes(-1)), Entry(Now.AddMinutes(-2))]);
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(PageSize: 1), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle();
        result.Value.TotalPages.Should().Be(3);
    }

    [Fact]
    public async Task Given_PageSizeOfMax_When_Handling_Then_Succeeds()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(PageSize: GetAuditLogQuery.MaxPageSize), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PageSize.Should().Be(100);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Given_PageBelowOne_When_Handling_Then_ReturnsInvalidPageAndDoesNotSearch(int page)
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(Page: page), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("AuditLog.InvalidPage");
        result.Error.Message.Should().Be("Page must be at least 1.");
        auditLog.SearchCount.Should().Be(0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task Given_PageSizeOutsideLimits_When_Handling_Then_ReturnsInvalidPageSizeAndDoesNotSearch(int pageSize)
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(PageSize: pageSize), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("AuditLog.InvalidPageSize");
        result.Error.Message.Should().Be($"Page size must be between 1 and {GetAuditLogQuery.MaxPageSize}.");
        auditLog.SearchCount.Should().Be(0);
    }

    [Theory]
    [InlineData("memberSuspended")]
    [InlineData("MEMBERSUSPENDED")]
    [InlineData("  MemberSuspended  ")]
    public async Task Given_ActionNameInAnyCaseOrWithSpaces_When_Handling_Then_FiltersOnThatAction(string action)
    {
        var auditLog = new FakeAuditLogRepository();
        var suspended = AdminEntry(Now, AdminId, AuditAction.MemberSuspended);
        auditLog.Items.Add(suspended);
        auditLog.Items.Add(AdminEntry(Now.AddMinutes(-1), AdminId, AuditAction.ListingHidden));
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(Action: action), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.LastFilter!.Action.Should().Be(AuditAction.MemberSuspended);
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(suspended.Id);
        result.Value.TotalCount.Should().Be(1);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Given_NoActionOrBlankAction_When_Handling_Then_DoesNotFilterOnAction(string? action)
    {
        var auditLog = new FakeAuditLogRepository();
        auditLog.Items.Add(AdminEntry(Now, AdminId, AuditAction.MemberSuspended));
        auditLog.Items.Add(AdminEntry(Now.AddMinutes(-1), AdminId, AuditAction.ListingHidden));
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(Action: action), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.LastFilter!.Action.Should().BeNull();
        result.Value.TotalCount.Should().Be(2);
    }

    [Theory]
    [InlineData("Unknown")]
    [InlineData("1")]
    public async Task Given_UnknownActionName_When_Handling_Then_ReturnsInvalidActionAndDoesNotSearch(string action)
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(Action: action), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("AuditLog.InvalidAction");
        result.Error.Message.Should().Be($"'{action}' is not a known action.");
        auditLog.SearchCount.Should().Be(0);
    }

    [Theory]
    [InlineData("member")]
    [InlineData("  Member  ")]
    public async Task Given_TargetTypeNameInAnyCaseOrWithSpaces_When_Handling_Then_FiltersOnThatTargetType(string targetType)
    {
        var auditLog = new FakeAuditLogRepository();
        var onMember = Entry(Now, AdminId, AuditActorRole.Admin, AuditAction.MemberSuspended, AuditTargetType.Member);
        auditLog.Items.Add(onMember);
        auditLog.Items.Add(AdminEntry(Now.AddMinutes(-1), AdminId));
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(TargetType: targetType), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.LastFilter!.TargetType.Should().Be(AuditTargetType.Member);
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(onMember.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Given_NoTargetTypeOrBlankTargetType_When_Handling_Then_DoesNotFilterOnTargetType(string? targetType)
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(TargetType: targetType), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.LastFilter!.TargetType.Should().BeNull();
    }

    [Theory]
    [InlineData("Payments")]
    [InlineData("0")]
    public async Task Given_UnknownTargetTypeName_When_Handling_Then_ReturnsInvalidTargetTypeAndDoesNotSearch(string targetType)
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(TargetType: targetType), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("AuditLog.InvalidTargetType");
        result.Error.Message.Should().Be($"'{targetType}' is not a known target type.");
        auditLog.SearchCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_FromAfterTo_When_Handling_Then_ReturnsInvalidRangeAndDoesNotSearch()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(
            new GetAuditLogQuery(From: Now.AddSeconds(1), To: Now), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("AuditLog.InvalidRange");
        result.Error.Message.Should().Be("'from' must not be after 'to'.");
        auditLog.SearchCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_FromEqualToTo_When_Handling_Then_ReturnsTheEntriesAtThatMoment()
    {
        var auditLog = new FakeAuditLogRepository();
        var atNow = Entry(Now);
        auditLog.Items.Add(atNow);
        auditLog.Items.Add(Entry(Now.AddSeconds(-1)));
        auditLog.Items.Add(Entry(Now.AddSeconds(1)));
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(From: Now, To: Now), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(atNow.Id);
        auditLog.LastFilter!.From.Should().Be(Now);
        auditLog.LastFilter.To.Should().Be(Now);
    }

    [Fact]
    public async Task Given_OnlyFrom_When_Handling_Then_PassesItWithoutTo()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(From: Now), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.LastFilter!.From.Should().Be(Now);
        auditLog.LastFilter.To.Should().BeNull();
    }

    [Fact]
    public async Task Given_OnlyTo_When_Handling_Then_PassesItWithoutFrom()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(To: Now), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.LastFilter!.From.Should().BeNull();
        auditLog.LastFilter.To.Should().Be(Now);
    }

    [Fact]
    public async Task Given_ActorAndTargetIdFilters_When_Handling_Then_PassesThemAndReturnsOnlyTheMatchingEntry()
    {
        var auditLog = new FakeAuditLogRepository();
        var match = Entry(Now, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, TargetId);
        auditLog.Items.Add(match);
        auditLog.Items.Add(Entry(Now, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, OtherTargetId));
        auditLog.Items.Add(Entry(Now, DeletedMemberId, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, TargetId));
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(
            new GetAuditLogQuery(ActorId: AdminId, TargetId: TargetId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.LastFilter.Should().Be(new AuditLogFilter(ActorId: AdminId, TargetId: TargetId));
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(match.Id);
        result.Value.TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_InvalidPageAndUnknownAction_When_Handling_Then_ReturnsInvalidPage()
    {
        var handler = BuildHandler(new FakeAuditLogRepository());

        var result = await handler.HandleAsync(new GetAuditLogQuery(Page: 0, Action: "Unknown"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("AuditLog.InvalidPage");
    }

    [Fact]
    public async Task Given_UnknownActionAndUnknownTargetType_When_Handling_Then_ReturnsInvalidAction()
    {
        var handler = BuildHandler(new FakeAuditLogRepository());

        var result = await handler.HandleAsync(
            new GetAuditLogQuery(Action: "Unknown", TargetType: "Unknown"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("AuditLog.InvalidAction");
    }

    [Fact]
    public async Task Given_UnknownTargetTypeAndInvalidRange_When_Handling_Then_ReturnsInvalidTargetType()
    {
        var handler = BuildHandler(new FakeAuditLogRepository());

        var result = await handler.HandleAsync(
            new GetAuditLogQuery(TargetType: "Unknown", From: Now, To: Now.AddDays(-1)), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("AuditLog.InvalidTargetType");
    }

    [Fact]
    public async Task Given_EntriesInTheLog_When_Handling_Then_TheLogIsUnchanged()
    {
        var auditLog = new FakeAuditLogRepository();
        auditLog.Items.AddRange([Entry(Now), Entry(Now.AddMinutes(-1))]);
        var handler = BuildHandler(auditLog);

        var result = await handler.HandleAsync(new GetAuditLogQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.Items.Should().HaveCount(2);
    }
}
