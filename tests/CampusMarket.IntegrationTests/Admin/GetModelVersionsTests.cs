using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Features.Admin.ModelVersions.GetModelVersions;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Admin;

// GET /api/v1/admin/ml/models/{model}/versions. The host registered the shipped files as v0 at startup.
public sealed class GetModelVersionsTests : IntegrationTestBase
{
    private const string CategoryUrl = "/api/v1/admin/ml/models/Category/versions";

    private static readonly Guid StudentId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private Task<List<ModelVersion>> VersionsAsync() =>
        QueryDbAsync(db => db.Set<ModelVersion>().AsNoTracking().OrderBy(v => v.Model).ThenBy(v => v.Version).ToListAsync());

    private Task<ModelVersion> V0Async(MlModel model) =>
        QueryDbAsync(db => db.Set<ModelVersion>().AsNoTracking().SingleAsync(v => v.Model == model && v.Version == 0));

    private async Task AssertNothingChangedAsync(int versions)
    {
        (await QueryDbAsync(db => db.Set<ModelVersion>().CountAsync())).Should().Be(versions);
        (await QueryDbAsync(db => db.Set<AuditEntry>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_NoToken_When_GettingModelVersions_Then_Returns401()
    {
        // Act
        var response = await Client.GetAsync(CategoryUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Auth.Unauthorized");
        problem.Instance.Should().Be(CategoryUrl);
        await AssertNothingChangedAsync(versions: 2);
    }

    [Fact]
    public async Task Given_Member_When_GettingModelVersions_Then_Returns403()
    {
        // Arrange
        AuthenticateAs(StudentId);

        // Act
        var response = await Client.GetAsync(CategoryUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Auth.Forbidden");
        await AssertNothingChangedAsync(versions: 2);
    }

    [Theory]
    [InlineData("Banana")]
    [InlineData("1")]
    [InlineData("Price")]
    public async Task Given_UnknownModel_When_GettingModelVersions_Then_Returns404(string model)
    {
        // Arrange
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"/api/v1/admin/ml/models/{model}/versions");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("ModelVersion.UnknownModel");
        await AssertNothingChangedAsync(versions: 2);
    }

    [Theory]
    [InlineData("Category", MlModel.Category)]
    [InlineData("category", MlModel.Category)]
    [InlineData("SPAM", MlModel.Spam)]
    public async Task Given_FreshStartup_When_GettingModelVersions_Then_ReturnsTheBuiltInV0ActiveAndLoaded(string route, MlModel model)
    {
        // Arrange
        AuthenticateAs(AdminId, "Admin");
        var v0 = await V0Async(model);

        // Act
        var response = await Client.GetAsync($"/api/v1/admin/ml/models/{route}/versions");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetModelVersionsResponse>(Json);
        body!.Model.Should().Be(model);
        body.ActiveVersionId.Should().Be(v0.Id);
        body.LoadedVersionId.Should().Be(v0.Id);
        var item = body.Versions.Should().ContainSingle().Subject;
        item.Id.Should().Be(v0.Id);
        item.Version.Should().Be(0);
        item.Status.Should().Be(ModelVersionStatus.BuiltIn);
        item.IsActive.Should().BeTrue();
        item.Available.Should().BeTrue();
        item.RunId.Should().BeNull();
        item.CreatedBy.Should().BeNull();
        item.Algorithm.Should().Be(ModelVersion.BuiltInAlgorithm);
        item.Settings.Should().Be(ModelSettings.None);
        item.Metrics.Should().BeNull();
        item.GateReasons.Should().BeEmpty();
        item.TrainRowCount.Should().BeNull();
        item.FeedbackRowCount.Should().BeNull();
        item.DatasetSha256.Should().BeNull();
        item.ModelSha256.Should().Be(TestModelVersions.ShippedSha(model));
        item.CreatedAt.Should().Be(v0.CreatedAt);
        item.ActivatedAt.Should().Be(v0.ActivatedAt);
        item.ActivatedBy.Should().BeNull();
        await AssertNothingChangedAsync(versions: 2);
    }

    [Fact]
    public async Task Given_AcceptedRejectedAndStaleBuiltInVersions_When_GettingModelVersions_Then_ReturnsThemNewestFirstWithAvailability()
    {
        // Arrange
        var content = TestModelVersions.ShippedBytes(MlModel.Category);
        var accepted = TestModelVersions.Accepted(MlModel.Category, 1, content, new ModelSettings(MinConfidence: 0.55));
        var rejected = TestModelVersions.Rejected(MlModel.Category, 2);
        var stale = ModelVersion.CreateBuiltIn(MlModel.Category, 3, TestModelVersions.StaleSha, TestModelVersions.CreatedAt).Value;
        await SeedAsync(accepted, TestModelVersions.ArtifactOf(accepted, content), rejected, stale);
        var v0 = await V0Async(MlModel.Category);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync(CategoryUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetModelVersionsResponse>(Json);
        body!.ActiveVersionId.Should().Be(v0.Id);
        body.LoadedVersionId.Should().Be(v0.Id);
        body.Versions.Select(v => v.Id).Should().Equal(stale.Id, rejected.Id, accepted.Id, v0.Id);
        body.Versions.Select(v => v.Available).Should().Equal(false, true, true, true);
        body.Versions.Select(v => v.IsActive).Should().Equal(false, false, false, true);

        var acceptedItem = body.Versions[2];
        acceptedItem.Status.Should().Be(ModelVersionStatus.Accepted);
        acceptedItem.RunId.Should().Be(TestModelVersions.RunId);
        acceptedItem.CreatedBy.Should().Be(TestModelVersions.CreatedBy);
        acceptedItem.CreatedAt.Should().Be(accepted.CreatedAt);
        acceptedItem.Algorithm.Should().Be("SdcaMaximumEntropy");
        acceptedItem.Settings.Should().Be(new ModelSettings(MinConfidence: 0.55));
        acceptedItem.Metrics!.Value.GetProperty("candidate").GetProperty("macroF1").GetDouble().Should().Be(0.71);
        acceptedItem.GateReasons.Should().BeEmpty();
        acceptedItem.TrainRowCount.Should().Be(1200);
        acceptedItem.FeedbackRowCount.Should().Be(40);
        acceptedItem.ModelSha256.Should().Be(TestModelVersions.ShippedSha(MlModel.Category));

        var rejectedItem = body.Versions[1];
        rejectedItem.Status.Should().Be(ModelVersionStatus.Rejected);
        rejectedItem.GateReasons.Should().Equal("Macro F1 0.41 is below the active version's 0.62");

        body.Versions[0].Status.Should().Be(ModelVersionStatus.BuiltIn);
        body.Versions[0].ModelSha256.Should().Be(TestModelVersions.StaleSha);

        var saved = await VersionsAsync();
        saved.Should().HaveCount(5);
        saved.Where(v => v.IsActive).Select(v => v.Version).Should().Equal(0, 0);
        (await QueryDbAsync(db => db.Set<AuditEntry>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_SpamVersions_When_GettingCategoryVersions_Then_OnlyCategoryVersionsAreReturned()
    {
        // Arrange
        var content = TestModelVersions.ShippedBytes(MlModel.Spam);
        var spam = TestModelVersions.Accepted(MlModel.Spam, 1, content, new ModelSettings(Threshold: 0.35));
        await SeedAsync(spam, TestModelVersions.ArtifactOf(spam, content));
        var v0 = await V0Async(MlModel.Category);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync(CategoryUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetModelVersionsResponse>(Json);
        body!.Versions.Select(v => v.Id).Should().Equal(v0.Id);
        await AssertNothingChangedAsync(versions: 3);
    }

    [Fact]
    public async Task Given_VersionWhoseSettingsAreJsonNull_When_GettingModelVersions_Then_ItHasNoSettings()
    {
        // Arrange: the Settings column holds the JSON value null (not SQL NULL: the column is required).
        var content = TestModelVersions.ShippedBytes(MlModel.Category);
        var accepted = TestModelVersions.Accepted(MlModel.Category, 1, content, new ModelSettings(MinConfidence: 0.55));
        await SeedAsync(accepted, TestModelVersions.ArtifactOf(accepted, content));
        await QueryDbAsync(db => db.Database.ExecuteSqlAsync(
            $"""UPDATE "ModelVersions" SET "Settings" = 'null'::jsonb WHERE "Id" = {accepted.Id}"""));
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync(CategoryUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetModelVersionsResponse>(Json);
        var item = body!.Versions.Should().ContainSingle(v => v.Id == accepted.Id).Subject;
        item.Settings.Should().Be(ModelSettings.None);
        (await QueryDbAsync(db => db.Set<ModelVersion>().AsNoTracking().SingleAsync(v => v.Id == accepted.Id)))
            .Settings.Should().Be(ModelSettings.None);
        await AssertNothingChangedAsync(versions: 3);
    }
}
