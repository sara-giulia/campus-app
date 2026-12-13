using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Reviews;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Features.Members.DeleteMember;
using CampusMarket.Api.Features.Members.DeleteMyAvatar;
using CampusMarket.Api.Features.Members.GetAvatarFile;
using CampusMarket.Api.Features.Members.UploadMyAvatar;
using CampusMarket.Api.Features.Reviews.GetMemberReviews;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Logging;

namespace CampusMarket.UnitTests.Features.Members;

public class AvatarHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid OldAvatarId = new("44444444-4444-4444-4444-444444444444");
    // The first bytes of a PNG are all Photo.CheckImage reads.
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];

    private readonly FakeMemberRepository _members = new();
    private readonly FakePhotoStorage _storage = new();
    private readonly FakePhotoProcessor _processor = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeLogger<UploadMyAvatarHandler> _logger = new();

    private Member Seed(bool withAvatar = false)
    {
        var member = Member.Create("Ada", "ada@ubb.ro", Now).Value;
        if (withAvatar)
        {
            member.SetAvatar(OldAvatarId);
            _storage.Files[(member.Id, Member.AvatarFileName(OldAvatarId))] = [1];
            _storage.Files[(member.Id, Member.AvatarThumbnailFileName(OldAvatarId))] = [2];
        }

        _members.Items[member.Id] = member;
        return member;
    }

    private Task<Result<UploadMyAvatarResponse>> Upload(Guid memberId, byte[] content) =>
        new UploadMyAvatarHandler(_members, _processor, _storage, _unitOfWork, _logger)
            .HandleAsync(new UploadMyAvatarCommand(memberId, content), CancellationToken.None);

    private Task<Result<Guid>> Remove(Guid memberId) =>
        new DeleteMyAvatarHandler(_members, _storage, _unitOfWork)
            .HandleAsync(new DeleteMyAvatarCommand(memberId), CancellationToken.None);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Given_ValidImage_When_Uploading_Then_SavesImageAndThumbnailAndRemovesOldFiles(bool hadAvatar)
    {
        var member = Seed(hadAvatar);

        var result = await Upload(member.Id, Png);

        result.IsSuccess.Should().BeTrue();
        var avatarId = member.AvatarId!.Value;
        avatarId.Should().NotBe(OldAvatarId);
        result.Value.AvatarUrl.Should().Be($"/api/v1/members/{member.Id}/avatar/{avatarId}");
        _storage.Files.Keys.Should().BeEquivalentTo(new[]
        {
            (member.Id, $"avatar-{avatarId}.webp"),
            (member.Id, $"avatar-{avatarId}.thumb.webp")
        });
        _storage.Files[(member.Id, $"avatar-{avatarId}.webp")].Should().Equal(1, 2, 3, 4);
        _storage.Files[(member.Id, $"avatar-{avatarId}.thumb.webp")].Should().Equal(9, 9);
        _storage.ContentTypes.Values.Should().OnlyContain(t => t == "image/webp");
        _members.UpdateCount.Should().Be(1);
        _unitOfWork.SaveCount.Should().Be(1);
        _logger.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_UnknownMember_When_Uploading_Then_ReturnsNotFound()
    {
        var memberId = Guid.NewGuid();

        var result = await Upload(memberId, Png);

        result.Error.Should().Be(Error.NotFound("Member.NotFound", $"Member '{memberId}' was not found."));
        _storage.Files.Should().BeEmpty();
        _unitOfWork.SaveCount.Should().Be(0);
    }

    public static TheoryData<byte[], string> BadFiles => new()
    {
        { [], "Photo.Empty" },
        { "GIF89a"u8.ToArray(), "Photo.InvalidFormat" },
        { new byte[10 * 1024 * 1024 + 1], "Photo.TooLarge" }
    };

    [Theory]
    [MemberData(nameof(BadFiles))]
    public async Task Given_BadFile_When_Uploading_Then_FailsWithoutProcessing(byte[] content, string code)
    {
        var member = Seed();

        var result = await Upload(member.Id, content);

        result.Error.Code.Should().Be(code);
        _processor.CallCount.Should().Be(0);
        member.AvatarId.Should().BeNull();
        _unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ProcessorFailure_When_Uploading_Then_ReturnsItsErrorAndKeepsTheOldPicture()
    {
        var member = Seed(withAvatar: true);
        _processor.Result = Result<CampusMarket.Api.Domain.Photos.ProcessedPhoto>.Failure(
            Error.Validation("Photo.TooManyPixels", "Too big."));

        var result = await Upload(member.Id, Png);

        result.Error.Code.Should().Be("Photo.TooManyPixels");
        member.AvatarId.Should().Be(OldAvatarId);
        _storage.Files.Should().HaveCount(2);
        _unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_StorageFailure_When_Uploading_Then_ReturnsStorageFailedAndKeepsTheOldPicture()
    {
        var member = Seed(withAvatar: true);
        _storage.ThrowOnSave = new IOException("disk full");

        var result = await Upload(member.Id, Png);

        result.Error.Code.Should().Be("Photo.StorageFailed");
        member.AvatarId.Should().Be(OldAvatarId);
        _unitOfWork.SaveCount.Should().Be(0);
    }

    // xUnit1045: the rows are exception type names (serializable), the exception is built in the test.
    public static TheoryData<string> StorageFailures => new()
    {
        nameof(IOException),
        nameof(UnauthorizedAccessException)
    };

    private static Exception StorageFailure(string name) => name switch
    {
        nameof(IOException) => new IOException("disk full"),
        nameof(UnauthorizedAccessException) => new UnauthorizedAccessException("no write access"),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown storage failure.")
    };

    // The avatar id is the part of the file name the failed save was for: "avatar-<id>.webp".
    private static Guid AvatarIdOf(string fileName) => Guid.Parse(fileName["avatar-".Length..^".webp".Length]);

    [Theory]
    [MemberData(nameof(StorageFailures))]
    public async Task Given_StorageThrowsAFailedSave_When_Uploading_Then_ReturnsStorageFailedAndLogsAWarningWithTheAvatarId(
        string failureName)
    {
        var failure = StorageFailure(failureName);
        var member = Seed(withAvatar: true);
        _storage.ThrowOnSave = failure;

        var result = await Upload(member.Id, Png);

        result.Error.Should().Be(Error.Validation("Photo.StorageFailed", "The photo could not be saved. Try again later."));
        var attempt = _storage.SaveAttempts.Should().ContainSingle().Subject;
        attempt.ListingId.Should().Be(member.Id);
        var avatarId = AvatarIdOf(attempt.FileName);
        avatarId.Should().NotBe(OldAvatarId);
        _logger.Entries.Should().Equal(
            new FakeLogger<UploadMyAvatarHandler>.LogEntry(
                LogLevel.Warning, $"Avatar {avatarId} of member {member.Id} could not be stored"));
        member.AvatarId.Should().Be(OldAvatarId);
        _members.UpdateCount.Should().Be(0);
        _unitOfWork.SaveCount.Should().Be(0);
    }

    public static TheoryData<string> OtherExceptions => new()
    {
        nameof(InvalidOperationException),
        nameof(OperationCanceledException)
    };

    private static Exception OtherException(string name) => name switch
    {
        nameof(InvalidOperationException) => new InvalidOperationException("bug"),
        nameof(OperationCanceledException) => new OperationCanceledException(),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown exception.")
    };

    [Theory]
    [MemberData(nameof(OtherExceptions))]
    public async Task Given_StorageThrowsAnotherException_When_Uploading_Then_ItPropagatesWithoutLogging(string failureName)
    {
        var failure = OtherException(failureName);
        var member = Seed(withAvatar: true);
        _storage.ThrowOnSave = failure;

        var act = () => Upload(member.Id, Png);

        (await act.Should().ThrowAsync<Exception>()).Which.Should().BeSameAs(failure);
        _logger.Entries.Should().BeEmpty();
        member.AvatarId.Should().Be(OldAvatarId);
        _members.UpdateCount.Should().Be(0);
        _unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_Avatar_When_Removing_Then_ClearsItAndDeletesBothFiles()
    {
        var member = Seed(withAvatar: true);

        var result = await Remove(member.Id);

        result.Value.Should().Be(member.Id);
        member.AvatarId.Should().BeNull();
        _storage.Files.Should().BeEmpty();
        _unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_NoAvatar_When_Removing_Then_SucceedsWithoutSaving()
    {
        var member = Seed();

        var result = await Remove(member.Id);

        result.IsSuccess.Should().BeTrue();
        _unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_UnknownMember_When_Removing_Then_ReturnsNotFound()
    {
        var result = await Remove(Guid.NewGuid());

        result.Error.Code.Should().Be("Member.NotFound");
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public async Task Given_CurrentAvatar_When_GettingFile_Then_ReturnsItsStream(bool thumbnail, byte expected)
    {
        var member = Seed(withAvatar: true);

        var result = await new GetAvatarFileHandler(_members, _storage)
            .HandleAsync(new GetAvatarFileQuery(member.Id, OldAvatarId, thumbnail), CancellationToken.None);

        result.Value.ContentType.Should().Be("image/webp");
        result.Value.RedirectUrl.Should().BeNull();
        result.Value.Content!.ReadByte().Should().Be(expected);
    }

    [Fact]
    public async Task Given_PublicStorage_When_GettingFile_Then_ReturnsRedirect()
    {
        var member = Seed(withAvatar: true);
        _storage.PublicBaseUrl = "https://cdn.test";

        var result = await new GetAvatarFileHandler(_members, _storage)
            .HandleAsync(new GetAvatarFileQuery(member.Id, OldAvatarId), CancellationToken.None);

        result.Value.Content.Should().BeNull();
        result.Value.RedirectUrl.Should().Be($"https://cdn.test/{member.Id}/avatar-{OldAvatarId}.webp");
    }

    [Theory]
    [InlineData("unknownMember")]
    [InlineData("oldAvatar")]
    [InlineData("missingFile")]
    public async Task Given_NothingToServe_When_GettingFile_Then_ReturnsNotFound(string scenario)
    {
        var member = Seed(withAvatar: true);
        if (scenario == "missingFile")
            _storage.Files.Clear();
        var query = new GetAvatarFileQuery(
            scenario == "unknownMember" ? Guid.NewGuid() : member.Id,
            scenario == "oldAvatar" ? Guid.NewGuid() : OldAvatarId);

        var result = await new GetAvatarFileHandler(_members, _storage).HandleAsync(query, CancellationToken.None);

        result.Error.Code.Should().Be("Avatar.NotFound");
    }

    [Fact]
    public async Task Given_MemberWithAvatar_When_Deleted_Then_RemovesTheFiles()
    {
        var member = Seed(withAvatar: true);
        var handler = new DeleteMemberHandler(
            _members, new FakeAuditLogRepository(), _unitOfWork, new FixedTimeProvider(Now), _storage);

        await handler.HandleAsync(new DeleteMemberCommand(member.Id, member.Id, false), CancellationToken.None);

        _storage.Files.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ReviewerWithAvatar_When_GettingReviews_Then_ReturnsNameAndAvatarUrl()
    {
        var seller = Seed();
        var buyer = Member.Create("Ana", "ana@ubb.ro", Now).Value;
        buyer.SetAvatar(OldAvatarId);
        _members.Items[buyer.Id] = buyer;
        var listing = Listing.Create(new Listing.NewListing(seller.Id, "Manual POO", Category.Textbook, Condition.Good, 50m, Now)).Value;
        listing.Publish(Now.AddDays(30));
        var reservation = listing.Reserve(buyer.Id, Now).Value;
        listing.ConfirmSale(reservation.Id, Now);
        var reviews = new FakeReviewRepository();
        reviews.Items.Add(Review.Create(buyer.Id, listing, 5, null, Now).Value);

        var result = await new GetMemberReviewsHandler(_members, reviews)
            .HandleAsync(new GetMemberReviewsQuery(seller.Id), CancellationToken.None);

        var item = result.Value.Items.Should().ContainSingle().Subject;
        item.ReviewerName.Should().Be("Ana");
        item.ReviewerAvatarUrl.Should().Be($"/api/v1/members/{buyer.Id}/avatar/{OldAvatarId}");
    }
}
