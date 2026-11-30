using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Reports;
using CampusMarket.Api.Features.Moderation.DismissMemberReports;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Moderation.DismissMemberReports;

public class DismissMemberReportsHandlerAuditTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid ReporterId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherReporterId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid ThirdReporterId = new("33333333-3333-3333-3333-333333333333");
    private static readonly Guid UnknownMemberId = new("44444444-4444-4444-4444-444444444444");

    private static Member SeedMember(FakeMemberRepository members)
    {
        var member = Member.Create("Ion Ionescu", "ion@campus.ro", Now).Value;
        members.Items[member.Id] = member;
        return member;
    }

    private static MemberReport SeedReport(FakeMemberReportRepository reports, Guid reporterId, Guid reportedId)
    {
        var report = MemberReport.Create(reporterId, reportedId, "Rude messages", null, Now.AddHours(-1)).Value;
        reports.Add(report);
        return report;
    }

    private static DismissMemberReportsHandler BuildHandler(
        FakeMemberRepository members, FakeMemberReportRepository reports, FakeAuditLogRepository auditLog) =>
        new(members, reports, auditLog, new FakeUnitOfWork(), new FixedTimeProvider(Now));

    [Fact]
    public async Task Given_TwoPendingAndOneResolvedReport_When_Dismissing_Then_RecordsMemberReportsDismissedWithPendingCount()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members);
        var reports = new FakeMemberReportRepository();
        SeedReport(reports, ReporterId, member.Id);
        SeedReport(reports, OtherReporterId, member.Id);
        SeedReport(reports, ThirdReporterId, member.Id).Confirm(AdminId, Now.AddMinutes(-30));
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, reports, auditLog);

        var result = await handler.HandleAsync(new DismissMemberReportsCommand(member.Id, AdminId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = auditLog.Items.Should().ContainSingle().Subject;
        entry.OccurredAt.Should().Be(Now);
        entry.ActorId.Should().Be(AdminId);
        entry.ActorRole.Should().Be(AuditActorRole.Admin);
        entry.Action.Should().Be(AuditAction.MemberReportsDismissed);
        entry.TargetType.Should().Be(AuditTargetType.Member);
        entry.TargetId.Should().Be(member.Id.ToString());
        entry.Details.Should().Be("reportsDismissed=2");
    }

    [Fact]
    public async Task Given_UnknownMember_When_Dismissing_Then_RecordsNothing()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakeMemberRepository(), new FakeMemberReportRepository(), auditLog);

        var result = await handler.HandleAsync(new DismissMemberReportsCommand(UnknownMemberId, AdminId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Member.NotFound");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NoPendingReports_When_Dismissing_Then_RecordsNothing()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, new FakeMemberReportRepository(), auditLog);

        var result = await handler.HandleAsync(new DismissMemberReportsCommand(member.Id, AdminId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Report.NoPendingReports");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_EmptyAdminId_When_Dismissing_Then_DismissesAndRecordsNothing()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members);
        var reports = new FakeMemberReportRepository();
        var report = SeedReport(reports, ReporterId, member.Id);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, reports, auditLog);

        var result = await handler.HandleAsync(new DismissMemberReportsCommand(member.Id, Guid.Empty), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        report.IsPending.Should().BeFalse();
        auditLog.Items.Should().BeEmpty();
    }
}
