using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.ResetPassword;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Auth.ResetPassword;

public class ResetPasswordHandlerAuditTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private const string ValidPassword = "NewSecret12";

    private sealed record Fakes(
        FakePasswordResetTokenRepository Tokens,
        FakeMemberRepository Members,
        FakeRefreshTokenRepository RefreshTokens,
        FakeAuditLogRepository AuditLog);

    private static Fakes BuildFakes() =>
        new(new FakePasswordResetTokenRepository(), new FakeMemberRepository(),
            new FakeRefreshTokenRepository(), new FakeAuditLogRepository());

    private static ResetPasswordHandler BuildHandler(Fakes fakes, IPasswordHasher? hasher = null) =>
        new(fakes.Tokens, fakes.Members, fakes.RefreshTokens, fakes.AuditLog, new FakeUnitOfWork(),
            hasher ?? new FakePasswordHasher(), new FakeEmailSender(), new FixedTimeProvider(Now));

    private static (Member Member, string Plain) Seed(Fakes fakes)
    {
        var member = Member.Register("Ada", "ada@student.ro", "hashed:old", Now).Value;
        fakes.Members.Items[member.Id] = member;
        var (token, plain) = PasswordResetToken.Create(member.Id, Now);
        fakes.Tokens.Items[token.Id] = token;
        return (member, plain);
    }

    [Fact]
    public async Task Given_ValidTokenAndOneActiveSession_When_Resetting_Then_RecordsPasswordResetWithSessionCount()
    {
        var fakes = BuildFakes();
        var (member, plain) = Seed(fakes);
        var session = RefreshToken.Create(member.Id, "refresh-plain", Now);
        fakes.RefreshTokens.Items[session.Id] = session;
        var handler = BuildHandler(fakes);

        var result = await handler.HandleAsync(
            new ResetPasswordCommand(plain, ValidPassword, ValidPassword), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = fakes.AuditLog.Items.Should().ContainSingle().Subject;
        entry.OccurredAt.Should().Be(Now);
        entry.ActorId.Should().Be(member.Id);
        entry.ActorRole.Should().Be(AuditActorRole.Member);
        entry.Action.Should().Be(AuditAction.PasswordReset);
        entry.TargetType.Should().Be(AuditTargetType.Member);
        entry.TargetId.Should().Be(member.Id.ToString());
        entry.Details.Should().Be("sessionsRevoked=1");
    }

    [Fact]
    public async Task Given_ValidToken_When_Resetting_Then_DetailsNeverContainTheToken()
    {
        var fakes = BuildFakes();
        var (_, plain) = Seed(fakes);
        var handler = BuildHandler(fakes);

        var result = await handler.HandleAsync(
            new ResetPasswordCommand(plain, ValidPassword, ValidPassword), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = fakes.AuditLog.Items.Should().ContainSingle().Subject;
        entry.Details.Should().Be("sessionsRevoked=0");
        entry.Details.Should().NotContain(plain);
    }

    [Theory]
    [InlineData("short", "short")]
    [InlineData(ValidPassword, "Different12")]
    public async Task Given_InvalidNewPassword_When_Resetting_Then_RecordsNothing(string newPassword, string confirmation)
    {
        var fakes = BuildFakes();
        var (_, plain) = Seed(fakes);
        var handler = BuildHandler(fakes);

        var result = await handler.HandleAsync(
            new ResetPasswordCommand(plain, newPassword, confirmation), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        fakes.AuditLog.Items.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("unknown-token")]
    public async Task Given_EmptyOrUnknownToken_When_Resetting_Then_RecordsNothing(string token)
    {
        var fakes = BuildFakes();
        Seed(fakes);
        var handler = BuildHandler(fakes);

        var result = await handler.HandleAsync(
            new ResetPasswordCommand(token, ValidPassword, ValidPassword), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.InvalidResetToken");
        fakes.AuditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_TokenOfDeletedMember_When_Resetting_Then_RecordsNothing()
    {
        var fakes = BuildFakes();
        var (member, plain) = Seed(fakes);
        fakes.Members.Items.Remove(member.Id);
        var handler = BuildHandler(fakes);

        var result = await handler.HandleAsync(
            new ResetPasswordCommand(plain, ValidPassword, ValidPassword), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.InvalidResetToken");
        fakes.AuditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_HasherReturnsEmptyHash_When_Resetting_Then_RecordsNothing()
    {
        var fakes = BuildFakes();
        var (_, plain) = Seed(fakes);
        var handler = BuildHandler(fakes, new EmptyHashPasswordHasher());

        var result = await handler.HandleAsync(
            new ResetPasswordCommand(plain, ValidPassword, ValidPassword), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Member.PasswordRequired");
        fakes.AuditLog.Items.Should().BeEmpty();
    }

    private sealed class EmptyHashPasswordHasher : IPasswordHasher
    {
        public string Hash(string password) => "";

        public bool Verify(string passwordHash, string password) => true;
    }
}
