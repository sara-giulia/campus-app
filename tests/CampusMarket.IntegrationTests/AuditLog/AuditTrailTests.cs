using System.Net;
using System.Net.Http.Json;
using System.Text;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Payments;
using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Domain.Reports;
using CampusMarket.Api.Features.Auth.ChangePassword;
using CampusMarket.Api.Features.Categories.UpdateCategory;
using CampusMarket.Api.Features.Moderation.SuspendMember;
using CampusMarket.Api.Features.PickupPoints.CreatePickupPoint;
using CampusMarket.Api.Infrastructure.Auth;
using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarket.IntegrationTests.AuditLog;

// Real actions through the API: each one saves its audit entry together with the change it describes.
public sealed class AuditTrailTests : IntegrationTestBase
{
    private const string Reason = "Inselatorie repetata";
    private const string WebhookUrl = "/api/v1/payments/stripe/webhook";
    private const string Signature = "t=1700000000,v1=abc";

    private static readonly Guid SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly AspNetPasswordHasher Hasher = new();

    private static Member NewMember(string name = "Ana Popescu", string email = "ana@student.ro") =>
        Member.Create(name, email, CreatedAt).Value;

    private static Listing ActiveListing()
    {
        var listing = Listing.Create(SellerId, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt).Value;
        listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        return listing;
    }

    private static HttpRequestMessage WebhookRequest(string sessionId, bool isPaid)
    {
        var payload = $"{{\"sessionId\":\"{sessionId}\",\"eventType\":\"checkout.session.completed\",\"isPaid\":{(isPaid ? "true" : "false")}}}";
        var request = new HttpRequestMessage(HttpMethod.Post, WebhookUrl)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };
        request.Headers.Add("Stripe-Signature", Signature);
        return request;
    }

    private Task<List<AuditEntry>> EntriesAsync() =>
        QueryDbAsync(db => db.Set<AuditEntry>().AsNoTracking().ToListAsync());

    private Task<Member> MemberAsync(Guid id) =>
        QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync(m => m.Id == id));

    // OccurredAt comes from the API's clock: it lies between the moment before the call and now.
    private static void ShouldHaveOccurredDuringTheCall(AuditEntry entry, DateTimeOffset before)
    {
        entry.OccurredAt.Should().BeOnOrAfter(before.ToMicroseconds());
        entry.OccurredAt.Should().BeOnOrBefore(DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Given_ReportedListing_When_AdminHidesIt_Then_SavesListingHiddenEntryWithTheChange()
    {
        // Arrange
        var reporter = NewMember();
        var listing = ActiveListing();
        var report = Report.Create(reporter.Id, listing, "Pare o inselatorie", CreatedAt).Value;
        await SeedAsync(reporter, listing, report);
        AuthenticateAs(AdminId, "Admin");
        var before = DateTimeOffset.UtcNow;

        // Act
        var response = await Client.PostAsync($"/api/v1/moderation/listings/{listing.Id}/hide", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Status.Should().Be(ListingStatus.Hidden);

        var entry = (await EntriesAsync()).Should().ContainSingle().Subject;
        entry.ActorId.Should().Be(AdminId);
        entry.ActorRole.Should().Be(AuditActorRole.Admin);
        entry.Action.Should().Be(AuditAction.ListingHidden);
        entry.TargetType.Should().Be(AuditTargetType.Listing);
        entry.TargetId.Should().Be(listing.Id.ToString());
        entry.Details.Should().Be("reportsConfirmed=1");
        ShouldHaveOccurredDuringTheCall(entry, before);

        var savedReport = await QueryDbAsync(db => db.Set<Report>().AsNoTracking().SingleAsync());
        savedReport.ResolvedAt.Should().Be(entry.OccurredAt);
    }

    [Fact]
    public async Task Given_Member_When_AdminSuspendsThem_Then_SavesMemberSuspendedEntryWithTheSuspension()
    {
        // Arrange
        var member = NewMember();
        await SeedAsync(member);
        AuthenticateAs(AdminId, "Admin");
        var before = DateTimeOffset.UtcNow;

        // Act
        var response = await Client.PostAsJsonAsync(
            $"/api/v1/moderation/members/{member.Id}/suspend", new SuspendMemberRequest($"  {Reason}  ", null), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        var saved = await MemberAsync(member.Id);
        saved.SuspendedById.Should().Be(AdminId);

        var entry = (await EntriesAsync()).Should().ContainSingle().Subject;
        entry.ActorId.Should().Be(AdminId);
        entry.ActorRole.Should().Be(AuditActorRole.Admin);
        entry.Action.Should().Be(AuditAction.MemberSuspended);
        entry.TargetType.Should().Be(AuditTargetType.Member);
        entry.TargetId.Should().Be(member.Id.ToString());
        entry.Details.Should().Be($"until=permanent; reportsConfirmed=0; reason={Reason}");
        ShouldHaveOccurredDuringTheCall(entry, before);
        entry.OccurredAt.Should().Be(saved.SuspendedAt!.Value);
    }

    [Fact]
    public async Task Given_SuspendedMember_When_AdminLiftsTheSuspension_Then_SavesSuspensionLiftedEntry()
    {
        // Arrange: suspended in the domain, before any authenticated request of this host.
        var member = NewMember();
        member.Suspend(AdminId, Reason, null, DateTimeOffset.UtcNow.AddMinutes(-5));
        await SeedAsync(member);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.PostAsync($"/api/v1/moderation/members/{member.Id}/lift-suspension", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        var saved = await MemberAsync(member.Id);
        saved.SuspendedAt.Should().BeNull();

        var entry = (await EntriesAsync()).Should().ContainSingle().Subject;
        entry.ActorId.Should().Be(AdminId);
        entry.ActorRole.Should().Be(AuditActorRole.Admin);
        entry.Action.Should().Be(AuditAction.MemberSuspensionLifted);
        entry.TargetType.Should().Be(AuditTargetType.Member);
        entry.TargetId.Should().Be(member.Id.ToString());
        entry.Details.Should().Be("wasUntil=permanent");
    }

    [Fact]
    public async Task Given_Member_When_ChangingOwnPassword_Then_SavesPasswordChangedEntryWithoutThePassword()
    {
        // Arrange
        var member = Member.Register("Ana Popescu", "ana@student.ro", Hasher.Hash("secret12"), CreatedAt).Value;
        await SeedAsync(member);
        AuthenticateAs(member.Id);

        // Act
        var response = await Client.PostAsJsonAsync(
            "/api/v1/auth/change-password", new ChangePasswordRequest("secret12", "new-secret34", "new-secret34"), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        var saved = await MemberAsync(member.Id);
        Hasher.Verify(saved.PasswordHash!, "new-secret34").Should().BeTrue();

        var entry = (await EntriesAsync()).Should().ContainSingle().Subject;
        entry.ActorId.Should().Be(member.Id);
        entry.ActorRole.Should().Be(AuditActorRole.Member);
        entry.Action.Should().Be(AuditAction.PasswordChanged);
        entry.TargetType.Should().Be(AuditTargetType.Member);
        entry.TargetId.Should().Be(member.Id.ToString());
        entry.Details.Should().Be("sessionsRevoked=0");
    }

    [Fact]
    public async Task Given_WrongCurrentPassword_When_ChangingPassword_Then_Returns400AndSavesNoEntry()
    {
        // Arrange
        var member = Member.Register("Ana Popescu", "ana@student.ro", Hasher.Hash("secret12"), CreatedAt).Value;
        await SeedAsync(member);
        AuthenticateAs(member.Id);

        // Act
        var response = await Client.PostAsJsonAsync(
            "/api/v1/auth/change-password", new ChangePasswordRequest("wrong-pass", "new-secret34", "new-secret34"), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Auth.InvalidCredentials");
        problem.Status.Should().Be((int)HttpStatusCode.BadRequest);

        (await EntriesAsync()).Should().BeEmpty();
        var saved = await MemberAsync(member.Id);
        saved.PasswordHash.Should().Be(member.PasswordHash);
    }

    [Fact]
    public async Task Given_Member_When_AdminDeletesThem_Then_SavesMemberDeletedEntryByAdmin()
    {
        // Arrange
        var member = NewMember();
        await SeedAsync(member);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.DeleteAsync($"/api/v1/members/{member.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        (await QueryDbAsync(db => db.Set<Member>().AnyAsync(m => m.Id == member.Id))).Should().BeFalse();

        var entry = (await EntriesAsync()).Should().ContainSingle().Subject;
        entry.ActorId.Should().Be(AdminId);
        entry.ActorRole.Should().Be(AuditActorRole.Admin);
        entry.Action.Should().Be(AuditAction.MemberDeleted);
        entry.TargetType.Should().Be(AuditTargetType.Member);
        entry.TargetId.Should().Be(member.Id.ToString());
        entry.Details.Should().Be("by=admin");
    }

    [Fact]
    public async Task Given_Member_When_DeletingThemself_Then_SavesMemberDeletedEntryAsMember()
    {
        // Arrange
        var member = NewMember();
        await SeedAsync(member);
        AuthenticateAs(member.Id);

        // Act
        var response = await Client.DeleteAsync($"/api/v1/members/{member.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await QueryDbAsync(db => db.Set<Member>().AnyAsync(m => m.Id == member.Id))).Should().BeFalse();

        var entry = (await EntriesAsync()).Should().ContainSingle().Subject;
        entry.ActorId.Should().Be(member.Id);
        entry.ActorRole.Should().Be(AuditActorRole.Member);
        entry.Action.Should().Be(AuditAction.MemberDeleted);
        entry.TargetId.Should().Be(member.Id.ToString());
        entry.Details.Should().Be("by=self");
    }

    [Fact]
    public async Task Given_SuspendedMember_When_AdminDeletesThem_Then_EveryEntryAboutThemRemains()
    {
        // Arrange
        var member = NewMember();
        await SeedAsync(member);
        AuthenticateAs(AdminId, "Admin");
        var suspend = await Client.PostAsJsonAsync(
            $"/api/v1/moderation/members/{member.Id}/suspend", new SuspendMemberRequest(Reason, null), Json);
        suspend.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Act
        var response = await Client.DeleteAsync($"/api/v1/members/{member.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await QueryDbAsync(db => db.Set<Member>().AnyAsync(m => m.Id == member.Id))).Should().BeFalse();

        var entries = await EntriesAsync();
        entries.Select(e => e.Action).Should().BeEquivalentTo([AuditAction.MemberSuspended, AuditAction.MemberDeleted]);
        entries.Should().OnlyContain(e => e.TargetType == AuditTargetType.Member && e.TargetId == member.Id.ToString());
    }

    [Fact]
    public async Task Given_Category_When_AdminUpdatesIt_Then_SavesCategoryUpdatedEntryWithTheChanges()
    {
        // Arrange
        AuthenticateAs(AdminId, "Admin");
        var request = new UpdateCategoryRequest("  Manuale de curs  ", "Doar manuale universitare", true);

        // Act
        var response = await Client.PutAsJsonAsync("/api/v1/categories/textbook", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        var saved = await QueryDbAsync(db =>
            db.Set<Api.Domain.Categories.ListingCategory>().AsNoTracking().SingleAsync(c => c.Key == Category.Textbook));
        saved.DisplayName.Should().Be("Manuale de curs");

        var entry = (await EntriesAsync()).Should().ContainSingle().Subject;
        entry.ActorId.Should().Be(AdminId);
        entry.ActorRole.Should().Be(AuditActorRole.Admin);
        entry.Action.Should().Be(AuditAction.CategoryUpdated);
        entry.TargetType.Should().Be(AuditTargetType.Category);
        entry.TargetId.Should().Be("Textbook");
        entry.Details.Should().Be("displayName: 'Manuale' -> 'Manuale de curs'; description changed");
    }

    [Fact]
    public async Task Given_ValidRequest_When_AdminCreatesPickupPoint_Then_SavesPickupPointCreatedEntry()
    {
        // Arrange
        AuthenticateAs(AdminId, "Admin");
        var request = new CreatePickupPointRequest("  Biblioteca Centrală  ", PickupPointKind.Library, 45.75, 21.23);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/pickup-points", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreatePickupPointResponse>(Json);
        var saved = await QueryDbAsync(db => db.Set<PickupPoint>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(body!.Id);

        var entry = (await EntriesAsync()).Should().ContainSingle().Subject;
        entry.ActorId.Should().Be(AdminId);
        entry.ActorRole.Should().Be(AuditActorRole.Admin);
        entry.Action.Should().Be(AuditAction.PickupPointCreated);
        entry.TargetType.Should().Be(AuditTargetType.PickupPoint);
        entry.TargetId.Should().Be(body.Id.ToString());
        entry.Details.Should().Be("name='Biblioteca Centrală'; kind=Library; isActive=true");
    }

    [Fact]
    public async Task Given_PaidCheckout_When_StripeWebhookArrives_Then_SavesPaymentSucceededEntryBySystem()
    {
        // Arrange
        const string sessionId = "cs_test_audit_paid";
        var listing = ActiveListing();
        var payment = Payment.Create(listing.Id, SellerId, sessionId, 1000, "ron", CreatedAt).Value;
        await SeedAsync(listing, payment);

        // Act
        var response = await Client.SendAsync(WebhookRequest(sessionId, isPaid: true));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var savedPayment = await QueryDbAsync(db => db.Set<Payment>().AsNoTracking().SingleAsync());
        savedPayment.Status.Should().Be(PaymentStatus.Succeeded);

        var entry = (await EntriesAsync()).Should().ContainSingle().Subject;
        entry.ActorId.Should().BeNull();
        entry.ActorRole.Should().Be(AuditActorRole.System);
        entry.Action.Should().Be(AuditAction.PaymentSucceeded);
        entry.TargetType.Should().Be(AuditTargetType.Payment);
        entry.TargetId.Should().Be(payment.Id.ToString());
        entry.Details.Should().StartWith($"listing={listing.Id}; amountMinor=1000; currency=ron; promotedUntil=");
        entry.Details.Should().NotContain(sessionId);
        entry.OccurredAt.Should().Be(savedPayment.CompletedAt!.Value);
    }

    [Fact]
    public async Task Given_UnpaidCheckout_When_StripeWebhookArrives_Then_SavesPaymentFailedEntryBySystem()
    {
        // Arrange
        const string sessionId = "cs_test_audit_unpaid";
        var listing = ActiveListing();
        var payment = Payment.Create(listing.Id, SellerId, sessionId, 1000, "ron", CreatedAt).Value;
        await SeedAsync(listing, payment);

        // Act
        var response = await Client.SendAsync(WebhookRequest(sessionId, isPaid: false));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var savedPayment = await QueryDbAsync(db => db.Set<Payment>().AsNoTracking().SingleAsync());
        savedPayment.Status.Should().Be(PaymentStatus.Failed);

        var entry = (await EntriesAsync()).Should().ContainSingle().Subject;
        entry.ActorId.Should().BeNull();
        entry.ActorRole.Should().Be(AuditActorRole.System);
        entry.Action.Should().Be(AuditAction.PaymentFailed);
        entry.TargetId.Should().Be(payment.Id.ToString());
        entry.Details.Should().Be($"listing={listing.Id}; amountMinor=1000; currency=ron");
    }

    [Fact]
    public async Task Given_AuditInsertFailsInTheDatabase_When_AdminSuspendsMember_Then_Returns500AndTheSuspensionIsNotSaved()
    {
        // Arrange: in this test's own database only, the audit table refuses this one action, so the commit
        // fails on the audit row; the member's change is in the same transaction and must be rolled back too.
        var member = NewMember();
        await SeedAsync(member);
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
            await db.Database.ExecuteSqlRawAsync(
                """ALTER TABLE "AuditEntries" ADD CONSTRAINT "CK_Test_NoSuspension" CHECK ("Action" <> 'MemberSuspended')""");
        }
        AuthenticateAs(AdminId, "Admin");
        var url = $"/api/v1/moderation/members/{member.Id}/suspend";

        // Act
        var response = await Client.PostAsJsonAsync(url, new SuspendMemberRequest(Reason, null), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Server.Error");
        problem.Instance.Should().Be(url);

        var saved = await MemberAsync(member.Id);
        saved.SuspendedAt.Should().BeNull();
        saved.SuspendedById.Should().BeNull();
        (await EntriesAsync()).Should().BeEmpty();
    }
}
