using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Members.DeleteMember;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Members.DeleteMember;

public class DeleteMemberHandlerAuditTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid OtherMemberId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid AdminId = new("33333333-3333-3333-3333-333333333333");
    private static readonly Guid UnknownMemberId = new("44444444-4444-4444-4444-444444444444");

    private static Member SeedMember(FakeMemberRepository members)
    {
        var member = Member.Create("Ada", "ada@ubb.ro", Now).Value;
        members.Items[member.Id] = member;
        return member;
    }

    private static DeleteMemberHandler BuildHandler(FakeMemberRepository members, FakeAuditLogRepository auditLog) =>
        new(members, auditLog, new FakeUnitOfWork(), new FixedTimeProvider(Now), new FakePhotoStorage());

    [Fact]
    public async Task Given_MemberDeletesSelf_When_Handling_Then_RecordsMemberActionBySelf()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, auditLog);

        var result = await handler.HandleAsync(new DeleteMemberCommand(member.Id, member.Id, false), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = auditLog.Items.Should().ContainSingle().Subject;
        entry.OccurredAt.Should().Be(Now);
        entry.ActorId.Should().Be(member.Id);
        entry.ActorRole.Should().Be(AuditActorRole.Member);
        entry.Action.Should().Be(AuditAction.MemberDeleted);
        entry.TargetType.Should().Be(AuditTargetType.Member);
        entry.TargetId.Should().Be(member.Id.ToString());
        entry.Details.Should().Be("by=self");
    }

    [Fact]
    public async Task Given_AdminDeletesAnotherMember_When_Handling_Then_RecordsAdminActionByAdmin()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, auditLog);

        var result = await handler.HandleAsync(new DeleteMemberCommand(member.Id, AdminId, true), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = auditLog.Items.Should().ContainSingle().Subject;
        entry.ActorId.Should().Be(AdminId);
        entry.ActorRole.Should().Be(AuditActorRole.Admin);
        entry.Action.Should().Be(AuditAction.MemberDeleted);
        entry.TargetId.Should().Be(member.Id.ToString());
        entry.Details.Should().Be("by=admin");
    }

    [Fact]
    public async Task Given_AdminDeletesOwnAccount_When_Handling_Then_RecordsMemberActionBySelf()
    {
        var members = new FakeMemberRepository();
        var admin = SeedMember(members);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, auditLog);

        var result = await handler.HandleAsync(new DeleteMemberCommand(admin.Id, admin.Id, true), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = auditLog.Items.Should().ContainSingle().Subject;
        entry.ActorRole.Should().Be(AuditActorRole.Member);
        entry.Details.Should().Be("by=self");
    }

    [Fact]
    public async Task Given_UnknownMember_When_Handling_Then_RecordsNothing()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakeMemberRepository(), auditLog);

        var result = await handler.HandleAsync(new DeleteMemberCommand(UnknownMemberId, AdminId, true), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Member.NotFound");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_AnotherMemberNotAdmin_When_Handling_Then_RecordsNothing()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, auditLog);

        var result = await handler.HandleAsync(new DeleteMemberCommand(member.Id, OtherMemberId, false), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Member.NotOwner");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_AdminWithEmptyId_When_Deleting_Then_DeletesAndRecordsNothing()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, auditLog);

        var result = await handler.HandleAsync(new DeleteMemberCommand(member.Id, Guid.Empty, true), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        members.Items.Should().BeEmpty();
        auditLog.Items.Should().BeEmpty();
    }
}
