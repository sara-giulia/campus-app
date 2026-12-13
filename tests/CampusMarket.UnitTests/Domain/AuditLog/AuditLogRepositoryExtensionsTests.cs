using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Domain.AuditLog;

public class AuditLogRepositoryExtensionsTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private const string TargetId = "11111111-1111-1111-1111-111111111111";

    [Fact]
    public void Given_ValidEntry_When_AddingIfValid_Then_AddsIt()
    {
        var auditLog = new FakeAuditLogRepository();
        var entry = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, TargetId));

        auditLog.AddIfValid(entry);

        auditLog.Items.Should().ContainSingle().Which.Should().BeSameAs(entry.Value);
    }

    [Fact]
    public void Given_EntryWithEmptyActor_When_AddingIfValid_Then_AddsNothing()
    {
        var auditLog = new FakeAuditLogRepository();
        var entry = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, Guid.Empty, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, TargetId));

        auditLog.AddIfValid(entry);

        auditLog.Items.Should().BeEmpty();
    }
}
