using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Members.UpdateMyTwoFactor;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Members.UpdateMyTwoFactor;

public class UpdateMyTwoFactorHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private static UpdateMyTwoFactorHandler BuildHandler(
        FakeMemberRepository repository,
        FakePasswordHasher hasher,
        FakeUnitOfWork unitOfWork) =>
        new(repository, hasher, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now));

    private static Member SeedStudent(FakeMemberRepository members, FakePasswordHasher hasher)
    {
        var member = Member.Register("Ada", "ada@ubb.ro", hasher.Hash("secret12"), Now).Value;
        members.Items[member.Id] = member;
        return member;
    }

    private static Member SeedAdmin(FakeMemberRepository members, FakePasswordHasher hasher)
    {
        var member = Member.Register("Root", "root@ubb.ro", hasher.Hash("secret12"), Now, MemberRole.Admin).Value;
        members.Items[member.Id] = member;
        return member;
    }

    [Fact]
    public async Task Given_UnknownMember_When_Handling_Then_ReturnsMemberNotFound()
    {
        var repository = new FakeMemberRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(repository, new FakePasswordHasher(), unitOfWork);
        var memberId = Guid.NewGuid();

        var result = await handler.HandleAsync(new UpdateMyTwoFactorCommand(memberId, true, "secret12"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Member.NotFound");
        result.Error.Message.Should().Be($"Member '{memberId}' was not found.");
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_MemberWithoutPasswordHash_When_Handling_Then_ReturnsInvalidCredentials()
    {
        var repository = new FakeMemberRepository();
        var member = Member.Create("Ada", "ada@ubb.ro", Now).Value;
        repository.Items[member.Id] = member;
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(repository, new FakePasswordHasher(), unitOfWork);

        var result = await handler.HandleAsync(new UpdateMyTwoFactorCommand(member.Id, true, "secret12"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.InvalidCredentials");
        result.Error.Message.Should().Be("The email or the password is wrong.");
        member.IsTwoFactorEnabled.Should().BeFalse();
        repository.UpdateCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_WrongCurrentPassword_When_Handling_Then_ReturnsInvalidCredentials()
    {
        var repository = new FakeMemberRepository();
        var hasher = new FakePasswordHasher();
        var member = SeedStudent(repository, hasher);
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(repository, hasher, unitOfWork);

        var result = await handler.HandleAsync(new UpdateMyTwoFactorCommand(member.Id, true, "wrong"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.InvalidCredentials");
        result.Error.Message.Should().Be("The email or the password is wrong.");
        member.IsTwoFactorEnabled.Should().BeFalse();
        repository.UpdateCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_RightPasswordAndEnabledTrue_When_Handling_Then_TurnsTwoFactorOn()
    {
        var repository = new FakeMemberRepository();
        var hasher = new FakePasswordHasher();
        var member = SeedStudent(repository, hasher);
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(repository, hasher, unitOfWork);

        var result = await handler.HandleAsync(new UpdateMyTwoFactorCommand(member.Id, true, "secret12"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(member.Id);
        member.IsTwoFactorEnabled.Should().BeTrue();
        member.IsTwoFactorRequired.Should().BeTrue();
        repository.UpdateCount.Should().Be(1);
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_StudentWithTwoFactorOn_When_HandlingWithEnabledFalse_Then_TurnsTwoFactorOff()
    {
        var repository = new FakeMemberRepository();
        var hasher = new FakePasswordHasher();
        var member = SeedStudent(repository, hasher);
        member.SetTwoFactorEnabled(true);
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(repository, hasher, unitOfWork);

        var result = await handler.HandleAsync(new UpdateMyTwoFactorCommand(member.Id, false, "secret12"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        member.IsTwoFactorEnabled.Should().BeFalse();
        member.IsTwoFactorRequired.Should().BeFalse();
        repository.UpdateCount.Should().Be(1);
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_Admin_When_HandlingWithEnabledFalse_Then_FlagIsOffButTwoFactorRequiredStaysTrue()
    {
        var repository = new FakeMemberRepository();
        var hasher = new FakePasswordHasher();
        var member = SeedAdmin(repository, hasher);
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(repository, hasher, unitOfWork);

        var result = await handler.HandleAsync(new UpdateMyTwoFactorCommand(member.Id, false, "secret12"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        member.IsTwoFactorEnabled.Should().BeFalse();
        member.IsTwoFactorRequired.Should().BeTrue();
        repository.UpdateCount.Should().Be(1);
        unitOfWork.SaveCount.Should().Be(1);
    }
}
