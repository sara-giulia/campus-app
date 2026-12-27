using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.GoogleSignIn;
using CampusMarket.Api.Features.Auth.Login;
using CampusMarket.Api.Features.Auth.TwoFactor;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Auth.GoogleSignIn;

public class GoogleSignInHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private const string GoogleSubject = "1234567890";

    private sealed record Fakes(
        FakeGoogleIdTokenVerifier Verifier,
        FakeMemberRepository Members,
        FakeTokenService Tokens,
        FakeRefreshTokenRepository RefreshTokens,
        FakeTwoFactorChallengeRepository TwoFactor,
        FakeEmailSender Emails,
        FakeUnitOfWork UnitOfWork);

    private static (GoogleSignInHandler Handler, Fakes Fakes) BuildHandler()
    {
        var fakes = new Fakes(
            new FakeGoogleIdTokenVerifier(),
            new FakeMemberRepository(),
            new FakeTokenService(),
            new FakeRefreshTokenRepository(),
            new FakeTwoFactorChallengeRepository(),
            new FakeEmailSender(),
            new FakeUnitOfWork());
        var handler = new GoogleSignInHandler(
            fakes.Verifier,
            fakes.Members,
            fakes.Tokens,
            fakes.RefreshTokens,
            fakes.TwoFactor,
            fakes.Emails,
            new FakeAuditLogRepository(),
            fakes.UnitOfWork,
            new FixedTimeProvider(Now));
        return (handler, fakes);
    }

    private static Member BuildMember(string email = "ada@ubb.ro", string password = "secret12", MemberRole role = MemberRole.Student) =>
        Member.Register("Ada", email, new FakePasswordHasher().Hash(password), Now, role).Value;

    [Fact]
    public async Task Given_VerifierFails_When_Handling_Then_ReturnsThatErrorAndDoesNotTouchRepositories()
    {
        var (handler, fakes) = BuildHandler();
        var error = Error.Validation("Auth.InvalidGoogleToken", "The Google sign-in token is not valid.");
        fakes.Verifier.ReturnFailure(error);

        var result = await handler.HandleAsync(new GoogleSignInCommand("bad-token"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(error);
        fakes.Verifier.CallCount.Should().Be(1);
        fakes.Verifier.LastIdToken.Should().Be("bad-token");
        fakes.Members.Items.Should().BeEmpty();
        fakes.UnitOfWork.SaveCount.Should().Be(0);
        fakes.Emails.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_VerifierReturnsInvalidEmail_When_Handling_Then_ReturnsEmailInvalidError()
    {
        var (handler, fakes) = BuildHandler();
        fakes.Verifier.ReturnPayload(GoogleSubject, "not-an-email", "Ada");

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Email.Invalid");
        result.Error.Message.Should().Be("Email must contain one @ with text before and after it.");
        fakes.Members.Items.Should().BeEmpty();
        fakes.UnitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ExistingStudentWithoutTwoFactor_When_Handling_Then_ReturnsTokensAndStoresRefreshToken()
    {
        var (handler, fakes) = BuildHandler();
        var member = BuildMember();
        fakes.Members.Items[member.Id] = member;
        fakes.Verifier.ReturnPayload(GoogleSubject, "ada@ubb.ro", "Ada");

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Token.Should().Be($"token-{member.Id}");
        result.Value.ExpiresAt.Should().Be(FakeTokenService.ExpiresAt);
        result.Value.RefreshToken.Should().Be("refresh-1");
        result.Value.RequiresTwoFactor.Should().BeFalse();
        result.Value.ChallengeId.Should().BeNull();
        fakes.Tokens.LastMember.Should().BeSameAs(member);
        fakes.RefreshTokens.Items.Should().ContainSingle();
        var stored = fakes.RefreshTokens.Items.Values.Single();
        stored.MemberId.Should().Be(member.Id);
        stored.TokenHash.Should().Be(RefreshToken.Hash("refresh-1"));
        stored.CreatedAt.Should().Be(Now);
        stored.ExpiresAt.Should().Be(Now.AddDays(7));
        fakes.UnitOfWork.SaveCount.Should().Be(1);
        fakes.Emails.Items.Should().BeEmpty();
        fakes.TwoFactor.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ExistingMemberEmailDifferentlyCased_When_Handling_Then_ReturnsTokens()
    {
        var (handler, fakes) = BuildHandler();
        var member = BuildMember();
        fakes.Members.Items[member.Id] = member;
        fakes.Verifier.ReturnPayload(GoogleSubject, "  ADA@UBB.RO  ", "Ada");

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Token.Should().Be($"token-{member.Id}");
    }

    [Fact]
    public async Task Given_ExistingSuspendedMember_When_Handling_Then_ReturnsForbiddenAndDoesNotIssueTokens()
    {
        var (handler, fakes) = BuildHandler();
        var admin = BuildMember("admin@ubb.ro", "secret12", MemberRole.Admin);
        var member = BuildMember();
        member.Suspend(admin.Id, "spam", until: null, Now.AddHours(-1));
        fakes.Members.Items[member.Id] = member;
        fakes.Verifier.ReturnPayload(GoogleSubject, "ada@ubb.ro", "Ada");

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(Member.AccountSuspendedCode);
        result.Error.Message.Should().Be("This account is suspended permanently.");
        fakes.RefreshTokens.Items.Should().BeEmpty();
        fakes.Tokens.LastMember.Should().BeNull();
        fakes.UnitOfWork.SaveCount.Should().Be(0);
        fakes.Emails.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ExistingMemberWithTwoFactorEnabled_When_Handling_Then_ReturnsChallengeAndSendsEmail()
    {
        var (handler, fakes) = BuildHandler();
        var member = BuildMember();
        member.SetTwoFactorEnabled(true);
        fakes.Members.Items[member.Id] = member;
        fakes.Verifier.ReturnPayload(GoogleSubject, "ada@ubb.ro", "Ada");

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.RequiresTwoFactor.Should().BeTrue();
        result.Value.ChallengeId.Should().NotBeNull().And.NotBe(Guid.Empty);
        result.Value.Token.Should().BeNull();
        result.Value.RefreshToken.Should().BeNull();
        result.Value.ExpiresAt.Should().BeNull();
        fakes.TwoFactor.Items.Should().ContainSingle();
        var challenge = fakes.TwoFactor.Items.Values.Single();
        challenge.Id.Should().Be(result.Value.ChallengeId!.Value);
        challenge.MemberId.Should().Be(member.Id);
        fakes.Emails.Items.Should().ContainSingle();
        var email = fakes.Emails.Items.Single();
        email.To.Should().Be("ada@ubb.ro");
        email.Subject.Should().Be(TwoFactorEmail.Subject);
        email.Body.Should().NotBeNullOrEmpty();
        fakes.RefreshTokens.Items.Should().BeEmpty();
        fakes.Tokens.LastMember.Should().BeNull();
        fakes.UnitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_ExistingAdmin_When_Handling_Then_ReturnsChallengeEvenWithTwoFactorFlagOff()
    {
        var (handler, fakes) = BuildHandler();
        var admin = BuildMember("root@ubb.ro", "secret12", MemberRole.Admin);
        admin.IsTwoFactorEnabled.Should().BeFalse();
        fakes.Members.Items[admin.Id] = admin;
        fakes.Verifier.ReturnPayload(GoogleSubject, "root@ubb.ro", "Root");

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.RequiresTwoFactor.Should().BeTrue();
        result.Value.ChallengeId.Should().NotBeNull();
        result.Value.Token.Should().BeNull();
        fakes.TwoFactor.Items.Should().ContainSingle();
        fakes.Emails.Items.Should().ContainSingle();
        fakes.RefreshTokens.Items.Should().BeEmpty();
        fakes.UnitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_NewUser_When_Handling_Then_CreatesMemberAndIssuesTokens()
    {
        var (handler, fakes) = BuildHandler();
        fakes.Verifier.ReturnPayload(GoogleSubject, "new.user@ubb.ro", "New User");

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Token.Should().NotBeNullOrEmpty();
        result.Value.RefreshToken.Should().Be("refresh-1");
        fakes.Members.Items.Should().ContainSingle();
        var created = fakes.Members.Items.Values.Single();
        created.Name.Should().Be("New User");
        created.Email.Value.Should().Be("new.user@ubb.ro");
        created.PasswordHash.Should().BeNull();
        created.Role.Should().Be(MemberRole.Student);
        created.CreatedAt.Should().Be(Now);
        fakes.RefreshTokens.Items.Should().ContainSingle();
        fakes.UnitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_NewUserWithEmptyGoogleName_When_Handling_Then_UsesEmailLocalPart()
    {
        var (handler, fakes) = BuildHandler();
        fakes.Verifier.ReturnPayload(GoogleSubject, "someuser@gmail.com", "   ");

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        fakes.Members.Items.Should().ContainSingle();
        fakes.Members.Items.Values.Single().Name.Should().Be("someuser");
    }

    [Fact]
    public async Task Given_NewUserWithOverlongGoogleName_When_Handling_Then_TruncatesTo100Chars()
    {
        var (handler, fakes) = BuildHandler();
        var longName = new string('A', 250);
        fakes.Verifier.ReturnPayload(GoogleSubject, "new.user@ubb.ro", longName);

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        fakes.Members.Items.Should().ContainSingle();
        fakes.Members.Items.Values.Single().Name.Should().Be(new string('A', 100));
    }

    [Fact]
    public async Task Given_NewUserWithGoogleNameExactly100Chars_When_Handling_Then_KeepsItAsIs()
    {
        var (handler, fakes) = BuildHandler();
        var name100 = new string('A', 100);
        fakes.Verifier.ReturnPayload(GoogleSubject, "new.user@ubb.ro", name100);

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        fakes.Members.Items.Values.Single().Name.Should().Be(name100);
    }

    [Fact]
    public async Task Given_NewUserAndRepositoryRejectsAdd_When_Handling_Then_ReturnsConflict()
    {
        var (handler, fakes) = BuildHandler();
        fakes.Members.RejectAdd = true;
        fakes.Verifier.ReturnPayload(GoogleSubject, "new.user@ubb.ro", "New User");

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("Member.Duplicate");
        result.Error.Message.Should().StartWith("A member with id '");
        fakes.RefreshTokens.Items.Should().BeEmpty();
        fakes.UnitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_NewUserWithEmptyNameAndSingleCharEmailLocal_When_Handling_Then_ReturnsInvalidName()
    {
        var (handler, fakes) = BuildHandler();
        fakes.Verifier.ReturnPayload(GoogleSubject, "a@b.co", string.Empty);

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Member.InvalidName");
        result.Error.Message.Should().Be("Name must have between 2 and 100 characters.");
        fakes.Members.Items.Should().BeEmpty();
        fakes.UnitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public void ResolveName_With_Whitespace_Only_Email_Local_Of_Length_2_Returns_Local_Part()
    {
        GoogleSignInHandler.ResolveName(" ", "ab@gmail.com").Should().Be("ab");
    }

    [Fact]
    public void ResolveName_With_Short_Name_Returns_Email_Local_Part()
    {
        GoogleSignInHandler.ResolveName("A", "someuser@gmail.com").Should().Be("someuser");
    }

    [Fact]
    public void ResolveName_With_Normal_Name_Trims_And_Returns_It()
    {
        GoogleSignInHandler.ResolveName("  Ada Lovelace  ", "ada@ubb.ro").Should().Be("Ada Lovelace");
    }

    [Fact]
    public void ResolveName_With_Overlong_Name_Truncates()
    {
        GoogleSignInHandler.ResolveName(new string('X', 250), "ada@ubb.ro").Should().Be(new string('X', 100));
    }

    [Fact]
    public void Given_NameOfExactlyTwoCharacters_When_ResolvingName_Then_KeepsTheName()
    {
        var name = GoogleSignInHandler.ResolveName("Al", "someuser@gmail.com");

        name.Should().Be("Al");
    }

    [Fact]
    public async Task Given_ExistingMember_When_Handling_Then_LooksItUpByEmailWithoutLoadingAll()
    {
        var (handler, fakes) = BuildHandler();
        var member = BuildMember();
        fakes.Members.Items[member.Id] = member;
        fakes.Verifier.ReturnPayload(GoogleSubject, "ada@ubb.ro", "Ada");

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        fakes.Members.GetByEmailCount.Should().Be(1);
        fakes.Members.GetAllCount.Should().Be(0);
        fakes.Members.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_UnknownEmailWhileOtherMembersExist_When_Handling_Then_CreatesANewMember()
    {
        var (handler, fakes) = BuildHandler();
        var other = BuildMember("ada@ubb.ro.ro");
        fakes.Members.Items[other.Id] = other;
        fakes.Verifier.ReturnPayload(GoogleSubject, "ada@ubb.ro", "Ada Pop");

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        fakes.Members.GetByEmailCount.Should().Be(1);
        fakes.Members.GetAllCount.Should().Be(0);
        fakes.Members.Items.Should().HaveCount(2);
        var created = fakes.Members.Items.Values.Single(m => m.Id != other.Id);
        created.Email.Value.Should().Be("ada@ubb.ro");
        result.Value.Token.Should().Be($"token-{created.Id}");
        fakes.UnitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_VerifierReturnsInvalidEmail_When_Handling_Then_DoesNotAskTheRepository()
    {
        var (handler, fakes) = BuildHandler();
        fakes.Verifier.ReturnPayload(GoogleSubject, "not-an-email", "Ada");

        var result = await handler.HandleAsync(new GoogleSignInCommand("token"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        fakes.Members.GetByEmailCount.Should().Be(0);
    }
}
