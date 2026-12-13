using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Domain.Reports;
using CampusMarket.Api.Features.Photos.GenerateListingImage;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Photos.GenerateListingImage;

public class GenerateListingImageHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid SellerId = new("11111111-1111-1111-1111-111111111111");

    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] ThumbnailBytes = [9, 9];

    private static readonly IOptions<ImageGenerationOptions> SvgOptions = Options.Create(new ImageGenerationOptions());

    private static Listing BuildDraftListing() =>
        Listing.Create(new Listing.NewListing(SellerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now, "Second edition")).Value;

    private static Listing BuildActiveListing()
    {
        var listing = BuildDraftListing();
        listing.Publish(Now.AddDays(30));
        return listing;
    }

    private static GenerateListingImageHandler BuildHandler(
        FakeListingRepository listings,
        FakePhotoRepository photos,
        FakeCategoryRepository categories,
        FakeImageGenerator generator,
        FakePhotoStorage storage,
        FakeUnitOfWork unitOfWork) =>
        new(listings, photos, categories, new FakeReportRepository(), generator, new FakeFallbackImageGenerator(),
            new FakePhotoProcessor(), storage, unitOfWork, SvgOptions, new DailyImageLimit(SvgOptions),
            new FixedTimeProvider(Now));

    [Fact]
    public async Task Given_UnknownListing_When_Handling_Then_ReturnsNotFoundAndDoesNotGenerate()
    {
        var listingId = Guid.NewGuid();
        var photos = new FakePhotoRepository();
        var generator = new FakeImageGenerator();
        var storage = new FakePhotoStorage();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(new FakeListingRepository(), photos, new FakeCategoryRepository(), generator, storage, unitOfWork);

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listingId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Listing.NotFound");
        result.Error.Message.Should().Be($"Listing '{listingId}' was not found.");
        generator.Prompts.Should().BeEmpty();
        photos.Items.Should().BeEmpty();
        storage.Files.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_DraftListing_When_Handling_Then_ReturnsListingNotActiveAndDoesNotGenerate()
    {
        var listing = BuildDraftListing();
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var photos = new FakePhotoRepository();
        var generator = new FakeImageGenerator();
        var storage = new FakePhotoStorage();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(listings, photos, new FakeCategoryRepository(), generator, storage, unitOfWork);

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Photo.ListingNotActive");
        result.Error.Message.Should().Be("Only an active listing gets a generated image.");
        generator.Prompts.Should().BeEmpty();
        photos.Items.Should().BeEmpty();
        storage.Files.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ListingWithPhoto_When_Handling_Then_ReturnsListingHasPhotosAndDoesNotGenerate()
    {
        var listing = BuildActiveListing();
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var photos = new FakePhotoRepository();
        var existing = Photo.Create(listing, new ProcessedPhoto(PngBytes, ThumbnailBytes), Now);
        photos.Items.Add(existing);
        var generator = new FakeImageGenerator();
        var storage = new FakePhotoStorage();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(listings, photos, new FakeCategoryRepository(), generator, storage, unitOfWork);

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("Photo.ListingHasPhotos");
        result.Error.Message.Should().Be("The listing already has a photo.");
        generator.Prompts.Should().BeEmpty();
        photos.Items.Should().Equal(existing);
        storage.Files.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ActiveListingWithoutPhotos_When_Handling_Then_GeneratesSavesFileAndPhotoAndCommitsOnce()
    {
        var listing = BuildActiveListing();
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var photos = new FakePhotoRepository();
        var generator = new FakeImageGenerator();
        var storage = new FakePhotoStorage();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(listings, photos, new FakeCategoryRepository(), generator, storage, unitOfWork);

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        generator.Prompts.Should().Equal(new ImagePrompt("Algebra book", "Second edition", Category.Textbook, "Manuale"));
        photos.Items.Should().ContainSingle();
        var photo = photos.Items[0];
        photo.IsGenerated.Should().BeTrue();
        photo.ListingId.Should().Be(listing.Id);
        photo.FileName.Should().Be($"{photo.Id}{PhotoFormat.Svg.Extension}");
        storage.Files.Should().ContainSingle();
        storage.Files[(listing.Id, photo.FileName)].Should().Equal(FakeImageGenerator.DefaultSvg);
        storage.ContentTypes[(listing.Id, photo.FileName)].Should().Be(PhotoFormat.Svg.ContentType);
        unitOfWork.SaveCount.Should().Be(1);
        result.Value.Id.Should().Be(photo.Id);
        result.Value.ListingId.Should().Be(listing.Id);
        result.Value.Url.Should().Be($"/api/v1/photos/{photo.Id}");
        result.Value.ThumbnailUrl.Should().Be($"/api/v1/photos/{photo.Id}");
        result.Value.ContentType.Should().Be(PhotoFormat.Svg.ContentType);
        result.Value.SizeBytes.Should().Be(FakeImageGenerator.DefaultSvg.Length);
        result.Value.CreatedAt.Should().Be(Now);
        result.Value.IsGenerated.Should().BeTrue();
    }

    [Fact]
    public async Task Given_NoCategoryRow_When_Handling_Then_PromptUsesEnumName()
    {
        var listing = BuildActiveListing();
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var categories = new FakeCategoryRepository();
        categories.Items.Remove(Category.Textbook);
        var generator = new FakeImageGenerator();
        var handler = BuildHandler(
            listings, new FakePhotoRepository(), categories, generator, new FakePhotoStorage(), new FakeUnitOfWork());

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        generator.Prompts.Should().ContainSingle();
        generator.Prompts[0].CategoryName.Should().Be(nameof(Category.Textbook));
    }

    [Fact]
    public async Task Given_GeneratorReturnsEmptyImage_When_Handling_Then_ReturnsEmptyAndSavesNothing()
    {
        var listing = BuildActiveListing();
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var photos = new FakePhotoRepository();
        var generator = new FakeImageGenerator { Image = new GeneratedImage(Array.Empty<byte>(), PhotoFormat.Svg) };
        var storage = new FakePhotoStorage();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(listings, photos, new FakeCategoryRepository(), generator, storage, unitOfWork);

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Photo.Empty");
        result.Error.Message.Should().Be("No file was sent.");
        generator.Prompts.Should().ContainSingle();
        photos.Items.Should().BeEmpty();
        storage.Files.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] ProcessedImage = [1, 2, 3, 4];
    private static readonly byte[] ProcessedThumbnail = [9, 9];

    private static IOptions<ImageGenerationOptions> CloudflareOptions(int dailyLimit) =>
        Options.Create(new ImageGenerationOptions
        {
            Provider = ImageGenerationOptions.CloudflareProvider,
            DailyLimit = dailyLimit
        });

    private static FakeImageGenerator BuildJpegGenerator() =>
        new() { Image = new GeneratedImage(JpegBytes, PhotoFormat.Jpeg) };

    private static FakeListingRepository BuildListings(params Listing[] items)
    {
        var listings = new FakeListingRepository();
        foreach (var listing in items)
            listings.Items[listing.Id] = listing;
        return listings;
    }

    private static Photo BuildModelImage(DateTimeOffset createdAt) =>
        Photo.CreateGenerated(BuildActiveListing(), 0, new ProcessedPhoto(ProcessedImage, ProcessedThumbnail), createdAt).Value;

    private static GenerateListingImageHandler BuildHandler(
        FakeListingRepository listings,
        FakePhotoRepository photos,
        FakeReportRepository reports,
        FakeImageGenerator generator,
        FakeFallbackImageGenerator fallback,
        FakePhotoProcessor processor,
        FakePhotoStorage storage,
        FakeUnitOfWork unitOfWork,
        IOptions<ImageGenerationOptions> options,
        DailyImageLimit dailyLimit,
        TimeProvider timeProvider) =>
        new(listings, photos, new FakeCategoryRepository(), reports, generator, fallback, processor, storage, unitOfWork,
            options, dailyLimit, timeProvider);

    private static GenerateListingImageHandler BuildHandler(
        FakeListingRepository listings,
        FakePhotoRepository photos,
        FakeImageGenerator generator,
        FakeFallbackImageGenerator fallback,
        IOptions<ImageGenerationOptions> options,
        TimeProvider timeProvider) =>
        BuildHandler(listings, photos, new FakeReportRepository(), generator, fallback, new FakePhotoProcessor(),
            new FakePhotoStorage(), new FakeUnitOfWork(), options, new DailyImageLimit(options), timeProvider);

    // Cloudflare with a limit of 2 and the clock at Now, so the model is called.
    private static GenerateListingImageHandler BuildModelHandler(
        Listing listing,
        FakePhotoRepository photos,
        FakeImageGenerator generator,
        FakeFallbackImageGenerator fallback,
        FakePhotoProcessor processor,
        FakePhotoStorage storage,
        FakeUnitOfWork unitOfWork)
    {
        var options = CloudflareOptions(2);
        return BuildHandler(BuildListings(listing), photos, new FakeReportRepository(), generator, fallback, processor,
            storage, unitOfWork, options, new DailyImageLimit(options), new FixedTimeProvider(Now));
    }

    [Fact]
    public async Task Given_SvgProvider_When_Handling_Then_CallsGeneratorAndNeverReadsTheModelImageCount()
    {
        var listing = BuildActiveListing();
        var photos = new FakePhotoRepository();
        var generator = new FakeImageGenerator();
        var fallback = new FakeFallbackImageGenerator();
        var handler = BuildHandler(BuildListings(listing), photos, generator, fallback, SvgOptions, new FixedTimeProvider(Now));

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        generator.Prompts.Should().ContainSingle();
        fallback.Prompts.Should().BeEmpty();
        photos.CountModelImagesCalls.Should().Be(0);
    }

    [Fact]
    public async Task Given_CloudflareWithLimitTwo_When_HandlingThreeListings_Then_TwoGoToGeneratorAndTheThirdToFallback()
    {
        var first = BuildActiveListing();
        var second = BuildActiveListing();
        var third = BuildActiveListing();
        var generator = new FakeImageGenerator();
        var fallback = new FakeFallbackImageGenerator();
        var handler = BuildHandler(
            BuildListings(first, second, third), new FakePhotoRepository(), generator, fallback, CloudflareOptions(2),
            new FixedTimeProvider(Now));

        await handler.HandleAsync(new GenerateListingImageCommand(first.Id), CancellationToken.None);
        await handler.HandleAsync(new GenerateListingImageCommand(second.Id), CancellationToken.None);
        var result = await handler.HandleAsync(new GenerateListingImageCommand(third.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        generator.Prompts.Should().HaveCount(2);
        fallback.Prompts.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_TwoModelImagesMadeTodayAndLimitTwo_When_Handling_Then_UsesFallbackAtOnce()
    {
        var listing = BuildActiveListing();
        var photos = new FakePhotoRepository();
        photos.Items.Add(BuildModelImage(Now.AddHours(-1)));
        photos.Items.Add(BuildModelImage(Now.AddHours(-2)));
        var generator = new FakeImageGenerator();
        var fallback = new FakeFallbackImageGenerator();
        var handler = BuildHandler(BuildListings(listing), photos, generator, fallback, CloudflareOptions(2), new FixedTimeProvider(Now));

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        generator.Prompts.Should().BeEmpty();
        fallback.Prompts.Should().ContainSingle();
        photos.CountModelImagesCalls.Should().Be(1);
    }

    [Fact]
    public async Task Given_TwoModelImagesMadeYesterdayAndLimitTwo_When_Handling_Then_UsesGenerator()
    {
        var listing = BuildActiveListing();
        var photos = new FakePhotoRepository();
        photos.Items.Add(BuildModelImage(Now.AddDays(-1)));
        photos.Items.Add(BuildModelImage(Now.AddDays(-1)));
        var generator = new FakeImageGenerator();
        var fallback = new FakeFallbackImageGenerator();
        var handler = BuildHandler(BuildListings(listing), photos, generator, fallback, CloudflareOptions(2), new FixedTimeProvider(Now));

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        generator.Prompts.Should().ContainSingle();
        fallback.Prompts.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_LimitReachedToday_When_DayChangesPastMidnightUtc_Then_UsesGeneratorAgain()
    {
        var first = BuildActiveListing();
        var second = BuildActiveListing();
        var third = BuildActiveListing();
        var photos = new FakePhotoRepository();
        var generator = new FakeImageGenerator();
        var fallback = new FakeFallbackImageGenerator();
        var clock = new MovableTimeProvider(Now);
        var handler = BuildHandler(BuildListings(first, second, third), photos, generator, fallback, CloudflareOptions(1), clock);
        await handler.HandleAsync(new GenerateListingImageCommand(first.Id), CancellationToken.None);
        await handler.HandleAsync(new GenerateListingImageCommand(second.Id), CancellationToken.None);
        clock.Now = new DateTimeOffset(2026, 1, 2, 0, 30, 0, TimeSpan.Zero);

        var result = await handler.HandleAsync(new GenerateListingImageCommand(third.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        generator.Prompts.Should().HaveCount(2);
        generator.Prompts[1].Title.Should().Be(third.Title);
        fallback.Prompts.Should().ContainSingle();
        photos.CountModelImagesCalls.Should().Be(2);
    }

    [Fact]
    public async Task Given_TwoCallsOnTheSameDay_When_Handling_Then_ReadsTheModelImageCountOnce()
    {
        var first = BuildActiveListing();
        var second = BuildActiveListing();
        var photos = new FakePhotoRepository();
        var handler = BuildHandler(
            BuildListings(first, second), photos, new FakeImageGenerator(), new FakeFallbackImageGenerator(),
            CloudflareOptions(5), new FixedTimeProvider(Now));
        await handler.HandleAsync(new GenerateListingImageCommand(first.Id), CancellationToken.None);

        var result = await handler.HandleAsync(new GenerateListingImageCommand(second.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        photos.CountModelImagesCalls.Should().Be(1);
    }

    [Fact]
    public async Task Given_LimitZero_When_Handling_Then_UsesFallbackAndNeverTheGenerator()
    {
        var listing = BuildActiveListing();
        var photos = new FakePhotoRepository();
        var generator = new FakeImageGenerator();
        var fallback = new FakeFallbackImageGenerator();
        var storage = new FakePhotoStorage();
        var options = CloudflareOptions(0);
        var handler = BuildHandler(
            BuildListings(listing), photos, new FakeReportRepository(), generator, fallback, new FakePhotoProcessor(), storage,
            new FakeUnitOfWork(), options, new DailyImageLimit(options), new FixedTimeProvider(Now));

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        generator.Prompts.Should().BeEmpty();
        fallback.Prompts.Should().Equal(new ImagePrompt("Algebra book", "Second edition", Category.Textbook, "Manuale"));
        storage.Files[(listing.Id, photos.Items[0].FileName)].Should().Equal(FakeFallbackImageGenerator.DefaultSvg);
    }

    [Fact]
    public async Task Given_ListingFlaggedAsSpam_When_Handling_Then_ReturnsFlaggedAsSpamAndMakesNothing()
    {
        var listing = BuildActiveListing();
        var photos = new FakePhotoRepository();
        var reports = new FakeReportRepository();
        reports.Items.Add(Report.CreateAutomatic(listing.Id, 0.9, Now));
        var generator = new FakeImageGenerator();
        var fallback = new FakeFallbackImageGenerator();
        var processor = new FakePhotoProcessor();
        var storage = new FakePhotoStorage();
        var unitOfWork = new FakeUnitOfWork();
        var options = CloudflareOptions(2);
        var dailyLimit = new DailyImageLimit(options);
        var handler = BuildHandler(
            BuildListings(listing), photos, reports, generator, fallback, processor, storage, unitOfWork, options, dailyLimit,
            new FixedTimeProvider(Now));

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Photo.ListingFlaggedAsSpam");
        result.Error.Message.Should().Be("A listing flagged as spam does not get a generated image.");
        generator.Prompts.Should().BeEmpty();
        fallback.Prompts.Should().BeEmpty();
        processor.CallCount.Should().Be(0);
        photos.Items.Should().BeEmpty();
        photos.CountModelImagesCalls.Should().Be(0);
        dailyLimit.NeedsStart(DailyImageLimit.StartOfDay(Now)).Should().BeTrue();
        storage.Files.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_DismissedAutomaticReport_When_Handling_Then_MakesAnImage()
    {
        var listing = BuildActiveListing();
        var photos = new FakePhotoRepository();
        var reports = new FakeReportRepository();
        var report = Report.CreateAutomatic(listing.Id, 0.9, Now.AddHours(-2));
        report.Dismiss(Now.AddHours(-1));
        reports.Items.Add(report);
        var generator = new FakeImageGenerator();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(
            BuildListings(listing), photos, reports, generator, new FakeFallbackImageGenerator(), new FakePhotoProcessor(),
            new FakePhotoStorage(), unitOfWork, SvgOptions, new DailyImageLimit(SvgOptions), new FixedTimeProvider(Now));

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        generator.Prompts.Should().ContainSingle();
        photos.Items.Should().ContainSingle();
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_PendingMemberReport_When_Handling_Then_MakesAnImage()
    {
        var listing = BuildActiveListing();
        var photos = new FakePhotoRepository();
        var reports = new FakeReportRepository();
        reports.Items.Add(Report.Create(Guid.NewGuid(), listing, "Looks fake", Now).Value);
        var generator = new FakeImageGenerator();
        var handler = BuildHandler(
            BuildListings(listing), photos, reports, generator, new FakeFallbackImageGenerator(), new FakePhotoProcessor(),
            new FakePhotoStorage(), new FakeUnitOfWork(), SvgOptions, new DailyImageLimit(SvgOptions), new FixedTimeProvider(Now));

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        generator.Prompts.Should().ContainSingle();
        photos.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_ModelImage_When_Handling_Then_SavesProcessedImageAndThumbnailAsWebPAndCommitsOnce()
    {
        var listing = BuildActiveListing();
        var photos = new FakePhotoRepository();
        var generator = BuildJpegGenerator();
        var fallback = new FakeFallbackImageGenerator();
        var processor = new FakePhotoProcessor { Result = new ProcessedPhoto(ProcessedImage, ProcessedThumbnail) };
        var storage = new FakePhotoStorage();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildModelHandler(listing, photos, generator, fallback, processor, storage, unitOfWork);

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        processor.CallCount.Should().Be(1);
        processor.LastContent.Should().Equal(JpegBytes);
        fallback.Prompts.Should().BeEmpty();
        photos.Items.Should().ContainSingle();
        var photo = photos.Items[0];
        photo.IsGenerated.Should().BeTrue();
        photo.FileName.Should().Be($"{photo.Id}.webp");
        photo.ThumbnailFileName.Should().Be($"{photo.Id}.thumb.webp");
        storage.Files.Should().HaveCount(2);
        storage.Files[(listing.Id, $"{photo.Id}.webp")].Should().Equal(ProcessedImage);
        storage.Files[(listing.Id, $"{photo.Id}.thumb.webp")].Should().Equal(ProcessedThumbnail);
        storage.ContentTypes[(listing.Id, $"{photo.Id}.webp")].Should().Be("image/webp");
        storage.ContentTypes[(listing.Id, $"{photo.Id}.thumb.webp")].Should().Be("image/webp");
        unitOfWork.SaveCount.Should().Be(1);
        result.Value.Id.Should().Be(photo.Id);
        result.Value.ContentType.Should().Be("image/webp");
        result.Value.SizeBytes.Should().Be(ProcessedImage.Length);
        result.Value.ThumbnailUrl.Should().EndWith("/thumbnail");
        result.Value.IsGenerated.Should().BeTrue();
    }

    [Fact]
    public async Task Given_ModelImageThatCannotBeProcessed_When_Handling_Then_SavesTheFallbackSvgWithoutThumbnail()
    {
        var listing = BuildActiveListing();
        var photos = new FakePhotoRepository();
        var generator = BuildJpegGenerator();
        var fallback = new FakeFallbackImageGenerator();
        var processor = new FakePhotoProcessor
        {
            Result = Result<ProcessedPhoto>.Failure(Error.Validation("Photo.InvalidFormat", "The image cannot be read."))
        };
        var storage = new FakePhotoStorage();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildModelHandler(listing, photos, generator, fallback, processor, storage, unitOfWork);

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        fallback.Prompts.Should().Equal(generator.Prompts);
        photos.Items.Should().ContainSingle();
        var photo = photos.Items[0];
        photo.ContentType.Should().Be(PhotoFormat.Svg.ContentType);
        photo.ThumbnailFileName.Should().BeNull();
        storage.Files.Should().ContainSingle();
        storage.Files[(listing.Id, photo.FileName)].Should().Equal(FakeFallbackImageGenerator.DefaultSvg);
        unitOfWork.SaveCount.Should().Be(1);
        result.Value.ThumbnailUrl.Should().Be(result.Value.Url);
    }

    [Fact]
    public async Task Given_ProcessedImageIsEmpty_When_Handling_Then_ReturnsEmptyAndSavesNothing()
    {
        var listing = BuildActiveListing();
        var photos = new FakePhotoRepository();
        var processor = new FakePhotoProcessor { Result = new ProcessedPhoto([], ProcessedThumbnail) };
        var storage = new FakePhotoStorage();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildModelHandler(listing, photos, BuildJpegGenerator(), new FakeFallbackImageGenerator(), processor, storage, unitOfWork);

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Photo.Empty");
        photos.Items.Should().BeEmpty();
        storage.Files.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    private static Photo BuildPlaceholder(Listing listing, FakePhotoRepository photos, FakePhotoStorage storage)
    {
        var placeholder = Photo.CreateGenerated(listing, 0, FakeFallbackImageGenerator.DefaultSvg, PhotoFormat.Svg, Now).Value;
        photos.Items.Add(placeholder);
        storage.Files[(listing.Id, placeholder.FileName)] = FakeFallbackImageGenerator.DefaultSvg;
        return placeholder;
    }

    [Fact]
    public async Task Given_SvgProviderAndListingWithItsSvg_When_Handling_Then_ReturnsListingHasPhotosAndAddsNothing()
    {
        var listing = BuildActiveListing();
        var photos = new FakePhotoRepository();
        var storage = new FakePhotoStorage();
        var placeholder = BuildPlaceholder(listing, photos, storage);
        var generator = new FakeImageGenerator();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(BuildListings(listing), photos, new FakeCategoryRepository(), generator, storage, unitOfWork);

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("Photo.ListingHasPhotos");
        result.Error.Message.Should().Be("The listing already has its generated SVG and no model image was made.");
        generator.Prompts.Should().BeEmpty();
        photos.Items.Should().Equal(placeholder);
        storage.Files.Should().ContainSingle();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ModelAndListingWithItsSvg_When_Handling_Then_ModelImageReplacesTheSvg()
    {
        var listing = BuildActiveListing();
        var photos = new FakePhotoRepository();
        var storage = new FakePhotoStorage();
        var placeholder = BuildPlaceholder(listing, photos, storage);
        var processor = new FakePhotoProcessor { Result = new ProcessedPhoto(ProcessedImage, ProcessedThumbnail) };
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildModelHandler(
            listing, photos, BuildJpegGenerator(), new FakeFallbackImageGenerator(), processor, storage, unitOfWork);

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        photos.Items.Should().ContainSingle();
        var photo = photos.Items[0];
        photo.Id.Should().NotBe(placeholder.Id);
        photo.ContentType.Should().Be("image/webp");
        photo.Position.Should().Be(0);
        storage.Files.Keys.Should().BeEquivalentTo(new[]
        {
            (listing.Id, $"{photo.Id}.webp"),
            (listing.Id, $"{photo.Id}.thumb.webp")
        });
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_LimitReachedAndListingWithItsSvg_When_Handling_Then_KeepsTheSvgAndCallsNoGenerator()
    {
        var listing = BuildActiveListing();
        var photos = new FakePhotoRepository();
        var storage = new FakePhotoStorage();
        var placeholder = BuildPlaceholder(listing, photos, storage);
        var generator = new FakeImageGenerator();
        var fallback = new FakeFallbackImageGenerator();
        var unitOfWork = new FakeUnitOfWork();
        var options = CloudflareOptions(0);
        var handler = BuildHandler(
            BuildListings(listing), photos, new FakeReportRepository(), generator, fallback, new FakePhotoProcessor(), storage,
            unitOfWork, options, new DailyImageLimit(options), new FixedTimeProvider(Now));

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Photo.ListingHasPhotos");
        generator.Prompts.Should().BeEmpty();
        fallback.Prompts.Should().BeEmpty();
        photos.Items.Should().Equal(placeholder);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ModelImageThatCannotBeProcessedAndListingWithItsSvg_When_Handling_Then_KeepsTheSvg()
    {
        var listing = BuildActiveListing();
        var photos = new FakePhotoRepository();
        var storage = new FakePhotoStorage();
        var placeholder = BuildPlaceholder(listing, photos, storage);
        var processor = new FakePhotoProcessor
        {
            Result = Result<ProcessedPhoto>.Failure(Error.Validation("Photo.InvalidFormat", "The image cannot be read."))
        };
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildModelHandler(
            listing, photos, BuildJpegGenerator(), new FakeFallbackImageGenerator(), processor, storage, unitOfWork);

        var result = await handler.HandleAsync(new GenerateListingImageCommand(listing.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Photo.ListingHasPhotos");
        photos.Items.Should().Equal(placeholder);
        storage.Files.Should().ContainSingle();
        unitOfWork.SaveCount.Should().Be(0);
    }
}
