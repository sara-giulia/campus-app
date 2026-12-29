using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Domain.Translations;
using CampusMarket.Api.Features.Listings.GetListings;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Listings;

public sealed class GetListingsTests : IntegrationTestBase
{
    private static readonly Guid SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid BuyerId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Given_TwoListings_When_GettingListings_Then_Returns200WithBothListings()
    {
        // Arrange
        var manual = Listing.Create(new Listing.NewListing(SellerId, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        var calculator = Listing.Create(new Listing.NewListing(SellerId, "Calculator stiintific", Category.Electronics, Condition.New, 120m, CreatedAt)).Value;
        manual.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        calculator.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        await SeedAsync(manual, calculator);

        // Act
        var response = await Client.GetAsync("/api/v1/listings");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json);
        body!.Count.Should().Be(2);
        body.Items.Select(i => i.Id).Should().BeEquivalentTo(new[] { manual.Id, calculator.Id });

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(2);
    }

    [Fact]
    public async Task Given_EmptyDatabase_When_GettingListings_Then_Returns200WithNoListings()
    {
        // Arrange: the database starts empty

        // Act
        var response = await Client.GetAsync("/api/v1/listings");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json);
        body!.Count.Should().Be(0);
        body.Items.Should().BeEmpty();

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_OneDraftAndOnePublished_When_GettingListings_Then_Returns200WithOnlyThePublishedOne()
    {
        // Arrange
        var draft = Listing.Create(new Listing.NewListing(SellerId, "Draft listing", Category.Textbook, Condition.Good, 30m, CreatedAt)).Value;
        var published = Listing.Create(new Listing.NewListing(SellerId, "Published listing", Category.Textbook, Condition.Good, 40m, CreatedAt.AddHours(1))).Value;
        published.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        await SeedAsync(draft, published);

        // Act
        var response = await Client.GetAsync("/api/v1/listings");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json);
        body!.TotalCount.Should().Be(1);
        body.Count.Should().Be(1);
        body.Items.Select(i => i.Id).Should().Equal(published.Id);

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(2);
    }

    [Fact]
    public async Task Given_ThreeListings_When_SearchingByText_Then_Returns200WithMatchingListings()
    {
        // Arrange
        var (oopTextbook, oopProblemSet, calculator) = await SeedThreeListingsAsync();

        // Act
        var response = await Client.GetAsync("/api/v1/listings?search=OOP");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json);
        body!.TotalCount.Should().Be(2);
        body.Items.Select(i => i.Id).Should().Equal(oopProblemSet.Id, oopTextbook.Id);

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(3);
    }

    [Fact]
    public async Task Given_ThreeListings_When_FilteringByCategoryPriceAndSearch_Then_Returns200WithOnlyMatchingListing()
    {
        // Arrange
        var (oopTextbook, _, _) = await SeedThreeListingsAsync();

        // Act
        var response = await Client.GetAsync("/api/v1/listings?category=Textbook&minPrice=20&maxPrice=100&search=oop");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json);
        body!.TotalCount.Should().Be(1);
        body.Items.Select(i => i.Id).Should().Equal(oopTextbook.Id);

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(3);
    }

    [Fact]
    public async Task Given_ThreeListings_When_FilteringByInclusivePriceRange_Then_Returns200WithOnlyMatchingListing()
    {
        // Arrange
        var (oopTextbook, _, _) = await SeedThreeListingsAsync();

        // Act
        var response = await Client.GetAsync("/api/v1/listings?minPrice=40&maxPrice=40");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json);
        body!.TotalCount.Should().Be(1);
        body.Items.Select(i => i.Id).Should().Equal(oopTextbook.Id);

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(3);
    }

    [Fact]
    public async Task Given_ThreeListings_When_GettingListingsWithoutParameters_Then_Returns200WithAllListingsNewestFirst()
    {
        // Arrange
        var (oopTextbook, oopProblemSet, calculator) = await SeedThreeListingsAsync();

        // Act
        var response = await Client.GetAsync("/api/v1/listings");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json);
        body!.TotalCount.Should().Be(3);
        body.Count.Should().Be(3);
        body.Page.Should().Be(1);
        body.PageSize.Should().Be(20);
        body.Items.Select(i => i.Id).Should().Equal(calculator.Id, oopProblemSet.Id, oopTextbook.Id);

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(3);
    }

    [Fact]
    public async Task Given_ThreeListings_When_RequestingSecondPage_Then_Returns200WithOldestListing()
    {
        // Arrange
        var (oopTextbook, _, _) = await SeedThreeListingsAsync();

        // Act
        var response = await Client.GetAsync("/api/v1/listings?page=2&pageSize=2");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json);
        body!.Count.Should().Be(1);
        body.TotalCount.Should().Be(3);
        body.Page.Should().Be(2);
        body.PageSize.Should().Be(2);
        body.Items.Select(i => i.Id).Should().Equal(oopTextbook.Id);

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(3);
    }

    [Fact]
    public async Task Given_ThreeListings_When_RequestingPageZero_Then_Returns400InvalidPage()
    {
        // Arrange
        await SeedThreeListingsAsync();

        // Act
        var response = await Client.GetAsync("/api/v1/listings?page=0");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Listings.InvalidPage");
        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(3);
    }

    [Fact]
    public async Task Given_ThreeListings_When_RequestingPageSizeAboveMax_Then_Returns400InvalidPageSize()
    {
        // Arrange
        await SeedThreeListingsAsync();

        // Act
        var response = await Client.GetAsync("/api/v1/listings?pageSize=101");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Listings.InvalidPageSize");
        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(3);
    }

    [Fact]
    public async Task Given_ThreeListings_When_MinPriceGreaterThanMaxPrice_Then_Returns400InvalidPriceRange()
    {
        // Arrange
        await SeedThreeListingsAsync();

        // Act
        var response = await Client.GetAsync("/api/v1/listings?minPrice=100&maxPrice=10");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Listings.InvalidPriceRange");
        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(3);
    }

    [Fact]
    public async Task Given_ThreeListings_When_CategoryCannotBeParsed_Then_Returns400()
    {
        // Arrange
        await SeedThreeListingsAsync();

        // Act
        var response = await Client.GetAsync("/api/v1/listings?category=Abc");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(3);
    }

    [Fact]
    public async Task Given_GoodAndWornListings_When_FilteringByCondition_Then_Returns200WithOnlyGoodListing()
    {
        // Arrange
        var (good, _) = await SeedGoodAndWornListingsAsync();

        // Act
        var response = await Client.GetAsync("/api/v1/listings?condition=Good");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json);
        body!.TotalCount.Should().Be(1);
        body.Count.Should().Be(1);
        body.Items.Select(i => i.Id).Should().Equal(good.Id);
        body.Items[0].Condition.Should().Be(Condition.Good);

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(2);
    }

    [Fact]
    public async Task Given_GoodAndWornListings_When_ConditionCannotBeParsed_Then_Returns400()
    {
        // Arrange
        await SeedGoodAndWornListingsAsync();

        // Act
        var response = await Client.GetAsync("/api/v1/listings?condition=Banana");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(2);
    }

    private async Task<(Listing good, Listing worn)> SeedGoodAndWornListingsAsync()
    {
        var good = Listing.Create(new Listing.NewListing(SellerId, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        var worn = Listing.Create(new Listing.NewListing(SellerId, "Culegere analiza", Category.Textbook, Condition.Worn, 20m, CreatedAt.AddHours(1))).Value;
        good.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        worn.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        await SeedAsync(good, worn);
        return (good, worn);
    }

    private async Task<(Listing oopTextbook, Listing oopProblemSet, Listing calculator)> SeedThreeListingsAsync()
    {
        var oopTextbook = Listing.Create(new Listing.NewListing(SellerId, "OOP textbook", Category.Textbook, Condition.Good, 40m, CreatedAt)).Value;
        var oopProblemSet = Listing.Create(new Listing.NewListing(SellerId, "oop problem set", Category.Textbook, Condition.Good, 15m, CreatedAt.AddHours(1))).Value;
        var calculator = Listing.Create(new Listing.NewListing(SellerId, "Scientific calculator", Category.Electronics, Condition.New, 120m, CreatedAt.AddHours(2))).Value;
        oopTextbook.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        oopProblemSet.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        calculator.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        await SeedAsync(oopTextbook, oopProblemSet, calculator);
        return (oopTextbook, oopProblemSet, calculator);
    }

    [Fact]
    public async Task Given_ListingsWithDifferentPrices_When_SortingByPriceAscending_Then_Returns200InAscendingOrder()
    {
        // Arrange
        var expensive = Listing.Create(new Listing.NewListing(SellerId, "Expensive book", Category.Textbook, Condition.Good, 90m, CreatedAt)).Value;
        var cheap = Listing.Create(new Listing.NewListing(SellerId, "Cheap book", Category.Textbook, Condition.Good, 10m, CreatedAt.AddHours(1))).Value;
        var medium = Listing.Create(new Listing.NewListing(SellerId, "Medium book", Category.Textbook, Condition.Good, 40m, CreatedAt.AddHours(2))).Value;
        expensive.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        cheap.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        medium.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        await SeedAsync(expensive, cheap, medium);

        // Act
        var response = await Client.GetAsync("/api/v1/listings?sort=price_asc");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json);
        body!.Items.Select(i => i.Price).Should().Equal(10m, 40m, 90m);
        body.TotalCount.Should().Be(3);

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(3);
    }

    [Fact]
    public async Task Given_UnknownSort_When_GettingListings_Then_Returns400InvalidSort()
    {
        // Arrange
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        await SeedAsync(listing);

        // Act
        var response = await Client.GetAsync("/api/v1/listings?sort=abc");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Listings.InvalidSort");
        problem.Detail.Should().Be("Sort must be relevance, newest, price_asc or price_desc.");

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(1);
    }

    [Theory]
    [InlineData("/api/v1/listings")]
    [InlineData("/api/v1/listings?category=Textbook")]
    [InlineData("/api/v1/listings?search=Manual")]
    [InlineData("/api/v1/listings?category=Textbook&search=Manual")]
    public async Task Given_ExpiredAndActiveListing_When_GettingListings_Then_Returns200WithOnlyTheActiveOne(string url)
    {
        // Arrange
        var expired = ExpiryListings.Expired(SellerId, "Manual POO");
        var active = ExpiryListings.Active(SellerId, "Manual Algebra", createdAt: CreatedAt.AddHours(1));
        await SeedAsync(expired, active);

        // Act
        var response = await Client.GetAsync(url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json);
        body!.Items.Select(i => i.Id).Should().Equal(active.Id);
        body.Count.Should().Be(1);
        body.TotalCount.Should().Be(1);

        var statuses = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().Select(l => l.Status).ToListAsync());
        statuses.Should().BeEquivalentTo(new[] { ListingStatus.Expired, ListingStatus.Active });
    }

    [Fact]
    public async Task Given_ExpiredListing_When_GettingItById_Then_Returns200WithStatusExpired()
    {
        // Arrange
        var expired = ExpiryListings.Expired(SellerId, "Manual POO");
        await SeedAsync(expired);

        // Act
        var response = await Client.GetAsync($"/api/v1/listings/{expired.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<CampusMarket.Api.Features.Listings.GetListingById.GetListingByIdResponse>(Json);
        body!.Id.Should().Be(expired.Id);
        body.Status.Should().Be(ListingStatus.Expired);

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Status.Should().Be(ListingStatus.Expired);
        saved.Version.Should().Be(expired.Version);
    }

    [Fact]
    public async Task Given_TwoListingsAtDifferentPickupPoints_When_FilteringByPickupPointId_Then_ReturnsOnlyThatOne()
    {
        // Arrange
        var library = PickupPoint.Create("Biblioteca", PickupPointKind.Library, 45.75, 21.23, CreatedAt).Value;
        var dorm = PickupPoint.Create("Căminul", PickupPointKind.Dorm, 45.74, 21.22, CreatedAt).Value;
        var atLibrary = Listing.Create(new Listing.NewListing(
            SellerId, "At library", Category.Textbook, Condition.Good, 30m, CreatedAt, PickupPointId: library.Id)).Value;
        var atDorm = Listing.Create(new Listing.NewListing(
            SellerId, "At dorm", Category.Textbook, Condition.Good, 30m, CreatedAt.AddHours(1), PickupPointId: dorm.Id)).Value;
        atLibrary.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        atDorm.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        await SeedAsync(library, dorm, atLibrary, atDorm);

        // Act
        var response = await Client.GetAsync($"/api/v1/listings?pickupPointId={library.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json);
        body!.TotalCount.Should().Be(1);
        body.Items.Should().ContainSingle(i => i.Id == atLibrary.Id);
        body.Items[0].PickupPointId.Should().Be(library.Id);
    }

    [Fact]
    public async Task Given_PromotedListingOlderThanAnother_When_GettingListings_Then_PromotedComesFirstWithFlag()
    {
        // Arrange
        var olderPromoted = Listing.Create(new Listing.NewListing(SellerId, "Manual POO vechi", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        var newer = Listing.Create(new Listing.NewListing(SellerId, "Manual POO nou", Category.Textbook, Condition.Good, 60m, CreatedAt.AddHours(1))).Value;
        olderPromoted.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        newer.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        olderPromoted.Promote(DateTimeOffset.UtcNow.AddDays(7).ToMicroseconds());
        await SeedAsync(olderPromoted, newer);

        // Act
        var response = await Client.GetAsync("/api/v1/listings");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json);
        body!.TotalCount.Should().Be(2);
        body.Items.Select(i => i.Id).Should().Equal(olderPromoted.Id, newer.Id);
        body.Items[0].IsPromoted.Should().BeTrue();
        body.Items[1].IsPromoted.Should().BeFalse();
    }

    [Fact]
    public async Task Given_ExpiredPromotion_When_GettingListings_Then_OrdersByCreatedAtOnly()
    {
        // Arrange
        var olderOnce = Listing.Create(new Listing.NewListing(SellerId, "Manual A", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        var newer = Listing.Create(new Listing.NewListing(SellerId, "Manual B", Category.Textbook, Condition.Good, 60m, CreatedAt.AddHours(1))).Value;
        olderOnce.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        newer.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        olderOnce.Promote(DateTimeOffset.UtcNow.AddDays(-1).ToMicroseconds());
        await SeedAsync(olderOnce, newer);

        // Act
        var response = await Client.GetAsync("/api/v1/listings");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json);
        body!.Items.Select(i => i.Id).Should().Equal(newer.Id, olderOnce.Id);
        body.Items.Should().OnlyContain(i => !i.IsPromoted);
    }

    // Smells report, PR B3: one request with all ten query parameters, so a refactor of how the endpoint binds
    // them (for example an [AsParameters] record) can be checked against today's behaviour. Each filter leaves
    // out exactly one seeded listing; sort, page and pageSize pick the one item; lang gives its English title.
    // The PascalCase variant documents that query binding is case-insensitive today.
    [Theory]
    [InlineData("category=Textbook&minPrice=20&maxPrice=50&search=oop&condition=Good&sort=price_asc&page=2&pageSize=1&lang=en&pickupPointId={0}")]
    [InlineData("Category=Textbook&MinPrice=20&MaxPrice=50&Search=oop&Condition=Good&Sort=price_asc&Page=2&PageSize=1&Lang=en&PickupPointId={0}")]
    public async Task Given_ListingsThatEachFailOneFilter_When_GettingListingsWithEveryQueryParameter_Then_Returns200WithOnlyTheMatchingPage(string queryFormat)
    {
        // Arrange
        var library = PickupPoint.Create("Biblioteca", PickupPointKind.Library, 45.75, 21.23, CreatedAt).Value;
        var dorm = PickupPoint.Create("Căminul", PickupPointKind.Dorm, 45.74, 21.22, CreatedAt).Value;
        var target = AtPickupPoint("OOP textbook", Category.Textbook, Condition.Good, 40m, library.Id, 6);
        var cheaperOlder = AtPickupPoint("OOP second edition", Category.Textbook, Condition.Good, 30m, library.Id, 0);
        var others = new[]
        {
            AtPickupPoint("OOP calculator", Category.Electronics, Condition.Good, 40m, library.Id, 1),
            AtPickupPoint("OOP textbook used", Category.Textbook, Condition.Worn, 40m, library.Id, 2),
            AtPickupPoint("OOP notes", Category.Textbook, Condition.Good, 10m, library.Id, 3),
            AtPickupPoint("OOP manual", Category.Textbook, Condition.Good, 90m, library.Id, 4),
            AtPickupPoint("Calculus textbook", Category.Textbook, Condition.Good, 40m, library.Id, 5),
            AtPickupPoint("OOP book", Category.Textbook, Condition.Good, 40m, dorm.Id, 7)
        };
        var english = ListingTranslation.Create(
            target.Id, "en", "OOP textbook (EN)", null, "ro", ListingTranslation.HashOf(target.Title, target.Description), CreatedAt);
        await SeedAsync(library, dorm, target, cheaperOlder);
        await SeedAsync(others);
        await SeedAsync(english);

        // Act
        var response = await Client.GetAsync($"/api/v1/listings?{string.Format(queryFormat, library.Id)}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json);
        body!.TotalCount.Should().Be(2);
        body.Page.Should().Be(2);
        body.PageSize.Should().Be(1);
        body.Count.Should().Be(1);
        body.Items.Select(i => i.Id).Should().Equal(target.Id);
        body.Items[0].Title.Should().Be("OOP textbook (EN)");
        body.Items[0].PickupPointId.Should().Be(library.Id);
        body.Items[0].Match.Should().Be(SearchMatch.Text);

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(8);
    }

    private static Listing AtPickupPoint(string title, Category category, Condition condition, decimal price, Guid pickupPointId, int hours)
    {
        var listing = Listing.Create(new Listing.NewListing(
            SellerId, title, category, condition, price, CreatedAt.AddHours(hours), PickupPointId: pickupPointId)).Value;
        listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        return listing;
    }

    // --- Characterization tests written before the search moves into PostgreSQL (listings search plan, PR 1).
    // They pin today's order, totals and matches; the refactor must keep every one of them green.
    // One behaviour changed with PR 2: page=2147483647 used to overflow the offset and return the first page. It now
    // returns an empty page with the correct total (Given_ThreeListings_When_RequestingTheLargestOrTheFirstMissingPage...).

    [Theory]
    [InlineData("newest", "Carte B", "Carte C", "Carte A")]
    [InlineData("price_desc", "Carte A", "Carte B", "Carte C")]
    public async Task Given_ListingsWithDifferentPricesAndDates_When_Sorting_Then_Returns200InThatOrder(string sort, params string[] expectedTitles)
    {
        // Arrange
        await SeedAsync(
            Published("Carte A", 90m, CreatedAt),
            Published("Carte B", 40m, CreatedAt.AddHours(2)),
            Published("Carte C", 10m, CreatedAt.AddHours(1)));

        // Act
        var response = await Client.GetAsync($"/api/v1/listings?sort={sort}");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Title).Should().Equal(expectedTitles);
        body.TotalCount.Should().Be(3);

        (await CountListingsAsync()).Should().Be(3);
    }

    public static TheoryData<string, int> EverySortAndPage()
    {
        var data = new TheoryData<string, int>();
        foreach (var sort in new[] { "", "sort=relevance&", "sort=newest&", "sort=price_asc&", "sort=price_desc&" })
        {
            for (var page = 1; page <= 3; page++)
                data.Add(sort, page);
        }

        return data;
    }

    // One row per page: the pages of one order never repeat or miss a listing only if each is exactly its slice by id.
    [Theory]
    [MemberData(nameof(EverySortAndPage))]
    public async Task Given_ListingsWithTheSamePriceAndDate_When_GettingAPage_Then_TheyAreOrderedById(string sort, int page)
    {
        // Arrange
        var byId = await SeedFiveWithTheSamePriceAndDateAsync();

        // Act
        var response = await Client.GetAsync($"/api/v1/listings?{sort}page={page}&pageSize=2");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Id).Should().Equal(byId.Skip((page - 1) * 2).Take(2));
        body.TotalCount.Should().Be(5);

        (await CountListingsAsync()).Should().Be(5);
    }

    [Theory]
    [InlineData("price_asc")]
    [InlineData("price_desc")]
    public async Task Given_ListingsWithTheSamePriceAndDifferentDates_When_SortingByPrice_Then_TheTieIsBrokenByIdNotByDate(string sort)
    {
        // Arrange: the bigger the id, the newer the listing, so newest first would be the opposite order.
        var byId = await SeedFiveWithTheSamePriceAndDateAsync();
        await MakeNewerInOrderAsync(byId);

        // Act
        var response = await Client.GetAsync($"/api/v1/listings?sort={sort}");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Id).Should().Equal(byId);

        (await CountListingsAsync()).Should().Be(5);
    }

    // P = promoted now, E = the promotion ended, N = never promoted (PromotedUntil is NULL). Only P comes first:
    // E and N are one group, so a NULL sorted before the others in SQL would show here.
    [Theory]
    [InlineData("", "Carte P2", "Carte P1", "Carte E2", "Carte N2", "Carte E1", "Carte N1")]
    [InlineData("?sort=relevance", "Carte P2", "Carte P1", "Carte E2", "Carte N2", "Carte E1", "Carte N1")]
    [InlineData("?sort=newest", "Carte P2", "Carte P1", "Carte E2", "Carte N2", "Carte E1", "Carte N1")]
    [InlineData("?sort=price_asc", "Carte P2", "Carte P1", "Carte N2", "Carte E1", "Carte E2", "Carte N1")]
    [InlineData("?sort=price_desc", "Carte P1", "Carte P2", "Carte N1", "Carte E2", "Carte E1", "Carte N2")]
    [InlineData("?search=carte", "Carte P2", "Carte P1", "Carte E2", "Carte N2", "Carte E1", "Carte N1")]
    [InlineData("?search=carte&sort=price_desc", "Carte P1", "Carte P2", "Carte N1", "Carte E2", "Carte E1", "Carte N2")]
    public async Task Given_PromotedExpiredAndNeverPromotedListings_When_GettingListings_Then_OnlyTheRunningPromotionsComeFirst(
        string query, params string[] expectedTitles)
    {
        // Arrange
        var running = DateTimeOffset.UtcNow.AddDays(7).ToMicroseconds();
        var ended = DateTimeOffset.UtcNow.AddDays(-1).ToMicroseconds();
        var p1 = Published("Carte P1", 60m, CreatedAt);
        var p2 = Published("Carte P2", 20m, CreatedAt.AddHours(3));
        var e1 = Published("Carte E1", 30m, CreatedAt.AddHours(2));
        var e2 = Published("Carte E2", 40m, CreatedAt.AddHours(5));
        var n1 = Published("Carte N1", 50m, CreatedAt.AddHours(1));
        var n2 = Published("Carte N2", 10m, CreatedAt.AddHours(4));
        p1.Promote(running);
        p2.Promote(running);
        e1.Promote(ended);
        e2.Promote(ended);
        await SeedAsync(p1, p2, e1, e2, n1, n2);

        // Act
        var response = await Client.GetAsync($"/api/v1/listings{query}");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Title).Should().Equal(expectedTitles);
        body.Items.Select(i => i.IsPromoted).Should().Equal(true, true, false, false, false, false);
        body.TotalCount.Should().Be(6);

        (await CountListingsAsync()).Should().Be(6);
    }

    [Theory]
    [InlineData("""UPDATE "Listings" SET "Price" = NULL WHERE "Title" = 'Carte incompleta'""", "")]
    [InlineData("""UPDATE "Listings" SET "Price" = NULL WHERE "Title" = 'Carte incompleta'""", "?sort=price_asc")]
    [InlineData("""UPDATE "Listings" SET "Price" = NULL WHERE "Title" = 'Carte incompleta'""", "?minPrice=1&maxPrice=1000")]
    [InlineData("""UPDATE "Listings" SET "Price" = NULL WHERE "Title" = 'Carte incompleta'""", "?search=carte")]
    [InlineData("""UPDATE "Listings" SET "Category" = NULL WHERE "Title" = 'Carte incompleta'""", "")]
    [InlineData("""UPDATE "Listings" SET "Condition" = NULL WHERE "Title" = 'Carte incompleta'""", "")]
    public async Task Given_ActiveRowMadeIncompleteInTheDatabase_When_GettingListings_Then_Returns200WithoutIt(string sql, string query)
    {
        // Arrange
        var complete = Published("Carte completa", 40m, CreatedAt);
        await SeedAsync(complete, Published("Carte incompleta", 40m, CreatedAt.AddHours(1)));
        (await QueryDbAsync(db => db.Database.ExecuteSqlRawAsync(sql))).Should().Be(1);

        // Act
        var response = await Client.GetAsync($"/api/v1/listings{query}");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Id).Should().Equal(complete.Id);
        body.TotalCount.Should().Be(1);

        var active = await QueryDbAsync(db => db.Set<Listing>().CountAsync(l => l.Status == ListingStatus.Active));
        active.Should().Be(2);
    }

    [Theory]
    [InlineData("minPrice=10.50", "Carte 10.51", "Carte 10.50")]
    [InlineData("maxPrice=10.50", "Carte 10.50", "Carte 10.49")]
    public async Task Given_PricesWithDecimals_When_FilteringByOneLimit_Then_TheLimitIsInclusive(string filter, params string[] expectedTitles)
    {
        // Arrange
        await SeedAsync(
            Published("Carte 10.49", 10.49m, CreatedAt),
            Published("Carte 10.50", 10.50m, CreatedAt.AddHours(1)),
            Published("Carte 10.51", 10.51m, CreatedAt.AddHours(2)));

        // Act
        var response = await Client.GetAsync($"/api/v1/listings?{filter}");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Title).Should().Equal(expectedTitles);
        body.TotalCount.Should().Be(2);

        (await CountListingsAsync()).Should().Be(3);
    }

    [Fact]
    public async Task Given_SuspendedSellers_When_GettingListings_Then_OnlyAnEndedSuspensionIsBackInItemsAndTotal()
    {
        // Arrange
        var now = DateTimeOffset.UtcNow.ToMicroseconds();
        var permanent = Member.Create("Ana Pop", "ana@student.ro", CreatedAt).Value;
        var temporary = Member.Create("Dan Ion", "dan@student.ro", CreatedAt).Value;
        var ended = Member.Create("Ion Radu", "ion@student.ro", CreatedAt).Value;
        permanent.Suspend(AdminId, "spam", null, now.AddDays(-10)).IsSuccess.Should().BeTrue();
        temporary.Suspend(AdminId, "spam", now.AddDays(1), now.AddDays(-10)).IsSuccess.Should().BeTrue();
        ended.Suspend(AdminId, "spam", now.AddDays(-1), now.AddDays(-10)).IsSuccess.Should().BeTrue();
        var fromEnded = Published("Carte ended", 40m, CreatedAt.AddHours(2), ended.Id);
        var fromOther = Published("Carte other", 40m, CreatedAt);
        await SeedAsync(
            permanent, temporary, ended, fromEnded, fromOther,
            Published("Carte permanent", 40m, CreatedAt.AddHours(3), permanent.Id),
            Published("Carte temporary", 40m, CreatedAt.AddHours(1), temporary.Id));

        // Act
        var response = await Client.GetAsync("/api/v1/listings");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Id).Should().Equal(fromEnded.Id, fromOther.Id);
        body.TotalCount.Should().Be(2);

        (await CountListingsAsync()).Should().Be(4);
    }

    // The block works one way: the seller who blocked the viewer is still shown.
    [Theory]
    [InlineData(1, "Carte 5", "Carte 3")]
    [InlineData(2, "Carte 1")]
    public async Task Given_BlockedSeller_When_GettingAPage_Then_TheirListingsAreInNoPageAndNotInTheTotal(int page, params string[] expectedTitles)
    {
        // Arrange
        var viewer = Member.Create("Ana Pop", "ana@student.ro", CreatedAt).Value;
        var blocked = Member.Create("Dan Ion", "dan@student.ro", CreatedAt).Value;
        var blockedTheViewer = Member.Create("Ion Radu", "ion@student.ro", CreatedAt).Value;
        await SeedAsync(viewer, blocked, blockedTheViewer);
        await SeedAsync(
            MemberBlock.Create(viewer.Id, blocked.Id, CreatedAt).Value,
            MemberBlock.Create(blockedTheViewer.Id, viewer.Id, CreatedAt).Value,
            Published("Carte 1", 40m, CreatedAt.AddHours(1)),
            Published("Carte 2", 40m, CreatedAt.AddHours(2), blocked.Id),
            Published("Carte 3", 40m, CreatedAt.AddHours(3), blockedTheViewer.Id),
            Published("Carte 4", 40m, CreatedAt.AddHours(4), blocked.Id),
            Published("Carte 5", 40m, CreatedAt.AddHours(5)));
        AuthenticateAs(viewer.Id);

        // Act
        var response = await Client.GetAsync($"/api/v1/listings?page={page}&pageSize=2");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Title).Should().Equal(expectedTitles);
        body.TotalCount.Should().Be(3);

        (await CountListingsAsync()).Should().Be(5);
    }

    [Theory]
    [InlineData(1, "Carte student 2", "Carte admin")]
    [InlineData(2, "Carte student 1")]
    public async Task Given_SellersWithSimilarEmailDomains_When_GettingAPageOfVerifiedSellersOnly_Then_OnlyAdminsAndTheExactDomainCount(
        int page, params string[] expectedTitles)
    {
        // Arrange
        var student = Member.Create("Ana Pop", "ana@info.uaic.ro", CreatedAt).Value;
        var admin = Member.Register("Admin", "admin@yahoo.com", "hashed", CreatedAt, MemberRole.Admin).Value;
        var longer = Member.Create("Dan Ion", "dan@info.uaic.ro.other.com", CreatedAt).Value;
        var subdomain = Member.Create("Ion Radu", "ion@student.info.uaic.ro", CreatedAt).Value;
        await SeedAsync(
            student, admin, longer, subdomain,
            Published("Carte student 1", 40m, CreatedAt, student.Id),
            Published("Carte longer", 40m, CreatedAt.AddHours(1), longer.Id),
            Published("Carte admin", 40m, CreatedAt.AddHours(2), admin.Id),
            Published("Carte subdomain", 40m, CreatedAt.AddHours(3), subdomain.Id),
            Published("Carte student 2", 40m, CreatedAt.AddHours(4), student.Id));

        // Act
        var response = await Client.GetAsync($"/api/v1/listings?verifiedSellerOnly=true&page={page}&pageSize=2");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Title).Should().Equal(expectedTitles);
        body.Items.Should().OnlyContain(i => i.SellerStudentVerified);
        body.TotalCount.Should().Be(3);

        (await CountListingsAsync()).Should().Be(5);
    }

    // The last two would find a listing if % and _ were LIKE wildcards.
    [Theory]
    [InlineData("%", "Reducere 50% la carte")]
    [InlineData("_", "Caiet_A4")]
    [InlineData(@"\", @"Disc C:\temp")]
    [InlineData("man%")]
    [InlineData("man_al")]
    public async Task Given_SearchWithLikeWildcards_When_Searching_Then_TheyAreOrdinaryCharacters(string search, params string[] expectedTitles)
    {
        // Arrange
        await SeedAsync(
            Published("Reducere 50% la carte", 40m, CreatedAt),
            Published("Caiet_A4", 40m, CreatedAt.AddHours(1)),
            Published(@"Disc C:\temp", 40m, CreatedAt.AddHours(2)),
            Published("Manual simplu", 40m, CreatedAt.AddHours(3)));

        // Act
        var response = await Client.GetAsync($"/api/v1/listings?search={Uri.EscapeDataString(search)}");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Title).Should().Equal(expectedTitles);
        body.TotalCount.Should().Be(expectedTitles.Length);

        (await CountListingsAsync()).Should().Be(4);
    }

    // The last title is written with the old cedilla letters (U+015E, U+0162), the search with the comma ones.
    [Theory]
    [InlineData("Căști wireless", "casti")]
    [InlineData("Casti wireless", "Căști")]
    [InlineData("CALCULATOR ȘTIINȚIFIC", "stiintific")]
    [InlineData("CALCULATOR \u015ETIIN\u0162IFIC", "științific")]
    public async Task Given_TitleOrSearchWithDiacritics_When_Searching_Then_TheListingIsFoundByItsWords(string title, string search)
    {
        // Arrange
        var match = Published(title, 40m, CreatedAt);
        await SeedAsync(match, Published("Manual simplu", 40m, CreatedAt.AddHours(1)));

        // Act
        var response = await Client.GetAsync($"/api/v1/listings?search={Uri.EscapeDataString(search)}");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Id).Should().Equal(match.Id);
        body.Items[0].Title.Should().Be(title);
        body.Items[0].Match.Should().Be(SearchMatch.Text);
        body.TotalCount.Should().Be(1);

        (await CountListingsAsync()).Should().Be(2);
    }

    // PostgreSQL refuses a NUL character in a text parameter, so a search text sent to SQL must not become a 500.
    [Theory]
    [InlineData("%00")]
    [InlineData("Manual%00")]
    public async Task Given_NulCharacterInTheSearch_When_Searching_Then_Returns200WithNoListings(string encodedSearch)
    {
        // Arrange
        await SeedAsync(Published("Manual simplu", 40m, CreatedAt));

        // Act
        var response = await Client.GetAsync($"/api/v1/listings?search={encodedSearch}");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Should().BeEmpty();
        body.TotalCount.Should().Be(0);

        (await CountListingsAsync()).Should().Be(1);
    }

    [Theory]
    [InlineData("page=3&pageSize=2", 3, 3)]
    [InlineData("search=oop&page=2&pageSize=2", 2, 2)]
    public async Task Given_ThreeListings_When_RequestingAPagePastTheEnd_Then_Returns200WithNoItemsAndTheSameTotal(string query, int page, int total)
    {
        // Arrange
        await SeedThreeListingsAsync();

        // Act
        var response = await Client.GetAsync($"/api/v1/listings?{query}");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Should().BeEmpty();
        body.Count.Should().Be(0);
        body.TotalCount.Should().Be(total);
        body.Page.Should().Be(page);
        body.PageSize.Should().Be(2);

        (await CountListingsAsync()).Should().Be(3);
    }

    // page=2147483647: as an int, (page - 1) * pageSize overflows to a negative offset. In the other two cases the
    // offset is exactly the total, so it is the first page without a listing.
    [Theory]
    [InlineData("page=2147483647", int.MaxValue, 20, 3)]
    [InlineData("search=oop&page=2147483647", int.MaxValue, 20, 2)]
    [InlineData("page=2&pageSize=3", 2, 3, 3)]
    [InlineData("search=oop&page=3&pageSize=1", 3, 1, 2)]
    public async Task Given_ThreeListings_When_RequestingTheLargestOrTheFirstMissingPage_Then_Returns200WithNoItemsAndTheCorrectTotal(
        string query, int page, int pageSize, int total)
    {
        // Arrange
        await SeedThreeListingsAsync();

        // Act
        var response = await Client.GetAsync($"/api/v1/listings?{query}");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Should().BeEmpty();
        body.TotalCount.Should().Be(total);
        body.Page.Should().Be(page);
        body.PageSize.Should().Be(pageSize);

        (await CountListingsAsync()).Should().Be(3);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?search=carte")]
    public async Task Given_SoldAndActiveListing_When_GettingListings_Then_Returns200WithOnlyTheActiveOne(string query)
    {
        // Arrange
        var active = Published("Carte activa", 40m, CreatedAt);
        var sold = Published("Carte vanduta", 40m, CreatedAt.AddHours(1));
        var reservation = sold.Reserve(BuyerId, CreatedAt.AddHours(2)).Value;
        sold.ConfirmSale(reservation.Id, CreatedAt.AddHours(3)).IsSuccess.Should().BeTrue();
        await SeedAsync(active, sold);

        // Act
        var response = await Client.GetAsync($"/api/v1/listings{query}");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Id).Should().Equal(active.Id);
        body.TotalCount.Should().Be(1);

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync(l => l.Id == sold.Id));
        saved.Status.Should().Be(ListingStatus.Sold);
    }

    [Fact]
    public async Task Given_SellerWithoutAMemberRow_When_GettingListings_Then_TheListingIsShownWithoutTheBadge()
    {
        // Arrange
        var student = Member.Create("Ana Pop", "ana@info.uaic.ro", CreatedAt).Value;
        var orphan = Published("Carte orfana", 40m, CreatedAt.AddHours(1));
        var fromStudent = Published("Carte student", 40m, CreatedAt, student.Id);
        await SeedAsync(student, orphan, fromStudent);

        // Act
        var response = await Client.GetAsync("/api/v1/listings");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Id).Should().Equal(orphan.Id, fromStudent.Id);
        body.Items.Select(i => i.SellerStudentVerified).Should().Equal(false, true);
        body.TotalCount.Should().Be(2);

        (await QueryDbAsync(db => db.Set<Member>().AnyAsync(m => m.Id == SellerId))).Should().BeFalse();
    }

    private static Listing Published(string title, decimal price, DateTimeOffset createdAt, Guid? sellerId = null)
    {
        var listing = Listing.Create(new Listing.NewListing(
            sellerId ?? SellerId, title, Category.Textbook, Condition.Good, price, createdAt)).Value;
        listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        return listing;
    }

    // Returns the ids in ascending order. The rows are saved one by one in the opposite order, so a query without
    // the id tie-break would not get the right order from the table itself. PostgreSQL orders uuid like their text.
    private async Task<List<Guid>> SeedFiveWithTheSamePriceAndDateAsync()
    {
        var listings = Enumerable.Range(1, 5)
            .Select(n => Published($"Carte {n}", 40m, CreatedAt))
            .OrderByDescending(l => l.Id.ToString(), StringComparer.Ordinal)
            .ToList();
        foreach (var listing in listings)
            await SeedAsync(listing);

        return listings.Select(l => l.Id).Reverse().ToList();
    }

    private async Task MakeNewerInOrderAsync(List<Guid> ids)
    {
        for (var i = 0; i < ids.Count; i++)
        {
            var id = ids[i];
            var createdAt = CreatedAt.AddHours(i);
            await QueryDbAsync(db => db.Set<Listing>().Where(l => l.Id == id)
                .ExecuteUpdateAsync(update => update.SetProperty(l => l.CreatedAt, createdAt)));
        }
    }

    private static async Task<GetListingsResponse> ReadOkAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = (await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json))!;
        body.Count.Should().Be(body.Items.Count);
        return body;
    }

    private Task<int> CountListingsAsync() => QueryDbAsync(db => db.Set<Listing>().CountAsync());
}
