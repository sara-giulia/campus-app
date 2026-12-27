using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.Login;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Auth.Login;

public class LoginHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private static LoginHandler BuildHandler(
        FakeMemberRepository repository,
        FakePasswordHasher? hasher = null,
        FakeTokenService? tokenService = null,
        FakeRefreshTokenRepository? refreshTokens = null,
        FakeUnitOfWork? unitOfWork = null) =>
        new(
            repository,
            hasher ?? new FakePasswordHasher(),
            tokenService ?? new FakeTokenService(),
            refreshTokens ?? new FakeRefreshTokenRepository(),
            new FakeTwoFactorChallengeRepository(),
            new FakeEmailSender(),
            new FakeAuditLogRepository(),
            unitOfWork ?? new FakeUnitOfWork(),
            new FixedTimeProvider(Now),
            Options.Create(new LockoutOptions()));

    private static Member BuildRegisteredMember(string email = "ada@ubb.ro", string password = "secret12") =>
        Member.Register("Ada", email, new FakePasswordHasher().Hash(password), Now).Value;

    [Fact]
    public async Task Given_ValidCredentials_When_Handling_Then_ReturnsTokenAndExpiresAt()
    {
        var member = BuildRegisteredMember();
        var repository = new FakeMemberRepository();
        repository.Items[member.Id] = member;
        var hasher = new FakePasswordHasher();
        var tokenService = new FakeTokenService();
        var handler = BuildHandler(repository, hasher: hasher, tokenService: tokenService);
        var command = new LoginCommand("ada@ubb.ro", "secret12");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Token.Should().Be($"token-{member.Id}");
        result.Value.ExpiresAt.Should().Be(FakeTokenService.ExpiresAt);
        tokenService.LastMember.Should().BeSameAs(member);
    }

    [Fact]
    public async Task Given_EmailCasedDifferently_When_Handling_Then_ReturnsToken()
    {
        var member = BuildRegisteredMember();
        var repository = new FakeMemberRepository();
        repository.Items[member.Id] = member;
        var handler = BuildHandler(repository);
        var command = new LoginCommand("  ADA@UBB.RO  ", "secret12");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    public async Task Given_InvalidEmailFormat_When_Handling_Then_ReturnsInvalidCredentials(string email)
    {
        var repository = new FakeMemberRepository();
        var handler = BuildHandler(repository);
        var command = new LoginCommand(email, "secret12");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.InvalidCredentials");
        result.Error.Message.Should().Be("The email or the password is wrong.");
    }

    [Fact]
    public async Task Given_EmptyPassword_When_Handling_Then_ReturnsInvalidCredentials()
    {
        var repository = new FakeMemberRepository();
        var handler = BuildHandler(repository);
        var command = new LoginCommand("ada@ubb.ro", "");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.InvalidCredentials");
        result.Error.Message.Should().Be("The email or the password is wrong.");
    }

    [Fact]
    public async Task Given_UnknownEmail_When_Handling_Then_ReturnsInvalidCredentials()
    {
        var repository = new FakeMemberRepository();
        var handler = BuildHandler(repository);
        var command = new LoginCommand("ghost@ubb.ro", "secret12");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.InvalidCredentials");
        result.Error.Message.Should().Be("The email or the password is wrong.");
    }

    [Fact]
    public async Task Given_MemberWithoutPasswordHash_When_Handling_Then_ReturnsInvalidCredentials()
    {
        var member = Member.Create("Ada", "ada@ubb.ro", Now).Value;
        var repository = new FakeMemberRepository();
        repository.Items[member.Id] = member;
        var handler = BuildHandler(repository);
        var command = new LoginCommand("ada@ubb.ro", "secret12");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.InvalidCredentials");
        result.Error.Message.Should().Be("The email or the password is wrong.");
    }

    [Fact]
    public async Task Given_WrongPassword_When_Handling_Then_ReturnsInvalidCredentials()
    {
        var member = BuildRegisteredMember();
        var repository = new FakeMemberRepository();
        repository.Items[member.Id] = member;
        var tokenService = new FakeTokenService();
        var handler = BuildHandler(repository, tokenService: tokenService);
        var command = new LoginCommand("ada@ubb.ro", "wrong-password");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.InvalidCredentials");
        result.Error.Message.Should().Be("The email or the password is wrong.");
        tokenService.LastMember.Should().BeNull();
    }

    [Fact]
    public async Task Given_StoredMemberWithPassword_When_HandlingWithEmptyPassword_Then_ReturnsInvalidCredentialsWithoutCallingVerify()
    {
        var member = BuildRegisteredMember();
        var repository = new FakeMemberRepository();
        repository.Items[member.Id] = member;
        var hasher = new FakePasswordHasher();
        var handler = BuildHandler(repository, hasher: hasher);
        var command = new LoginCommand("ada@ubb.ro", "");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.InvalidCredentials");
        result.Error.Message.Should().Be("The email or the password is wrong.");
        hasher.VerifyCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ValidCredentials_When_Handling_Then_StoresOneRefreshTokenAndSavesOnce()
    {
        var member = BuildRegisteredMember();
        var repository = new FakeMemberRepository();
        repository.Items[member.Id] = member;
        var refreshTokens = new FakeRefreshTokenRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(repository, refreshTokens: refreshTokens, unitOfWork: unitOfWork);
        var command = new LoginCommand("ada@ubb.ro", "secret12");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.RefreshToken.Should().Be("refresh-1");
        refreshTokens.Items.Should().ContainSingle();
        var stored = refreshTokens.Items.Values.Single();
        stored.MemberId.Should().Be(member.Id);
        stored.TokenHash.Should().Be(RefreshToken.Hash("refresh-1"));
        stored.CreatedAt.Should().Be(Now);
        stored.ExpiresAt.Should().Be(Now.AddDays(7));
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_WrongPassword_When_Handling_Then_StoresNoRefreshTokenAndSavesTheFailure()
    {
        var member = BuildRegisteredMember();
        var repository = new FakeMemberRepository();
        repository.Items[member.Id] = member;
        var tokenService = new FakeTokenService();
        var refreshTokens = new FakeRefreshTokenRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(repository, tokenService: tokenService, refreshTokens: refreshTokens, unitOfWork: unitOfWork);
        var command = new LoginCommand("ada@ubb.ro", "wrong-password");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.InvalidCredentials");
        result.Error.Message.Should().Be("The email or the password is wrong.");
        refreshTokens.Items.Should().BeEmpty();
        tokenService.RefreshTokenCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_ValidCredentials_When_Handling_Then_LooksTheMemberUpByEmailWithoutLoadingAll()
    {
        var member = BuildRegisteredMember();
        var repository = new FakeMemberRepository();
        repository.Items[member.Id] = member;
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(new LoginCommand("ada@ubb.ro", "secret12"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.GetByEmailCount.Should().Be(1);
        repository.GetAllCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_UnknownEmailWhileOtherMembersExist_When_Handling_Then_ReturnsInvalidCredentialsAndSavesNothing()
    {
        var member = BuildRegisteredMember("ada@ubb.ro.ro");
        var repository = new FakeMemberRepository();
        repository.Items[member.Id] = member;
        var hasher = new FakePasswordHasher();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(repository, hasher: hasher, unitOfWork: unitOfWork);

        var result = await handler.HandleAsync(new LoginCommand("ada@ubb.ro", "secret12"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(Error.Validation("Auth.InvalidCredentials", "The email or the password is wrong."));
        repository.GetByEmailCount.Should().Be(1);
        repository.GetAllCount.Should().Be(0);
        repository.UpdateCount.Should().Be(0);
        hasher.VerifyCount.Should().Be(0);
        member.FailedLoginCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_InvalidEmailFormat_When_Handling_Then_DoesNotAskTheRepository()
    {
        var repository = new FakeMemberRepository();
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(new LoginCommand("not-an-email", "secret12"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.InvalidCredentials");
        repository.GetByEmailCount.Should().Be(0);
    }
}
