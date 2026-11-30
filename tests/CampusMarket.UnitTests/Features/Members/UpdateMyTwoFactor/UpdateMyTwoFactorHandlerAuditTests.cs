using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Members.UpdateMyTwoFactor;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Members.UpdateMyTwoFactor;

public class UpdateMyTwoFactorHandlerAuditTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid UnknownMemberId = new("33333333-3333-3333-3333-333333333333");
    private const string Password = "secret12";

    private static UpdateMyTwoFactorHandler BuildHandler(
        FakeMemberRepository members, FakeAuditLogRepository auditLog, FakeUnitOfWork unitOfWork) =>
        new(members, new FakePasswordHasher(), auditLog, unitOfWork, new FixedTimeProvider(Now));

    private static Member SeedMember(FakeMemberRepository members, bool twoFactorEnabled, MemberRole role = MemberRole.Student)
    {
        var member = Member.Register("Ada", "ada@ubb.ro", new FakePasswordHasher().Hash(Password), Now, role).Value;
        member.SetTwoFactorEnabled(twoFactorEnabled);
        members.Items[member.Id] = member;
        return member;
    }

    [Fact]
    public async Task Given_TwoFactorOff_When_Enabling_Then_RecordsTwoFactorEnabled()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members, twoFactorEnabled: false);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, auditLog, new FakeUnitOfWork());

        var result = await handler.HandleAsync(new UpdateMyTwoFactorCommand(member.Id, true, Password), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = auditLog.Items.Should().ContainSingle().Subject;
        entry.OccurredAt.Should().Be(Now);
        entry.ActorId.Should().Be(member.Id);
        entry.ActorRole.Should().Be(AuditActorRole.Member);
        entry.Action.Should().Be(AuditAction.TwoFactorEnabled);
        entry.TargetType.Should().Be(AuditTargetType.Member);
        entry.TargetId.Should().Be(member.Id.ToString());
        entry.Details.Should().BeNull();
    }

    [Fact]
    public async Task Given_TwoFactorOn_When_Disabling_Then_RecordsTwoFactorDisabled()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members, twoFactorEnabled: true);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, auditLog, new FakeUnitOfWork());

        var result = await handler.HandleAsync(new UpdateMyTwoFactorCommand(member.Id, false, Password), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = auditLog.Items.Should().ContainSingle().Subject;
        entry.Action.Should().Be(AuditAction.TwoFactorDisabled);
        entry.ActorId.Should().Be(member.Id);
    }

    [Fact]
    public async Task Given_TwoFactorAlreadyOn_When_EnablingAgain_Then_SavesButRecordsNothing()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members, twoFactorEnabled: true);
        var auditLog = new FakeAuditLogRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(members, auditLog, unitOfWork);

        var result = await handler.HandleAsync(new UpdateMyTwoFactorCommand(member.Id, true, Password), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_TwoFactorAlreadyOff_When_DisablingAgain_Then_RecordsNothing()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members, twoFactorEnabled: false);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, auditLog, new FakeUnitOfWork());

        var result = await handler.HandleAsync(new UpdateMyTwoFactorCommand(member.Id, false, Password), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_TwoFactorOff_When_EnablingTwice_Then_RecordsOnlyTheFirstTime()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members, twoFactorEnabled: false);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, auditLog, new FakeUnitOfWork());
        await handler.HandleAsync(new UpdateMyTwoFactorCommand(member.Id, true, Password), CancellationToken.None);

        var result = await handler.HandleAsync(new UpdateMyTwoFactorCommand(member.Id, true, Password), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.Items.Should().ContainSingle().Which.Action.Should().Be(AuditAction.TwoFactorEnabled);
    }

    [Fact]
    public async Task Given_AdminWithFlagOff_When_DisablingAgain_Then_RecordsNothing()
    {
        var members = new FakeMemberRepository();
        var admin = SeedMember(members, twoFactorEnabled: false, MemberRole.Admin);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, auditLog, new FakeUnitOfWork());

        var result = await handler.HandleAsync(new UpdateMyTwoFactorCommand(admin.Id, false, Password), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_UnknownMember_When_Updating_Then_RecordsNothing()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakeMemberRepository(), auditLog, new FakeUnitOfWork());

        var result = await handler.HandleAsync(new UpdateMyTwoFactorCommand(UnknownMemberId, true, Password), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Member.NotFound");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_WrongPassword_When_Enabling_Then_RecordsNothing()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members, twoFactorEnabled: false);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, auditLog, new FakeUnitOfWork());

        var result = await handler.HandleAsync(new UpdateMyTwoFactorCommand(member.Id, true, "wrongpass"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.InvalidCredentials");
        auditLog.Items.Should().BeEmpty();
    }
}
