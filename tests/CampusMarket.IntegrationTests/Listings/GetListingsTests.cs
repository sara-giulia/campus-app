using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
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
}
