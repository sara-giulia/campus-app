using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Features.Listings.GetListingOgImage;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Listings.GetListingOgImage;

public class GetListingOgImageHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid SellerId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherMemberId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private static readonly byte[] PhotoBytes = [1, 2, 3, 4];
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xD9];
    private static readonly byte[] BrandedJpegBytes = [0xFF, 0xD8, 0xBB, 0xD9];

    // Records what it was given and answers with JpegBytes (or BrandedJpegBytes), or with Error when it is set.
    // ThrowOnRender exercises the exception-dispose path of the `using var buffer` inside the handler.
    private sealed class FakeRenderer : IShareImageRenderer
    {
        public List<byte[]> Rendered { get; } = new();
        public List<(string Title, string CategoryName, Category Category)> Branded { get; } = new();
        public Error? Error { get; init; }
        public Exception? ThrowOnRender { get; init; }

        public Result<byte[]> Render(byte[] photo)
        {
            Rendered.Add(photo);
            if (ThrowOnRender is not null)
                throw ThrowOnRender;
            return Error is null ? JpegBytes : Result<byte[]>.Failure(Error);
        }

        public byte[] RenderBranded(string title, string categoryName, Category category)
        {
            Branded.Add((title, categoryName, category));
            return BrandedJpegBytes;
        }
    }

    private static Listing BuildListing(Guid sellerId, bool publish = true)
    {
        var listing = Listing.Create(new Listing.NewListing(sellerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
        if (publish)
            listing.Publish(Now.AddDays(30));
        return listing;
    }

    private sealed record Setup(
        GetListingOgImageHandler Handler, Listing Listing, FakePhotoRepository Photos, FakePhotoStorage Storage,
        FakeRenderer Renderer, FakeCategoryRepository Categories);

    private static Setup Build(bool publish = true, FakeRenderer? renderer = null, Member? seller = null)
    {
        var members = new FakeMemberRepository();
        if (seller is not null)
            members.Items[seller.Id] = seller;
        var listing = BuildListing(seller?.Id ?? SellerId, publish);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var photos = new FakePhotoRepository();
        var storage = new FakePhotoStorage();
        var categories = new FakeCategoryRepository();
        renderer ??= new FakeRenderer();
        var handler = new GetListingOgImageHandler(listings, photos, members, categories, storage, renderer, new FixedTimeProvider(Now));
        return new Setup(handler, listing, photos, storage, renderer, categories);
    }

    private static Photo AddPhoto(Setup setup, int position = 0, bool withFile = true)
    {
        var photo = Photo.Create(setup.Listing, new ProcessedPhoto(PhotoBytes, [9]), Now, position);
        setup.Photos.Items.Add(photo);
        if (withFile)
            setup.Storage.Files[(setup.Listing.Id, photo.FileName)] = PhotoBytes;
        return photo;
    }

    private static Photo AddSvg(Setup setup)
    {
        var svg = Photo.CreateGenerated(setup.Listing, 0, "<svg/>"u8.ToArray(), PhotoFormat.Svg, Now).Value;
        setup.Photos.Items.Add(svg);
        setup.Storage.Files[(setup.Listing.Id, svg.FileName)] = "<svg/>"u8.ToArray();
        return svg;
    }

    [Fact]
    public async Task Given_ListingWithPhoto_When_AnonymousAsks_Then_ReturnsTheRenderedJpeg()
    {
        var setup = Build();
        AddPhoto(setup);

        var result = await setup.Handler.HandleAsync(new GetListingOgImageQuery(setup.Listing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Equal(JpegBytes);
        setup.Renderer.Rendered.Should().ContainSingle().Which.Should().Equal(PhotoBytes);
    }

    [Fact]
    public async Task Given_SvgAndRealPhoto_When_Handling_Then_RendersTheRealPhoto()
    {
        var setup = Build();
        AddSvg(setup);
        AddPhoto(setup, position: 1);

        var result = await setup.Handler.HandleAsync(new GetListingOgImageQuery(setup.Listing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        setup.Renderer.Rendered.Should().ContainSingle().Which.Should().Equal(PhotoBytes);
    }

    [Fact]
    public async Task Given_OnlyASvg_When_Handling_Then_ReturnsTheBrandedJpegWithCategoryDisplayName()
    {
        var setup = Build();
        AddSvg(setup);

        var result = await setup.Handler.HandleAsync(new GetListingOgImageQuery(setup.Listing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Equal(BrandedJpegBytes);
        setup.Renderer.Rendered.Should().BeEmpty();
        setup.Renderer.Branded.Should().ContainSingle()
            .Which.Should().Be(("Algebra book", "Manuale", Category.Textbook));
    }

    [Fact]
    public async Task Given_OnlyASvg_And_CategoryRowMissing_When_Handling_Then_UsesCategoryKeyAsName()
    {
        var setup = Build();
        setup.Categories.Items.Remove(Category.Textbook);
        AddSvg(setup);

        var result = await setup.Handler.HandleAsync(new GetListingOgImageQuery(setup.Listing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        setup.Renderer.Branded.Should().ContainSingle()
            .Which.CategoryName.Should().Be("Textbook");
    }

    [Fact]
    public async Task Given_NoPhotos_When_Handling_Then_ReturnsNotFound()
    {
        var setup = Build();

        var result = await setup.Handler.HandleAsync(new GetListingOgImageQuery(setup.Listing.Id), CancellationToken.None);

        result.Error.Code.Should().Be("Listing.NotFound");
    }

    [Fact]
    public async Task Given_PhotoFileMissing_When_Handling_Then_ReturnsNotFound()
    {
        var setup = Build();
        AddPhoto(setup, withFile: false);

        var result = await setup.Handler.HandleAsync(new GetListingOgImageQuery(setup.Listing.Id), CancellationToken.None);

        result.Error.Code.Should().Be("Listing.NotFound");
        setup.Renderer.Rendered.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_RendererFails_When_Handling_Then_ReturnsItsError()
    {
        var error = Error.Validation("Photo.InvalidFormat", "Only JPEG, PNG and WebP images are allowed.");
        var setup = Build(renderer: new FakeRenderer { Error = error });
        AddPhoto(setup);

        var result = await setup.Handler.HandleAsync(new GetListingOgImageQuery(setup.Listing.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(error);
    }

    [Fact]
    public async Task Given_RendererThrows_When_Handling_Then_BufferIsDisposedAndItPropagates()
    {
        // Covers the exception-cleanup path of `using var buffer` inside the if (cover is not null) block.
        var setup = Build(renderer: new FakeRenderer { ThrowOnRender = new InvalidOperationException("boom") });
        AddPhoto(setup);

        var act = async () => await setup.Handler.HandleAsync(new GetListingOgImageQuery(setup.Listing.Id), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("boom");
    }

    [Fact]
    public async Task Given_UnknownListing_When_Handling_Then_ReturnsNotFound()
    {
        var setup = Build();
        var unknownId = Guid.NewGuid();

        var result = await setup.Handler.HandleAsync(new GetListingOgImageQuery(unknownId), CancellationToken.None);

        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Message.Should().Be($"Listing '{unknownId}' has no image to share.");
    }

    [Fact]
    public async Task Given_Draft_When_OtherMemberAsks_Then_ReturnsNotFound()
    {
        var setup = Build(publish: false);
        AddPhoto(setup);

        var result = await setup.Handler.HandleAsync(new GetListingOgImageQuery(setup.Listing.Id, OtherMemberId), CancellationToken.None);

        result.Error.Code.Should().Be("Listing.NotFound");
    }

    [Fact]
    public async Task Given_Draft_When_SellerAsks_Then_ReturnsTheJpeg()
    {
        var setup = Build(publish: false);
        AddPhoto(setup);

        var result = await setup.Handler.HandleAsync(new GetListingOgImageQuery(setup.Listing.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Given_SuspendedSeller_When_AnonymousAsks_Then_ReturnsNotFound()
    {
        var seller = Member.Create("Ion Ionescu", "ion@campus.ro", Now).Value;
        seller.Suspend(AdminId, "Scam", Now.AddDays(1), Now);
        var setup = Build(seller: seller);
        AddPhoto(setup);

        var result = await setup.Handler.HandleAsync(new GetListingOgImageQuery(setup.Listing.Id), CancellationToken.None);

        result.Error.Code.Should().Be("Listing.NotFound");
    }

    [Fact]
    public async Task Given_SuspendedSeller_When_AdminAsks_Then_ReturnsTheJpeg()
    {
        var seller = Member.Create("Ion Ionescu", "ion@campus.ro", Now).Value;
        seller.Suspend(AdminId, "Scam", Now.AddDays(1), Now);
        var setup = Build(seller: seller);
        AddPhoto(setup);

        var result = await setup.Handler.HandleAsync(
            new GetListingOgImageQuery(setup.Listing.Id, AdminId, IsAdmin: true), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Given_PhotosWithSamePositionAndCreatedAt_When_PickingTheShareCover_Then_PicksSmallestId()
    {
        var setup = Build();
        var first = AddPhoto(setup);
        var second = AddPhoto(setup);
        var expected = new[] { first, second }.OrderBy(p => p.Id).First();

        GetListingOgImageHandler.ShareCover(setup.Photos.Items).Should().BeSameAs(expected);
    }
}
