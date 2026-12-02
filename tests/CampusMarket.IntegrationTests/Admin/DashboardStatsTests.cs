using CampusMarket.Api.Domain.Conversations;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Offers;
using CampusMarket.Api.Domain.Payments;
using CampusMarket.Api.Domain.Reports;
using CampusMarket.Api.Domain.Reviews;
using CampusMarket.Api.Features.Admin.Dashboard.GetDashboard;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Admin;

// The numbers EfDashboardStatsReader counts in PostgreSQL, read through GET /api/v1/admin/dashboard with the test
// clock at Now. Rows are seeded on both sides of the start of the period: at From (counted) and one microsecond
// before it (not counted). The default period is 7d.
public sealed class DashboardStatsTests : DashboardTestBase
{
    private const string PasswordHash = "hash";

    [Fact]
    public async Task Given_ListingsInEveryStatus_When_AdminGetsDashboard_Then_CountsStatusesNewAndPromoted()
    {
        // Arrange
        var reserved = Active(Before);
        reserved.Reserve(BuyerId, Before);
        var sold = Active(Before);
        var reservation = sold.Reserve(BuyerId, Before).Value;
        sold.ConfirmSale(reservation.Id, Before);
        var hidden = Active(Before);
        hidden.Hide();
        var expired = Draft(Before);
        expired.Publish(Before.AddDays(1));
        expired.Expire(Before.AddDays(2));
        var promotedNow = Active(Before);
        promotedNow.Promote(Now.AddDays(1));
        var promotionEndsNow = Active(Before);
        promotionEndsNow.Promote(Now);
        var promotionEnded = Active(Before);
        promotionEnded.Promote(Now.AddDays(-1));
        await SeedAsync(
            Draft(Before), Active(Before), reserved, sold, hidden, expired,
            promotedNow, promotionEndsNow, promotionEnded,
            Active(From), Draft(Now));
        await using var api = DashboardApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(Url);

        // Assert: 2 drafts, 5 active (3 of them promoted once), 2 new; a promotion ending exactly now is over.
        var body = await ReadDashboardAsync(response);
        body.Listings.Should().Be(new DashboardListings(
            new DashboardListingsByStatus(Draft: 2, Active: 5, Reserved: 1, Sold: 1, Hidden: 1, Expired: 1),
            New: 2,
            PromotedNow: 1));

        var count = await QueryDbAsync(db => db.Listings.CountAsync());
        count.Should().Be(11);
    }

    [Theory]
    [InlineData("today")]
    [InlineData("7d")]
    [InlineData("30d")]
    public async Task Given_RowsAroundStartOfPeriod_When_AdminGetsDashboard_Then_CountsOnlyRowsFromMidnight(string period)
    {
        // Arrange: a listing and a member one microsecond before the start, at the start and now.
        var from = period switch
        {
            "today" => TodayFrom,
            "7d" => SevenDaysFrom,
            _ => ThirtyDaysFrom
        };
        var before = from.AddTicks(-10);
        await SeedAsync(
            Active(before), Active(from), Active(Now),
            Student("Ana Pop", "ana@student.ro", before),
            Student("Ion Pop", "ion@student.ro", from),
            Student("Eva Pop", "eva@student.ro", Now));
        await using var api = DashboardApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(UrlFor(period));

        // Assert
        var body = await ReadDashboardAsync(response);
        body.From.Should().Be(from);
        body.Listings.New.Should().Be(2);
        body.Listings.ByStatus.Active.Should().Be(3);
        body.Members.Total.Should().Be(3);
        body.Members.New.Should().Be(2);

        var listings = await QueryDbAsync(db => db.Listings.CountAsync());
        listings.Should().Be(3);
    }

    [Fact]
    public async Task Given_MembersAdminsAndSuspensions_When_AdminGetsDashboard_Then_CountsOnlyCurrentSuspensions()
    {
        // Arrange: permanent and running suspensions count; one that ended yesterday or ends exactly now does not.
        var admin = Member.Register("Admin Campus", "admin@campus.ro", PasswordHash, Before, MemberRole.Admin).Value;
        var suspendedAt = Now.AddDays(-10);
        var permanent = Suspended("Perm Anent", "perm@student.ro", null, suspendedAt);
        var running = Suspended("Run Ning", "run@student.ro", Now.AddDays(1), suspendedAt);
        var ended = Suspended("End Ed", "end@student.ro", Now.AddDays(-1), suspendedAt);
        var endsNow = Suspended("Ends Now", "endsnow@student.ro", Now, suspendedAt);
        await SeedAsync(
            admin, permanent, running, ended, endsNow,
            Student("Ana Pop", "ana@student.ro", Before),
            Student("Ion Pop", "ion@student.ro", From));
        await using var api = DashboardApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        var body = await ReadDashboardAsync(response);
        body.Members.Should().Be(new DashboardMembers(Total: 7, New: 1, SuspendedNow: 2, Admins: 1));

        var suspended = await QueryDbAsync(db => db.Members.CountAsync(m => m.SuspendedAt != null));
        suspended.Should().Be(4);
    }

    [Fact]
    public async Task Given_PendingAndResolvedReports_When_AdminGetsDashboard_Then_CountsPendingDistinctAndNew()
    {
        // Arrange
        var reporterA = Student("Ana Pop", "ana@student.ro", Before);
        var reporterB = Student("Ion Pop", "ion@student.ro", Before);
        var reportedX = Student("Xenia Pop", "xenia@student.ro", Before);
        var reportedY = Student("Yuri Pop", "yuri@student.ro", Before);
        var reportedZ = Student("Zoe Pop", "zoe@student.ro", Before);
        var listing1 = Active(Before);
        var listing2 = Active(Before);
        var listing3 = Active(Before);

        // Listing reports: 3 pending about 2 listings; 1 confirmed and 1 dismissed; 3 created in the period.
        var confirmed = ListingReport(reporterA, listing3, Before);
        confirmed.Confirm(Now);
        var dismissed = ListingReport(reporterB, listing3, Now);
        dismissed.Dismiss(Now);
        var listingReports = new object[]
        {
            ListingReport(reporterA, listing1, Before),
            ListingReport(reporterB, listing1, From),
            Report.CreateAutomatic(listing2.Id, 0.97, Now),
            confirmed,
            dismissed
        };

        // Member reports: 3 pending about 2 members; 1 confirmed; 2 created in the period.
        var confirmedMember = MemberReport.Create(reporterA.Id, reportedZ.Id, "Spam", null, Now).Value;
        confirmedMember.Confirm(AdminId, Now);
        var memberReports = new object[]
        {
            MemberReport.Create(reporterA.Id, reportedX.Id, "Insults", null, Before).Value,
            MemberReport.Create(reporterB.Id, reportedX.Id, "Insults", null, From).Value,
            MemberReport.Create(reporterA.Id, reportedY.Id, "Scam", null, Before).Value,
            confirmedMember
        };

        await SeedAsync(reporterA, reporterB, reportedX, reportedY, reportedZ, listing1, listing2, listing3);
        await SeedAsync(listingReports);
        await SeedAsync(memberReports);
        await using var api = DashboardApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        var body = await ReadDashboardAsync(response);
        body.Reports.Should().Be(new DashboardReports(
            PendingListingReports: 3,
            ReportedListingsPending: 2,
            PendingMemberReports: 3,
            ReportedMembersPending: 2,
            NewInPeriod: 5));

        var pending = await QueryDbAsync(db => db.Reports.CountAsync(r => r.Resolution == ReportResolution.Pending));
        pending.Should().Be(3);
    }

    [Fact]
    public async Task Given_MessagesInAndOutOfPeriod_When_AdminGetsDashboard_Then_CountsSentSuspiciousAndNewConversations()
    {
        // Arrange: an old conversation with one message before the period and two in it (one suspicious),
        // and a conversation started at the start of the period with two messages (one suspicious).
        var seller = Student("Sara Pop", "sara@student.ro", Before);
        var buyer1 = Student("Ana Pop", "ana@student.ro", Before);
        var buyer2 = Student("Ion Pop", "ion@student.ro", Before);
        var listing = Active(Before, seller.Id);

        var old = Conversation.Start(buyer1.Id, listing, "Mai este disponibil?", Before).Value;
        old.Send(seller.Id, "Da", From).Value.RecordSpamCheck(0.91, isSuspicious: true);
        old.Send(buyer1.Id, "Ne vedem la biblioteca", Now).Value.RecordSpamCheck(0.02, isSuspicious: false);

        var started = Conversation.Start(buyer2.Id, listing, "Pret final?", From).Value;
        started.Messages[0].RecordSpamCheck(0.88, isSuspicious: true);
        started.Send(seller.Id, "50 lei", Now);

        await SeedAsync(seller, buyer1, buyer2, listing);
        await SeedAsync(old, started);
        await using var api = DashboardApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        var body = await ReadDashboardAsync(response);
        body.Messages.Should().Be(new DashboardMessages(Sent: 4, Suspicious: 2, NewConversations: 1));

        var messages = await QueryDbAsync(db => db.Set<Message>().CountAsync());
        messages.Should().Be(5);
    }

    [Fact]
    public async Task Given_OnlyOldMessages_When_AdminGetsDashboard_Then_CountsNoMessages()
    {
        // Arrange: the table has rows, but none in the period.
        var seller = Student("Sara Pop", "sara@student.ro", Before);
        var buyer = Student("Ana Pop", "ana@student.ro", Before);
        var listing = Active(Before, seller.Id);
        await SeedAsync(seller, buyer, listing);
        await SeedAsync(Conversation.Start(buyer.Id, listing, "Mai este disponibil?", Before).Value);
        await using var api = DashboardApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        var body = await ReadDashboardAsync(response);
        body.Messages.Should().Be(new DashboardMessages(0, 0, 0));

        var conversations = await QueryDbAsync(db => db.Conversations.CountAsync());
        conversations.Should().Be(1);
    }

    [Fact]
    public async Task Given_SalesReservationsAndOffers_When_AdminGetsDashboard_Then_CountsTrade()
    {
        // Arrange
        var seller = Student("Sara Pop", "sara@student.ro", Before);
        var buyer = Student("Ana Pop", "ana@student.ro", Before);

        // Sales: two in the period (120.50 + 80), one before it.
        var sales = new object[]
        {
            Sale(120.50m, From),
            Sale(80m, Now),
            Sale(999m, Before)
        };

        // Reservations: active old, active new, cancelled new, completed old.
        var activeOld = Active(Before, seller.Id);
        activeOld.Reserve(buyer.Id, Before);
        var activeNew = Active(Before, seller.Id);
        activeNew.Reserve(buyer.Id, From);
        var cancelledNew = Active(Before, seller.Id);
        cancelledNew.CancelReservation(cancelledNew.Reserve(buyer.Id, Now).Value.Id);
        var completedOld = Active(Before, seller.Id);
        completedOld.ConfirmSale(completedOld.Reserve(buyer.Id, Before).Value.Id, Before);

        // Offers: pending old, pending new, rejected new, accepted in the period (reserves its listing at From),
        // accepted before it (reserves its listing at Before).
        var pendingOldListing = Active(Before, seller.Id);
        var pendingOld = Offer.Make(pendingOldListing, buyer.Id, 40m, Before).Value;
        var pendingNewListing = Active(Before, seller.Id);
        var pendingNew = Offer.Make(pendingNewListing, buyer.Id, 40m, From).Value;
        var rejectedListing = Active(Before, seller.Id);
        var rejected = Offer.Make(rejectedListing, buyer.Id, 40m, From).Value;
        rejected.Reject(seller.Id, Now);
        var acceptedNewListing = Active(Before, seller.Id);
        var acceptedNew = Offer.Make(acceptedNewListing, buyer.Id, 45m, Before).Value;
        acceptedNew.Accept(seller.Id, acceptedNewListing, From);
        var acceptedOldListing = Active(Before, seller.Id);
        var acceptedOld = Offer.Make(acceptedOldListing, buyer.Id, 45m, Before.AddDays(-1)).Value;
        acceptedOld.Accept(seller.Id, acceptedOldListing, Before);

        await SeedAsync(seller, buyer);
        await SeedAsync(sales);
        await SeedAsync(
            activeOld, activeNew, cancelledNew, completedOld,
            pendingOldListing, pendingNewListing, rejectedListing, acceptedNewListing, acceptedOldListing);
        await SeedAsync(pendingOld, pendingNew, rejected, acceptedNew, acceptedOld);
        await using var api = DashboardApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(Url);

        // Assert: active reservations 4 (2 + one per accepted offer), new 3 (active new, cancelled new, the
        // reservation of the offer accepted at From).
        var body = await ReadDashboardAsync(response);
        body.Trade.Should().Be(new DashboardTrade(
            Sales: 2,
            SalesTotal: 200.50m,
            ActiveReservations: 4,
            NewReservations: 3,
            PendingOffers: 2,
            NewOffers: 2,
            AcceptedOffers: 1));

        var offers = await QueryDbAsync(db => db.Offers.CountAsync(o => o.Status == OfferStatus.Accepted));
        offers.Should().Be(2);
    }

    [Fact]
    public async Task Given_PaymentsInAndOutOfPeriod_When_AdminGetsDashboard_Then_CountsStatusesAndCollectedPerCurrency()
    {
        // Arrange
        var payments = new object[]
        {
            // Created in the period: 1 pending, 3 succeeded (ron 1000 + ron 250, usd 700), 1 failed (not collected).
            NewPayment("pending-new", 1000, "ron", From),
            Succeeded("ok-ron-1", 1000, "RON", From, From),
            Succeeded("ok-ron-2", 250, "ron", Now, Now),
            Succeeded("ok-usd", 700, "usd", From, Now),
            Failed("failed-new", 300, "ron", From, Now),
            // Created before the period: only the money of the one completed in it is collected.
            Succeeded("ok-eur-old", 500, "eur", Before, From),
            Succeeded("ok-old", 900, "ron", Before.AddDays(-1), Before),
            NewPayment("pending-old", 1000, "ron", Before),
            // Completed in the period but failed: its currency has nothing collected and is left out.
            Failed("failed-gbp-old", 400, "gbp", Before, Now)
        };
        await SeedAsync(payments);
        await using var api = DashboardApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(Url);

        // Assert: the currencies in ordinal order.
        var body = await ReadDashboardAsync(response);
        body.Payments.Pending.Should().Be(1);
        body.Payments.Succeeded.Should().Be(3);
        body.Payments.Failed.Should().Be(1);
        body.Payments.Collected.Should().Equal(
            new DashboardCollected("eur", 500),
            new DashboardCollected("ron", 1250),
            new DashboardCollected("usd", 700));

        var count = await QueryDbAsync(db => db.Payments.CountAsync());
        count.Should().Be(9);
    }

    [Fact]
    public async Task Given_ReviewsInAndOutOfPeriod_When_AdminGetsDashboard_Then_CountsThemAndRoundsAverage()
    {
        // Arrange: ratings 5, 5 and 4 in the period (average 4.666...), 1 before it.
        var seller = Student("Sara Pop", "sara@student.ro", Before);
        var buyer = Student("Ana Pop", "ana@student.ro", Before);
        await SeedAsync(seller, buyer);
        var reviews = new[] { (5, From), (5, Now), (4, Now), (1, Before) }
            .Select(r => ReviewOfSoldListing(seller.Id, buyer.Id, r.Item1, r.Item2))
            .ToList();
        await SeedAsync(reviews.Select(r => (object)r.Listing).ToArray());
        await SeedAsync(reviews.Select(r => (object)r.Review).ToArray());
        await using var api = DashboardApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        var body = await ReadDashboardAsync(response);
        body.Reviews.Should().Be(new DashboardReviews(Count: 3, AverageRating: 4.67));

        var count = await QueryDbAsync(db => db.Reviews.CountAsync());
        count.Should().Be(4);
    }

    private static Member Student(string name, string email, DateTimeOffset createdAt) =>
        Member.Create(name, email, createdAt).Value;

    private static Member Suspended(string name, string email, DateTimeOffset? until, DateTimeOffset suspendedAt)
    {
        var member = Student(name, email, Before);
        member.Suspend(AdminId, "Spam repetat", until, suspendedAt);
        return member;
    }

    private static Report ListingReport(Member reporter, Listing listing, DateTimeOffset createdAt) =>
        Report.Create(reporter.Id, listing, "Anunt inselator", createdAt).Value;

    private static SaleRecord Sale(decimal soldPrice, DateTimeOffset soldAt) =>
        SaleRecord.Create(Guid.NewGuid(), Category.Textbook, Condition.Good, 100m, soldPrice, soldAt).Value;

    private static Payment NewPayment(string sessionId, long amountMinor, string currency, DateTimeOffset createdAt) =>
        Payment.Create(Guid.NewGuid(), BuyerId, sessionId, amountMinor, currency, createdAt).Value;

    private static Payment Succeeded(
        string sessionId, long amountMinor, string currency, DateTimeOffset createdAt, DateTimeOffset completedAt)
    {
        var payment = NewPayment(sessionId, amountMinor, currency, createdAt);
        payment.MarkSucceeded(completedAt);
        return payment;
    }

    private static Payment Failed(
        string sessionId, long amountMinor, string currency, DateTimeOffset createdAt, DateTimeOffset completedAt)
    {
        var payment = NewPayment(sessionId, amountMinor, currency, createdAt);
        payment.MarkFailed(completedAt);
        return payment;
    }

    private static (Listing Listing, Review Review) ReviewOfSoldListing(
        Guid sellerId, Guid buyerId, int rating, DateTimeOffset createdAt)
    {
        var listing = Active(Before.AddDays(-1), sellerId);
        listing.ConfirmSale(listing.Reserve(buyerId, Before.AddDays(-1)).Value.Id, Before.AddDays(-1));
        return (listing, Review.Create(buyerId, listing, rating, "Totul ok", createdAt).Value);
    }
}
