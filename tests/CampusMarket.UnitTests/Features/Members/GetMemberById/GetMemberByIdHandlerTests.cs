using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Members.GetMemberById;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Members.GetMemberById;

public class GetMemberByIdHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid OtherMemberId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid AdminId = new("33333333-3333-3333-3333-333333333333");

    private static (Member Member, FakeMemberRepository Repository, GetMemberByIdHandler Handler) Arrange()
    {
        var member = Member.Create("Ada", "ada@ubb.ro", Now).Value;
        var repository = new FakeMemberRepository();
        repository.Items[member.Id] = member;
        return (member, repository, new GetMemberByIdHandler(repository));
    }

    [Fact]
    public async Task Given_ExistingMember_When_Handling_Then_ReturnsResponseMatchingEntity()
    {
        var (member, repository, handler) = Arrange();
        var query = new GetMemberByIdQuery(member.Id, member.Id);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(member.Id);
        result.Value.Name.Should().Be(member.Name);
        result.Value.Email.Should().Be(member.Email.Value);
        result.Value.CreatedAt.Should().Be(member.CreatedAt);
        repository.Items.Should().ContainKey(member.Id);
    }

    [Fact]
    public async Task Given_ExistingMember_When_MemberThemselfAsks_Then_ReturnsEmail()
    {
        var (member, _, handler) = Arrange();

        var result = await handler.HandleAsync(new GetMemberByIdQuery(member.Id, member.Id, false), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Email.Should().Be("ada@ubb.ro");
    }

    [Fact]
    public async Task Given_ExistingMember_When_AdminAsks_Then_ReturnsEmail()
    {
        var (member, _, handler) = Arrange();

        var result = await handler.HandleAsync(new GetMemberByIdQuery(member.Id, AdminId, true), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Email.Should().Be("ada@ubb.ro");
    }

    [Fact]
    public async Task Given_ExistingMember_When_OtherMemberAsks_Then_EmailIsNullAndOtherFieldsAreReturned()
    {
        var (member, repository, handler) = Arrange();

        var result = await handler.HandleAsync(new GetMemberByIdQuery(member.Id, OtherMemberId, false), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new GetMemberByIdResponse(member.Id, "Ada", null, Now, null));
        repository.Items[member.Id].Email.Value.Should().Be("ada@ubb.ro");
    }

    [Fact]
    public async Task Given_ExistingMember_When_AnonymousAsks_Then_EmailIsNull()
    {
        var (member, _, handler) = Arrange();

        var result = await handler.HandleAsync(new GetMemberByIdQuery(member.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new GetMemberByIdResponse(member.Id, "Ada", null, Now, null));
    }

    [Fact]
    public async Task Given_UnknownId_When_Handling_Then_ReturnsNotFound()
    {
        var repository = new FakeMemberRepository();
        var handler = new GetMemberByIdHandler(repository);
        var unknownId = Guid.NewGuid();
        var query = new GetMemberByIdQuery(unknownId);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Member.NotFound");
        result.Error.Message.Should().Be($"Member '{unknownId}' was not found.");
    }

    [Fact]
    public async Task Given_UnknownId_When_AdminAsks_Then_ReturnsNotFound()
    {
        var handler = new GetMemberByIdHandler(new FakeMemberRepository());
        var unknownId = Guid.NewGuid();

        var result = await handler.HandleAsync(new GetMemberByIdQuery(unknownId, AdminId, true), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(Error.NotFound("Member.NotFound", $"Member '{unknownId}' was not found."));
    }
}
