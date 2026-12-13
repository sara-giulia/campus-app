using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Reports;
using CampusMarket.Api.Features.Moderation.HideListing;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Moderation.HideListing;

public class HideListingHandlerAuditTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid SellerId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AdminId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid ReporterId = new("33333333-3333-3333-3333-333333333333");
    private static readonly Guid OtherReporterId = new("44444444-4444-4444-4444-444444444444");
    private static readonly Guid UnknownListingId = new("55555555-5555-5555-5555-555555555555");

    private static Listing SeedActiveListing(FakeListingRepository listings)
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
        listing.Publish(Now.AddDays(30));
        listings.Items[listing.Id] = listing;
        return listing;
    }

    private static HideListingHandler BuildHandler(
        FakeListingRepository listings, FakeReportRepository reports, FakeAuditLogRepository auditLog) =>
        new(listings, reports, new FakeTrainingExampleRepository(), auditLog, new FakeUnitOfWork(), new FixedTimeProvider(Now));

    [Fact]
    public async Task Given_ListingWithTwoPendingReports_When_Hiding_Then_RecordsListingHiddenWithReportCount()
    {
        var listings = new FakeListingRepository();
        var listing = SeedActiveListing(listings);
        var reports = new FakeReportRepository();
        reports.Items.Add(Report.Create(ReporterId, listing, "Fake photos", Now.AddHours(-2)).Value);
        reports.Items.Add(Report.Create(OtherReporterId, listing, "Scam", Now.AddHours(-1)).Value);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(listings, reports, auditLog);

        var result = await handler.HandleAsync(new HideListingCommand(listing.Id, AdminId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = auditLog.Items.Should().ContainSingle().Subject;
        entry.OccurredAt.Should().Be(Now);
        entry.ActorId.Should().Be(AdminId);
        entry.ActorRole.Should().Be(AuditActorRole.Admin);
        entry.Action.Should().Be(AuditAction.ListingHidden);
        entry.TargetType.Should().Be(AuditTargetType.Listing);
        entry.TargetId.Should().Be(listing.Id.ToString());
        entry.Details.Should().Be("reportsConfirmed=2");
    }

    [Fact]
    public async Task Given_ListingWithoutReports_When_Hiding_Then_RecordsZeroReportsConfirmed()
    {
        var listings = new FakeListingRepository();
        var listing = SeedActiveListing(listings);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(listings, new FakeReportRepository(), auditLog);

        var result = await handler.HandleAsync(new HideListingCommand(listing.Id, AdminId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.Items.Should().ContainSingle().Which.Details.Should().Be("reportsConfirmed=0");
    }

    [Fact]
    public async Task Given_UnknownListing_When_Hiding_Then_RecordsNothing()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakeListingRepository(), new FakeReportRepository(), auditLog);

        var result = await handler.HandleAsync(new HideListingCommand(UnknownListingId, AdminId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.NotFound");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_AlreadyHiddenListing_When_Hiding_Then_RecordsNothing()
    {
        var listings = new FakeListingRepository();
        var listing = SeedActiveListing(listings);
        listing.Hide();
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(listings, new FakeReportRepository(), auditLog);

        var result = await handler.HandleAsync(new HideListingCommand(listing.Id, AdminId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.AlreadyHidden");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_EmptyAdminId_When_Hiding_Then_HidesAndRecordsNothing()
    {
        var listings = new FakeListingRepository();
        var listing = SeedActiveListing(listings);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(listings, new FakeReportRepository(), auditLog);

        var result = await handler.HandleAsync(new HideListingCommand(listing.Id, Guid.Empty), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        listing.Status.Should().Be(ListingStatus.Hidden);
        auditLog.Items.Should().BeEmpty();
    }
}
