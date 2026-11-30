using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.ChangePassword;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Auth.ChangePassword;

public class ChangePasswordHandlerAuditTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid UnknownMemberId = new("33333333-3333-3333-3333-333333333333");
    private const string CurrentPassword = "secret12";

    private static Member SeedMember(FakeMemberRepository members)
    {
        var member = Member.Register("Ada", "ada@ubb.ro", new FakePasswordHasher().Hash(CurrentPassword), Now).Value;
        members.Items[member.Id] = member;
        return member;
    }

    private static ChangePasswordHandler BuildHandler(
        FakeMemberRepository members, FakeRefreshTokenRepository refreshTokens,
        FakeAuditLogRepository auditLog, IPasswordHasher? hasher = null) =>
        new(members, hasher ?? new FakePasswordHasher(), refreshTokens, auditLog, new FakeUnitOfWork(), new FixedTimeProvider(Now));

    [Fact]
    public async Task Given_TwoActiveSessions_When_Changing_Then_RecordsPasswordChangedWithSessionCount()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members);
        var refreshTokens = new FakeRefreshTokenRepository();
        var first = RefreshToken.Create(member.Id, "refresh-a", Now.AddHours(-2));
        var second = RefreshToken.Create(member.Id, "refresh-b", Now.AddHours(-1));
        var revoked = RefreshToken.Create(member.Id, "refresh-c", Now.AddHours(-3));
        revoked.Revoke(Now.AddHours(-2));
        refreshTokens.Items[first.Id] = first;
        refreshTokens.Items[second.Id] = second;
        refreshTokens.Items[revoked.Id] = revoked;
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, refreshTokens, auditLog);

        var result = await handler.HandleAsync(
            new ChangePasswordCommand(member.Id, CurrentPassword, "newsecret1", "newsecret1"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = auditLog.Items.Should().ContainSingle().Subject;
        entry.OccurredAt.Should().Be(Now);
        entry.ActorId.Should().Be(member.Id);
        entry.ActorRole.Should().Be(AuditActorRole.Member);
        entry.Action.Should().Be(AuditAction.PasswordChanged);
        entry.TargetType.Should().Be(AuditTargetType.Member);
        entry.TargetId.Should().Be(member.Id.ToString());
        entry.Details.Should().Be("sessionsRevoked=2");
    }

    [Fact]
    public async Task Given_NoActiveSession_When_Changing_Then_RecordsZeroSessions()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, new FakeRefreshTokenRepository(), auditLog);

        var result = await handler.HandleAsync(
            new ChangePasswordCommand(member.Id, CurrentPassword, "newsecret1", "newsecret1"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.Items.Should().ContainSingle().Which.Details.Should().Be("sessionsRevoked=0");
    }

    [Fact]
    public async Task Given_UnknownMember_When_Changing_Then_RecordsNothing()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakeMemberRepository(), new FakeRefreshTokenRepository(), auditLog);

        var result = await handler.HandleAsync(
            new ChangePasswordCommand(UnknownMemberId, CurrentPassword, "newsecret1", "newsecret1"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Member.NotFound");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_WrongCurrentPassword_When_Changing_Then_RecordsNothing()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, new FakeRefreshTokenRepository(), auditLog);

        var result = await handler.HandleAsync(
            new ChangePasswordCommand(member.Id, "wrongpass", "newsecret1", "newsecret1"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.InvalidCredentials");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_WeakNewPassword_When_Changing_Then_RecordsNothing()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, new FakeRefreshTokenRepository(), auditLog);

        var result = await handler.HandleAsync(
            new ChangePasswordCommand(member.Id, CurrentPassword, "short", "short"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.WeakPassword");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_DifferentConfirmation_When_Changing_Then_RecordsNothing()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, new FakeRefreshTokenRepository(), auditLog);

        var result = await handler.HandleAsync(
            new ChangePasswordCommand(member.Id, CurrentPassword, "newsecret1", "newsecret2"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.PasswordsDoNotMatch");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_HasherReturnsEmptyHash_When_Changing_Then_RecordsNothing()
    {
        var members = new FakeMemberRepository();
        var member = SeedMember(members);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(members, new FakeRefreshTokenRepository(), auditLog, new EmptyHashPasswordHasher());

        var result = await handler.HandleAsync(
            new ChangePasswordCommand(member.Id, CurrentPassword, "newsecret1", "newsecret1"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Member.PasswordRequired");
        auditLog.Items.Should().BeEmpty();
    }

    private sealed class EmptyHashPasswordHasher : IPasswordHasher
    {
        public string Hash(string password) => "";

        public bool Verify(string passwordHash, string password) => true;
    }
}
