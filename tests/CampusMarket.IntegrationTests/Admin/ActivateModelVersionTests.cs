using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Infrastructure.ML.Versions;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarket.IntegrationTests.Admin;

// POST /api/v1/admin/ml/models/{model}/versions/{versionId}/activate. The host registered and loaded v0 of each
// model at startup; "loaded" is read from the host's IActiveModels singleton (the model the API predicts with).
public sealed class ActivateModelVersionTests : IntegrationTestBase
{
    private static readonly Guid StudentId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static string ActivateUrl(string model, Guid versionId) =>
        $"/api/v1/admin/ml/models/{model}/versions/{versionId}/activate";

    private IActiveModels ActiveModels => Factory.Services.GetRequiredService<IActiveModels>();

    private Task<ModelVersion> VersionAsync(Guid id) =>
        QueryDbAsync(db => db.Set<ModelVersion>().AsNoTracking().SingleAsync(v => v.Id == id));

    private Task<ModelVersion> V0Async(MlModel model) =>
        QueryDbAsync(db => db.Set<ModelVersion>().AsNoTracking().SingleAsync(v => v.Model == model && v.Version == 0));

    private Task<List<Guid>> ActiveIdsAsync(MlModel model) =>
        QueryDbAsync(db => db.Set<ModelVersion>().AsNoTracking()
            .Where(v => v.Model == model && v.IsActive).Select(v => v.Id).ToListAsync());

    private Task<List<AuditEntry>> EntriesAsync() =>
        QueryDbAsync(db => db.Set<AuditEntry>().AsNoTracking().OrderBy(e => e.OccurredAt).ToListAsync());

    private async Task<ModelVersion> SeedAcceptedAsync(MlModel model, int version, byte[] content, ModelSettings settings)
    {
        var accepted = TestModelVersions.Accepted(model, version, content, settings);
        await SeedAsync(accepted, TestModelVersions.ArtifactOf(accepted, content));
        return accepted;
    }

    // A failed activation changes nothing: v0 still active (database and memory), the other version untouched, no audit.
    private async Task AssertNothingChangedAsync(ModelVersion v0, ModelVersion other)
    {
        (await ActiveIdsAsync(v0.Model)).Should().Equal(v0.Id);
        (await VersionAsync(v0.Id)).ActivatedAt.Should().Be(v0.ActivatedAt);
        var saved = await VersionAsync(other.Id);
        saved.IsActive.Should().Be(other.IsActive);
        saved.ActivatedAt.Should().Be(other.ActivatedAt);
        ActiveModels.ActiveVersionId(v0.Model).Should().Be(v0.Id);
        (await EntriesAsync()).Should().BeEmpty();
    }

    private static void ShouldBeActivation(AuditEntry entry, Guid targetId, string details)
    {
        entry.ActorId.Should().Be(AdminId);
        entry.ActorRole.Should().Be(AuditActorRole.Admin);
        entry.Action.Should().Be(AuditAction.ModelVersionActivated);
        entry.TargetType.Should().Be(AuditTargetType.ModelVersion);
        entry.TargetId.Should().Be(targetId.ToString());
        entry.Details.Should().Be(details);
    }

    [Fact]
    public async Task Given_NoToken_When_ActivatingModelVersion_Then_Returns401()
    {
        // Arrange
        var accepted = await SeedAcceptedAsync(MlModel.Category, 1, TestModelVersions.ShippedBytes(MlModel.Category), ModelSettings.None);
        var v0 = await V0Async(MlModel.Category);
        var url = ActivateUrl("Category", accepted.Id);

        // Act
        var response = await Client.PostAsync(url, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Auth.Unauthorized");
        problem.Instance.Should().Be(url);
        await AssertNothingChangedAsync(v0, accepted);
    }

    [Fact]
    public async Task Given_Member_When_ActivatingModelVersion_Then_Returns403()
    {
        // Arrange
        var accepted = await SeedAcceptedAsync(MlModel.Category, 1, TestModelVersions.ShippedBytes(MlModel.Category), ModelSettings.None);
        var v0 = await V0Async(MlModel.Category);
        AuthenticateAs(StudentId);

        // Act
        var response = await Client.PostAsync(ActivateUrl("Category", accepted.Id), null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Auth.Forbidden");
        await AssertNothingChangedAsync(v0, accepted);
    }

    [Fact]
    public async Task Given_AcceptedCategoryVersion_When_AdminActivatesIt_Then_Returns204MovesTheActiveFlagLoadsItAndAudits()
    {
        // Arrange
        var accepted = await SeedAcceptedAsync(
            MlModel.Category, 1, TestModelVersions.ShippedBytes(MlModel.Category), new ModelSettings(MinConfidence: 0.55));
        var v0 = await V0Async(MlModel.Category);
        AuthenticateAs(AdminId, "Admin");
        var before = DateTimeOffset.UtcNow;

        // Act
        var response = await Client.PostAsync(ActivateUrl("Category", accepted.Id), null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        (await ActiveIdsAsync(MlModel.Category)).Should().Equal(accepted.Id);
        var savedV0 = await VersionAsync(v0.Id);
        savedV0.IsActive.Should().BeFalse();
        savedV0.ActivatedAt.Should().Be(v0.ActivatedAt);
        var saved = await VersionAsync(accepted.Id);
        saved.ActivatedBy.Should().Be(AdminId);
        saved.ActivatedAt.Should().BeOnOrAfter(before.ToMicroseconds()).And.BeOnOrBefore(DateTimeOffset.UtcNow);

        ActiveModels.ActiveVersionId(MlModel.Category).Should().Be(accepted.Id);
        ActiveModels.CategoryMinConfidence.Should().Be(0.55);
        ActiveModels.ActiveVersionId(MlModel.Spam).Should().Be((await V0Async(MlModel.Spam)).Id);

        var entry = (await EntriesAsync()).Should().ContainSingle().Subject;
        ShouldBeActivation(entry, accepted.Id, "v0 -> v1");
        entry.OccurredAt.Should().Be(saved.ActivatedAt);
    }

    [Fact]
    public async Task Given_AcceptedSpamVersion_When_AdminActivatesIt_Then_ItsThresholdIsUsed()
    {
        // Arrange
        var accepted = await SeedAcceptedAsync(
            MlModel.Spam, 1, TestModelVersions.ShippedBytes(MlModel.Spam), new ModelSettings(Threshold: 0.35));
        var categoryV0 = await V0Async(MlModel.Category);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.PostAsync(ActivateUrl("spam", accepted.Id), null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ActiveIdsAsync(MlModel.Spam)).Should().Equal(accepted.Id);
        (await ActiveIdsAsync(MlModel.Category)).Should().Equal(categoryV0.Id);
        ActiveModels.ActiveVersionId(MlModel.Spam).Should().Be(accepted.Id);
        ActiveModels.SpamThreshold.Should().Be(0.35);
        ShouldBeActivation((await EntriesAsync()).Should().ContainSingle().Subject, accepted.Id, "v0 -> v1");
    }

    [Fact]
    public async Task Given_AcceptedVersionActive_When_AdminRollsBackToV0_Then_V0IsActiveAndLoadedAgain()
    {
        // Arrange: activate v1 through the API first.
        var accepted = await SeedAcceptedAsync(
            MlModel.Category, 1, TestModelVersions.ShippedBytes(MlModel.Category), new ModelSettings(MinConfidence: 0.55));
        var v0 = await V0Async(MlModel.Category);
        AuthenticateAs(AdminId, "Admin");
        var first = await Client.PostAsync(ActivateUrl("Category", accepted.Id), null);
        first.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Act
        var response = await Client.PostAsync(ActivateUrl("Category", v0.Id), null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        (await ActiveIdsAsync(MlModel.Category)).Should().Equal(v0.Id);
        var savedV0 = await VersionAsync(v0.Id);
        savedV0.ActivatedBy.Should().Be(AdminId);
        savedV0.ActivatedAt.Should().BeAfter(v0.ActivatedAt!.Value);
        var savedV1 = await VersionAsync(accepted.Id);
        savedV1.IsActive.Should().BeFalse();
        savedV1.ActivatedBy.Should().Be(AdminId);

        ActiveModels.ActiveVersionId(MlModel.Category).Should().Be(v0.Id);
        // BuiltIn has no settings of its own: appsettings applies again.
        ActiveModels.CategoryMinConfidence.Should().NotBe(0.55);

        var entries = await EntriesAsync();
        entries.Should().HaveCount(2);
        ShouldBeActivation(entries[0], accepted.Id, "v0 -> v1");
        ShouldBeActivation(entries[1], v0.Id, "v1 -> v0");
    }

    [Fact]
    public async Task Given_UnknownVersionId_When_ActivatingModelVersion_Then_Returns404()
    {
        // Arrange
        var accepted = await SeedAcceptedAsync(MlModel.Category, 1, TestModelVersions.ShippedBytes(MlModel.Category), ModelSettings.None);
        var v0 = await V0Async(MlModel.Category);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.PostAsync(ActivateUrl("Category", Guid.NewGuid()), null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("ModelVersion.NotFound");
        await AssertNothingChangedAsync(v0, accepted);
    }

    [Fact]
    public async Task Given_VersionOfTheOtherModel_When_ActivatingItUnderCategory_Then_Returns404()
    {
        // Arrange
        var spam = await SeedAcceptedAsync(MlModel.Spam, 1, TestModelVersions.ShippedBytes(MlModel.Spam), ModelSettings.None);
        var categoryV0 = await V0Async(MlModel.Category);
        var spamV0 = await V0Async(MlModel.Spam);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.PostAsync(ActivateUrl("Category", spam.Id), null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("ModelVersion.NotFound");
        (await ActiveIdsAsync(MlModel.Category)).Should().Equal(categoryV0.Id);
        await AssertNothingChangedAsync(spamV0, spam);
    }

    [Fact]
    public async Task Given_UnknownModelInTheRoute_When_ActivatingModelVersion_Then_Returns404()
    {
        // Arrange
        var accepted = await SeedAcceptedAsync(MlModel.Category, 1, TestModelVersions.ShippedBytes(MlModel.Category), ModelSettings.None);
        var v0 = await V0Async(MlModel.Category);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.PostAsync(ActivateUrl("Banana", accepted.Id), null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("ModelVersion.NotFound");
        await AssertNothingChangedAsync(v0, accepted);
    }

    [Fact]
    public async Task Given_RejectedVersion_When_ActivatingIt_Then_Returns400()
    {
        // Arrange
        var rejected = TestModelVersions.Rejected(MlModel.Category, 1);
        await SeedAsync(rejected);
        var v0 = await V0Async(MlModel.Category);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.PostAsync(ActivateUrl("Category", rejected.Id), null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("ModelVersion.Rejected");
        await AssertNothingChangedAsync(v0, rejected);
    }

    [Fact]
    public async Task Given_BuiltInVersionWhoseFileIsNoLongerShipped_When_ActivatingIt_Then_Returns400Unavailable()
    {
        // Arrange
        var stale = ModelVersion.CreateBuiltIn(MlModel.Category, 1, TestModelVersions.StaleSha, TestModelVersions.CreatedAt).Value;
        await SeedAsync(stale);
        var v0 = await V0Async(MlModel.Category);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.PostAsync(ActivateUrl("Category", stale.Id), null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("ModelVersion.Unavailable");
        await AssertNothingChangedAsync(v0, stale);
    }

    [Fact]
    public async Task Given_ActiveVersion_When_ActivatingItAgain_Then_Returns409()
    {
        // Arrange
        var accepted = await SeedAcceptedAsync(MlModel.Category, 1, TestModelVersions.ShippedBytes(MlModel.Category), ModelSettings.None);
        var v0 = await V0Async(MlModel.Category);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.PostAsync(ActivateUrl("Category", v0.Id), null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("ModelVersion.AlreadyActive");
        await AssertNothingChangedAsync(v0, accepted);
    }

    [Fact]
    public async Task Given_AcceptedVersionWithCorruptArtifact_When_ActivatingIt_Then_Returns500AndThePreviousVersionIsRestored()
    {
        // Arrange: the artifact matches the version's SHA-256, but it is not an ML.NET model.
        var corrupt = await SeedAcceptedAsync(MlModel.Category, 1, TestModelVersions.CorruptBytes(), ModelSettings.None);
        var v0 = await V0Async(MlModel.Category);
        AuthenticateAs(AdminId, "Admin");
        var url = ActivateUrl("Category", corrupt.Id);

        // Act
        var response = await Client.PostAsync(url, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Server.Error");
        problem.Instance.Should().Be(url);

        (await ActiveIdsAsync(MlModel.Category)).Should().Equal(v0.Id);
        var savedV0 = await VersionAsync(v0.Id);
        savedV0.ActivatedBy.Should().Be(AdminId);
        var savedCorrupt = await VersionAsync(corrupt.Id);
        savedCorrupt.IsActive.Should().BeFalse();
        savedCorrupt.ActivatedBy.Should().Be(AdminId);

        ActiveModels.ActiveVersionId(MlModel.Category).Should().Be(v0.Id);

        var entries = await EntriesAsync();
        entries.Should().HaveCount(2);
        ShouldBeActivation(entries[0], corrupt.Id, "v0 -> v1");
        ShouldBeActivation(entries[1], v0.Id, "v1 -> v0 (restored: v1 could not be loaded)");
        entries[1].OccurredAt.Should().Be(savedV0.ActivatedAt);
    }

    [Fact]
    public async Task Given_AcceptedVersion_When_ActivatingIt_Then_ThePoolIsToldToReloadAndGetsTheNewModel()
    {
        // Arrange: the tokens and the model the prediction pools hold before the activation.
        var accepted = await SeedAcceptedAsync(MlModel.Category, 1, TestModelVersions.ShippedBytes(MlModel.Category), ModelSettings.None);
        var registry = Factory.Services.GetRequiredService<ActiveModelRegistry>();
        var categoryToken = registry.GetReloadToken(MlModel.Category);
        var spamToken = registry.GetReloadToken(MlModel.Spam);
        var previousTransformer = registry.GetTransformer(MlModel.Category);
        categoryToken.HasChanged.Should().BeFalse();
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.PostAsync(ActivateUrl("Category", accepted.Id), null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        categoryToken.HasChanged.Should().BeTrue();
        spamToken.HasChanged.Should().BeFalse();
        registry.GetReloadToken(MlModel.Category).HasChanged.Should().BeFalse();
        var transformer = registry.GetTransformer(MlModel.Category);
        transformer.Should().BeSameAs(registry.Get(MlModel.Category)!.Transformer).And.NotBeSameAs(previousTransformer);
        (await ActiveIdsAsync(MlModel.Category)).Should().Equal(accepted.Id);
        ActiveModels.ActiveVersionId(MlModel.Category).Should().Be(accepted.Id);
    }

    // Real ML.NET models that load but fail the check made right after loading (TestMlModels).
    public static TheoryData<MlModel, string> InvalidModels => new()
    {
        { MlModel.Category, "UnknownLabel" },
        { MlModel.Category, "EmptyScore" },
        { MlModel.Spam, "NaN" },
        { MlModel.Spam, "Negative" },
        { MlModel.Spam, "AboveOne" }
    };

    private static byte[] InvalidModel(string kind) => kind switch
    {
        "UnknownLabel" => TestMlModels.CategoryWithUnknownLabel(),
        "EmptyScore" => TestMlModels.CategoryWithEmptyScore(),
        "NaN" => TestMlModels.SpamWithProbability(float.NaN),
        "Negative" => TestMlModels.SpamWithProbability(-0.5f),
        "AboveOne" => TestMlModels.SpamWithProbability(1.5f),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };

    [Theory]
    [MemberData(nameof(InvalidModels))]
    public async Task Given_AcceptedVersionWhoseModelFailsTheCheck_When_ActivatingIt_Then_Returns500AndThePreviousVersionIsRestored(
        MlModel model, string kind)
    {
        // Arrange
        var invalid = await SeedAcceptedAsync(model, 1, InvalidModel(kind), ModelSettings.None);
        var v0 = await V0Async(model);
        var otherModel = model == MlModel.Category ? MlModel.Spam : MlModel.Category;
        var otherV0 = await V0Async(otherModel);
        AuthenticateAs(AdminId, "Admin");
        var url = ActivateUrl(model.ToString(), invalid.Id);

        // Act
        var response = await Client.PostAsync(url, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Server.Error");

        (await ActiveIdsAsync(model)).Should().Equal(v0.Id);
        (await VersionAsync(invalid.Id)).IsActive.Should().BeFalse();
        ActiveModels.ActiveVersionId(model).Should().Be(v0.Id);
        ActiveModels.ActiveVersionId(otherModel).Should().Be(otherV0.Id);

        var entries = await EntriesAsync();
        entries.Should().HaveCount(2);
        ShouldBeActivation(entries[0], invalid.Id, "v0 -> v1");
        ShouldBeActivation(entries[1], v0.Id, "v1 -> v0 (restored: v1 could not be loaded)");
    }
}
