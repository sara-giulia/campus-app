using CampusMarket.Api.Common.Email;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Moderation.LiftSuspension;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Moderation.LiftSuspension;

public class LiftSuspensionHandlerAuditTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid UnknownMemberId = new("44444444-4444-4444-4444-444444444444");

    private readonly Member _member = Member.Create("Ana Pop", "ana@campus.ro", Now.AddDays(-30)).Value;
    private readonly FakeMemberRepository _members = new();
    private readonly FakeAuditLogRepository _auditLog = new();
    private readonly LiftSuspensionHandler _handler;

    public LiftSuspensionHandlerAuditTests()
    {
        _members.Items[_member.Id] = _member;
        _handler = new LiftSuspensionHandler(
            _members, _auditLog, new FakeUnitOfWork(), new FakeSuspensionCheck(), new FakeEmailSender(),
            Options.Create(new FrontendOptions { BaseUrl = "https://campus.example/" }),
            new FixedTimeProvider(Now), new FakeLogger<LiftSuspensionHandler>());
    }

    [Fact]
    public async Task Given_TemporarySuspension_When_Lifting_Then_RecordsSuspensionLiftedWithTheOldEndInUtc()
    {
        var until = new DateTimeOffset(2026, 1, 8, 12, 0, 0, TimeSpan.FromHours(2));
        _member.Suspend(AdminId, "Scam", until, Now.AddHours(-1));

        var result = await _handler.HandleAsync(new LiftSuspensionCommand(_member.Id, AdminId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = _auditLog.Items.Should().ContainSingle().Subject;
        entry.OccurredAt.Should().Be(Now);
        entry.ActorId.Should().Be(AdminId);
        entry.ActorRole.Should().Be(AuditActorRole.Admin);
        entry.Action.Should().Be(AuditAction.MemberSuspensionLifted);
        entry.TargetType.Should().Be(AuditTargetType.Member);
        entry.TargetId.Should().Be(_member.Id.ToString());
        entry.Details.Should().Be("wasUntil=2026-01-08T10:00:00.0000000+00:00");
    }

    [Fact]
    public async Task Given_PermanentSuspension_When_Lifting_Then_RecordsWasPermanent()
    {
        _member.Suspend(AdminId, "Scam", null, Now.AddHours(-1));

        var result = await _handler.HandleAsync(new LiftSuspensionCommand(_member.Id, AdminId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _auditLog.Items.Should().ContainSingle().Which.Details.Should().Be("wasUntil=permanent");
    }

    [Fact]
    public async Task Given_UnknownMember_When_Lifting_Then_RecordsNothing()
    {
        var result = await _handler.HandleAsync(new LiftSuspensionCommand(UnknownMemberId, AdminId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Member.NotFound");
        _auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_MemberNotSuspended_When_Lifting_Then_RecordsNothing()
    {
        var result = await _handler.HandleAsync(new LiftSuspensionCommand(_member.Id, AdminId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Member.NotSuspended");
        _auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_EmptyAdminId_When_Lifting_Then_LiftsAndRecordsNothing()
    {
        _member.Suspend(AdminId, "Scam", null, Now.AddHours(-1));

        var result = await _handler.HandleAsync(new LiftSuspensionCommand(_member.Id, Guid.Empty), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _member.IsSuspended(Now).Should().BeFalse();
        _auditLog.Items.Should().BeEmpty();
    }
}
