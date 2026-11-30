using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.GoogleSignIn;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Auth.GoogleSignIn;

public class GoogleSignInHandlerAuditTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private const string GoogleSubject = "1234567890";

    private static GoogleSignInHandler BuildHandler(
        FakeGoogleIdTokenVerifier verifier, FakeMemberRepository members, FakeAuditLogRepository auditLog) =>
        new(verifier, members, new FakeTokenService(), new FakeRefreshTokenRepository(),
            new FakeTwoFactorChallengeRepository(), new FakeEmailSender(), auditLog, new FakeUnitOfWork(),
            new FixedTimeProvider(Now));

    [Fact]
    public async Task Given_NewGoogleAccount_When_SigningIn_Then_RecordsGoogleAccountCreatedForTheNewMember()
    {
        var verifier = new FakeGoogleIdTokenVerifier();
        verifier.ReturnPayload(GoogleSubject, "ada@ubb.ro", "Ada");
        var members = new FakeMemberRepository();
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(verifier, members, auditLog);

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var member = members.Items.Values.Should().ContainSingle().Subject;
        var entry = auditLog.Items.Should().ContainSingle().Subject;
        entry.OccurredAt.Should().Be(Now);
        entry.ActorId.Should().Be(member.Id);
        entry.ActorRole.Should().Be(AuditActorRole.Member);
        entry.Action.Should().Be(AuditAction.GoogleAccountCreated);
        entry.TargetType.Should().Be(AuditTargetType.Member);
        entry.TargetId.Should().Be(member.Id.ToString());
        entry.Details.Should().BeNull();
    }

    [Fact]
    public async Task Given_ExistingMember_When_SigningIn_Then_RecordsNothing()
    {
        var verifier = new FakeGoogleIdTokenVerifier();
        verifier.ReturnPayload(GoogleSubject, "ada@ubb.ro", "Ada");
        var members = new FakeMemberRepository();
        var existing = Member.Register("Ada", "ada@ubb.ro", new FakePasswordHasher().Hash("secret12"), Now).Value;
        members.Items[existing.Id] = existing;
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(verifier, members, auditLog);

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_VerifierFails_When_SigningIn_Then_RecordsNothing()
    {
        var verifier = new FakeGoogleIdTokenVerifier();
        verifier.ReturnFailure(Error.Validation("Auth.InvalidGoogleToken", "The Google sign-in token is not valid."));
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(verifier, new FakeMemberRepository(), auditLog);

        var result = await handler.HandleAsync(new GoogleSignInCommand("bad-token"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_RepositoryRejectsNewMember_When_SigningIn_Then_RecordsNothing()
    {
        var verifier = new FakeGoogleIdTokenVerifier();
        verifier.ReturnPayload(GoogleSubject, "ada@ubb.ro", "Ada");
        var members = new FakeMemberRepository { RejectAdd = true };
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(verifier, members, auditLog);

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Member.Duplicate");
        auditLog.Items.Should().BeEmpty();
    }
}
