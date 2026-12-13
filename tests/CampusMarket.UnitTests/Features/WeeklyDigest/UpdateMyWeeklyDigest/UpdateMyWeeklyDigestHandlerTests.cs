using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.WeeklyDigest.UpdateMyWeeklyDigest;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.WeeklyDigest.UpdateMyWeeklyDigest;

public class UpdateMyWeeklyDigestHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid UnknownId = new("44444444-4444-4444-4444-444444444444");

    private static UpdateMyWeeklyDigestHandler BuildHandler(FakeMemberRepository repository, FakeUnitOfWork? unitOfWork = null) =>
        new(repository, unitOfWork ?? new FakeUnitOfWork(), new FixedTimeProvider(Now));

    private static Member AddMember(FakeMemberRepository repository)
    {
        var member = Member.Create("Ana Pop", "ana@student.ro", Now.AddDays(-30)).Value;
        repository.Items[member.Id] = member;
        return member;
    }

    [Fact]
    public async Task Given_UnknownMember_When_Handling_Then_ReturnsNotFoundAndDoesNotSave()
    {
        var repository = new FakeMemberRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(repository, unitOfWork);

        var result = await handler.HandleAsync(new UpdateMyWeeklyDigestCommand(UnknownId, true), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Member.NotFound");
        result.Error.Message.Should().Be($"Member '{UnknownId}' was not found.");
        repository.UpdateCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_DigestOff_When_TurningItOn_Then_StartsPeriodNowAndSavesOnce()
    {
        var repository = new FakeMemberRepository();
        var member = AddMember(repository);
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(repository, unitOfWork);

        var result = await handler.HandleAsync(new UpdateMyWeeklyDigestCommand(member.Id, true), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(member.Id);
        member.IsWeeklyDigestEnabled.Should().BeTrue();
        member.DigestPeriodStart.Should().Be(Now);
        repository.UpdateCount.Should().Be(1);
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_DigestOn_When_TurningItOff_Then_ClearsPeriodAndSavesOnce()
    {
        var repository = new FakeMemberRepository();
        var member = AddMember(repository);
        member.SetWeeklyDigest(true, Now.AddDays(-3));
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(repository, unitOfWork);

        var result = await handler.HandleAsync(new UpdateMyWeeklyDigestCommand(member.Id, false), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(member.Id);
        member.IsWeeklyDigestEnabled.Should().BeFalse();
        member.DigestPeriodStart.Should().BeNull();
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_DigestAlreadyOn_When_TurningItOn_Then_KeepsTheStartAndStillSavesOnce()
    {
        var repository = new FakeMemberRepository();
        var member = AddMember(repository);
        member.SetWeeklyDigest(true, Now.AddDays(-3));
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(repository, unitOfWork);

        var result = await handler.HandleAsync(new UpdateMyWeeklyDigestCommand(member.Id, true), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(member.Id);
        member.DigestPeriodStart.Should().Be(Now.AddDays(-3));
        repository.UpdateCount.Should().Be(1);
        unitOfWork.SaveCount.Should().Be(1);
    }
}
