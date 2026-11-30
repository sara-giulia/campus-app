using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Reports;
using CampusMarket.Api.Features.Moderation.SuspendMember;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Moderation.SuspendMember;

public class SuspendMemberHandlerAuditTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid ReporterId = new("33333333-3333-3333-3333-333333333333");
    private static readonly Guid UnknownMemberId = new("44444444-4444-4444-4444-444444444444");

    private readonly Member _member = Member.Create("Ana Pop", "ana@campus.ro", Now.AddDays(-30)).Value;
    private readonly FakeMemberRepository _members = new();
    private readonly FakeMemberReportRepository _reports = new();
    private readonly FakeAuditLogRepository _auditLog = new();
    private readonly SuspendMemberHandler _handler;

    public SuspendMemberHandlerAuditTests()
    {
        _members.Items[_member.Id] = _member;
        _handler = new SuspendMemberHandler(
            _members, _reports, new FakeRefreshTokenRepository(), new FakeListingRepository(), new FakeOfferRepository(),
            new FakeNotificationRepository(), _auditLog, new FakeUnitOfWork(), new FakeSuspensionCheck(),
            new FakeLiveEvents(), new FakeEmailSender(), new FixedTimeProvider(Now), new FakeLogger<SuspendMemberHandler>());
    }

    [Fact]
    public async Task Given_TemporarySuspensionWithOnePendingReport_When_Suspending_Then_RecordsMemberSuspendedWithEveryDetail()
    {
        _reports.Add(MemberReport.Create(ReporterId, _member.Id, "Rude messages", null, Now.AddHours(-1)).Value);

        var result = await _handler.HandleAsync(
            new SuspendMemberCommand(_member.Id, AdminId, "  Spam in messages  ", Now.AddDays(7)), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = _auditLog.Items.Should().ContainSingle().Subject;
        entry.OccurredAt.Should().Be(Now);
        entry.ActorId.Should().Be(AdminId);
        entry.ActorRole.Should().Be(AuditActorRole.Admin);
        entry.Action.Should().Be(AuditAction.MemberSuspended);
        entry.TargetType.Should().Be(AuditTargetType.Member);
        entry.TargetId.Should().Be(_member.Id.ToString());
        entry.Details.Should().Be(
            "until=2026-01-08T10:00:00.0000000+00:00; reportsConfirmed=1; reason=Spam in messages");
    }

    [Fact]
    public async Task Given_PermanentSuspensionWithoutReports_When_Suspending_Then_RecordsPermanentAndZeroReports()
    {
        var result = await _handler.HandleAsync(
            new SuspendMemberCommand(_member.Id, AdminId, "Scam", null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _auditLog.Items.Should().ContainSingle().Which.Details.Should().Be(
            "until=permanent; reportsConfirmed=0; reason=Scam");
    }

    [Fact]
    public async Task Given_EndWithOffset_When_Suspending_Then_RecordsTheEndInUtc()
    {
        var until = new DateTimeOffset(2026, 1, 8, 12, 0, 0, TimeSpan.FromHours(2));

        var result = await _handler.HandleAsync(
            new SuspendMemberCommand(_member.Id, AdminId, "Scam", until), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _auditLog.Items.Should().ContainSingle().Which.Details.Should().Be(
            "until=2026-01-08T10:00:00.0000000+00:00; reportsConfirmed=0; reason=Scam");
    }

    [Fact]
    public async Task Given_ReasonOfMaxLength_When_Suspending_Then_RecordsTheWholeReason()
    {
        var reason = new string('r', Member.MaxSuspensionReasonLength);

        var result = await _handler.HandleAsync(
            new SuspendMemberCommand(_member.Id, AdminId, reason, null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _auditLog.Items.Should().ContainSingle().Which.Details.Should().Be(
            $"until=permanent; reportsConfirmed=0; reason={reason}");
    }

    [Fact]
    public async Task Given_UnknownMember_When_Suspending_Then_RecordsNothing()
    {
        var result = await _handler.HandleAsync(
            new SuspendMemberCommand(UnknownMemberId, AdminId, "Scam", null), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Member.NotFound");
        _auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_AlreadySuspendedMember_When_Suspending_Then_RecordsNothing()
    {
        _member.Suspend(AdminId, "First", null, Now.AddHours(-1));

        var result = await _handler.HandleAsync(
            new SuspendMemberCommand(_member.Id, AdminId, "Second", null), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Member.AlreadySuspended");
        _auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_EmptyReason_When_Suspending_Then_RecordsNothing()
    {
        var result = await _handler.HandleAsync(
            new SuspendMemberCommand(_member.Id, AdminId, "   ", null), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Suspension.ReasonEmpty");
        _auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_EmptyAdminId_When_Suspending_Then_SuspendsAndRecordsNothing()
    {
        var result = await _handler.HandleAsync(
            new SuspendMemberCommand(_member.Id, Guid.Empty, "Scam", null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _member.IsSuspended(Now).Should().BeTrue();
        _auditLog.Items.Should().BeEmpty();
    }
}
