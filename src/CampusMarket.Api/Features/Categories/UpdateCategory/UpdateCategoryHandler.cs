using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Categories;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Features.Categories.UpdateCategory;

public sealed class UpdateCategoryHandler(
    ICategoryRepository repository,
    IAuditLogRepository auditLog,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<UpdateCategoryCommand, Category>
{
    public async Task<Result<Category>> HandleAsync(
        UpdateCategoryCommand command, CancellationToken ct)
    {
        // Matched by name only: Enum.TryParse would also accept numbers ("1"), which are not keys.
        var key = Enum.GetValues<Category>()
            .Cast<Category?>()
            .FirstOrDefault(c => string.Equals(c.ToString(), command.Category, StringComparison.OrdinalIgnoreCase));

        // All the categories are loaded, because the "last active" rule needs the other ones.
        var categories = await repository.GetAllAsync(ct);
        var category = categories.FirstOrDefault(c => c.Key == key);

        if (category is null)
            return Result<Category>.Failure(ListingCategory.NotFound(command.Category));

        if (command.IsActive is not { } isActive)
            return Result<Category>.Failure(
                Error.Validation("Category.IsActiveRequired", "isActive is required."));

        var before = (category.DisplayName, category.Description, category.IsActive);

        var updated = category.Update(command.DisplayName, command.Description, isActive, categories);

        if (updated.IsFailure)
            return Result<Category>.Failure(updated.Error);

        repository.Update(category);
        auditLog.AddIfValid(AuditEntry.Create(new AuditEntry.NewAuditEntry(
            timeProvider.GetUtcNow(), command.AdminId, AuditActorRole.Admin, AuditAction.CategoryUpdated,
            AuditTargetType.Category, category.Key.ToString(), Changes(before, category))));
        await unitOfWork.CommitAsync(ct);

        return category.Key;
    }

    // Only what changed; the description is free text, so only the fact that it changed is kept.
    private static string Changes(
        (string DisplayName, string? Description, bool IsActive) before, ListingCategory after)
    {
        var changes = new List<string>();
        if (before.DisplayName != after.DisplayName)
            changes.Add($"displayName: '{before.DisplayName}' -> '{after.DisplayName}'");
        if (before.Description != after.Description)
            changes.Add("description changed");
        if (before.IsActive != after.IsActive)
            changes.Add($"isActive: {(before.IsActive ? "true" : "false")} -> {(after.IsActive ? "true" : "false")}");

        return changes.Count == 0 ? "no changes" : string.Join("; ", changes);
    }
}
