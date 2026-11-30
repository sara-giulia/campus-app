using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Features.Categories.UpdateCategory;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Categories.UpdateCategory;

public class UpdateCategoryHandlerAuditTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private static UpdateCategoryHandler BuildHandler(FakeCategoryRepository categories, FakeAuditLogRepository auditLog) =>
        new(categories, auditLog, new FakeUnitOfWork(), new FixedTimeProvider(Now));

    [Fact]
    public async Task Given_NewDisplayName_When_Updating_Then_RecordsCategoryUpdatedWithTheNameChange()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakeCategoryRepository(), auditLog);

        var result = await handler.HandleAsync(
            new UpdateCategoryCommand("textbook", "Manuale noi", null, true, AdminId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = auditLog.Items.Should().ContainSingle().Subject;
        entry.OccurredAt.Should().Be(Now);
        entry.ActorId.Should().Be(AdminId);
        entry.ActorRole.Should().Be(AuditActorRole.Admin);
        entry.Action.Should().Be(AuditAction.CategoryUpdated);
        entry.TargetType.Should().Be(AuditTargetType.Category);
        entry.TargetId.Should().Be("Textbook");
        entry.Details.Should().Be("displayName: 'Manuale' -> 'Manuale noi'");
    }

    [Fact]
    public async Task Given_NewDescription_When_Updating_Then_RecordsOnlyThatTheDescriptionChanged()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakeCategoryRepository(), auditLog);

        var result = await handler.HandleAsync(
            new UpdateCategoryCommand("Textbook", "Manuale", "Cărți pentru cursuri", true, AdminId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.Items.Should().ContainSingle().Which.Details.Should().Be("description changed");
    }

    [Fact]
    public async Task Given_ActiveCategory_When_Deactivating_Then_RecordsIsActiveTrueToFalse()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakeCategoryRepository(), auditLog);

        var result = await handler.HandleAsync(
            new UpdateCategoryCommand("Textbook", "Manuale", null, false, AdminId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.Items.Should().ContainSingle().Which.Details.Should().Be("isActive: true -> false");
    }

    [Fact]
    public async Task Given_InactiveCategory_When_Reactivating_Then_RecordsIsActiveFalseToTrue()
    {
        var categories = new FakeCategoryRepository();
        categories.Deactivate(Category.Notes);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(categories, auditLog);

        var result = await handler.HandleAsync(
            new UpdateCategoryCommand("Notes", "Notițe", null, true, AdminId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = auditLog.Items.Should().ContainSingle().Subject;
        entry.TargetId.Should().Be("Notes");
        entry.Details.Should().Be("isActive: false -> true");
    }

    [Fact]
    public async Task Given_EveryValueChanged_When_Updating_Then_RecordsAllChangesInOrder()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakeCategoryRepository(), auditLog);

        var result = await handler.HandleAsync(
            new UpdateCategoryCommand("Textbook", "Manuale noi", "Cărți", false, AdminId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.Items.Should().ContainSingle().Which.Details.Should().Be(
            "displayName: 'Manuale' -> 'Manuale noi'; description changed; isActive: true -> false");
    }

    [Fact]
    public async Task Given_SameValues_When_Updating_Then_RecordsNoChanges()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakeCategoryRepository(), auditLog);

        var result = await handler.HandleAsync(
            new UpdateCategoryCommand("Textbook", "Manuale", null, true, AdminId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.Items.Should().ContainSingle().Which.Details.Should().Be("no changes");
    }

    [Fact]
    public async Task Given_UnknownKey_When_Updating_Then_RecordsNothing()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakeCategoryRepository(), auditLog);

        var result = await handler.HandleAsync(
            new UpdateCategoryCommand("Books", "Manuale", null, true, AdminId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Category.NotFound");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_MissingIsActive_When_Updating_Then_RecordsNothing()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakeCategoryRepository(), auditLog);

        var result = await handler.HandleAsync(
            new UpdateCategoryCommand("Textbook", "Manuale noi", null, null, AdminId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Category.IsActiveRequired");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_EmptyDisplayName_When_Updating_Then_RecordsNothing()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakeCategoryRepository(), auditLog);

        var result = await handler.HandleAsync(
            new UpdateCategoryCommand("Textbook", "   ", null, true, AdminId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Category.DisplayNameEmpty");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_EmptyAdminId_When_Updating_Then_UpdatesAndRecordsNothing()
    {
        var categories = new FakeCategoryRepository();
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(categories, auditLog);

        var result = await handler.HandleAsync(
            new UpdateCategoryCommand("Textbook", "Manuale noi", null, true, Guid.Empty), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        categories.Items[Category.Textbook].DisplayName.Should().Be("Manuale noi");
        auditLog.Items.Should().BeEmpty();
    }
}
