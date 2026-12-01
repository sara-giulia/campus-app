using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Features.Admin.ModelVersions.GetModelVersions;
using CampusMarket.Api.Infrastructure.ML.Versions;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CampusMarket.IntegrationTests.Admin;

// ModelVersionStartup runs when a host starts. The base Factory already ran it once (v0 of each model);
// each test changes the database, then starts a second copy of the API on the same database
// (Factory.WithWebHostBuilder) and reads the history through that copy, whose own registry loaded the active version.
public sealed class ModelVersionStartupTests : IntegrationTestBase
{
    private const string CategoryUrl = "/api/v1/admin/ml/models/Category/versions";

    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private const string StartupCategory = "CampusMarket.Api.Infrastructure.ML.Versions.ModelVersionStartup";

    private WebApplicationFactory<Program> RestartedApi() => Factory.WithWebHostBuilder(_ => { });

    // A copy of the API whose logs are kept in the provider; modelsPath replaces Ml:ModelsPath when given
    // (with appsettings thresholds that differ from the defaults, so the fallback can be seen).
    private WebApplicationFactory<Program> RestartedApi(CapturingLoggerProvider logs, string? modelsPath = null) =>
        Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
            if (modelsPath is not null)
            {
                builder.UseSetting("Ml:ModelsPath", modelsPath);
                builder.UseSetting("Ml:Category:MinConfidence", "0.65");
                builder.UseSetting("Ml:Spam:Threshold", "0.45");
            }
        });

    private static ActiveModelRegistry RegistryOf(WebApplicationFactory<Program> api) =>
        api.Services.GetRequiredService<ActiveModelRegistry>();

    // The one Error entry ModelVersionStartup wrote for the model, with the exception that stopped it.
    private static CapturingLoggerProvider.Entry StartupFailure(CapturingLoggerProvider logs, MlModel model) =>
        logs.Entries.Should().ContainSingle(e =>
                e.Category == StartupCategory && e.Level == LogLevel.Error
                && e.Message == $"Could not register or load the active version of the {model} model.")
            .Subject;

    private static List<CapturingLoggerProvider.Entry> StartupErrors(CapturingLoggerProvider logs) =>
        logs.Entries.Where(e => e.Category == StartupCategory && e.Level == LogLevel.Error).ToList();

    // Only this version of the model is active: the others are deactivated first (unique index on the active version).
    private async Task ActivateOnlyAsync(MlModel model, int version)
    {
        await ExecuteSqlAsync($"""UPDATE "ModelVersions" SET "IsActive" = false WHERE "Model" = '{model}'""");
        await ExecuteSqlAsync($"""UPDATE "ModelVersions" SET "IsActive" = true WHERE "Model" = '{model}' AND "Version" = {version}""");
    }

    private static HttpClient AdminClient(WebApplicationFactory<Program> api)
    {
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(AdminId, "Admin"));
        return client;
    }

    private Task<List<ModelVersion>> VersionsAsync(MlModel model) =>
        QueryDbAsync(db => db.Set<ModelVersion>().AsNoTracking()
            .Where(v => v.Model == model).OrderBy(v => v.Version).ToListAsync());

    private Task<int> ExecuteSqlAsync(string sql) => QueryDbAsync(db => db.Database.ExecuteSqlRawAsync(sql));

    // The shipped file of an older deploy: v0 keeps a SHA-256 the file in ml-models no longer has.
    private Task<int> MakeV0StaleAsync(MlModel model) =>
        ExecuteSqlAsync($"""UPDATE "ModelVersions" SET "ModelSha256" = '{TestModelVersions.StaleSha}' WHERE "Model" = '{model}' AND "Version" = 0""");

    [Fact]
    public async Task Given_NoVersions_When_TheApiStarts_Then_TheShippedFilesBecomeActiveBuiltInV0()
    {
        // Arrange
        await ExecuteSqlAsync("""DELETE FROM "ModelVersions" """);
        var before = DateTimeOffset.UtcNow;
        await using var api = RestartedApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(CategoryUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetModelVersionsResponse>(Json);

        foreach (var model in Enum.GetValues<MlModel>())
        {
            var v0 = (await VersionsAsync(model)).Should().ContainSingle().Subject;
            v0.Version.Should().Be(0);
            v0.Status.Should().Be(ModelVersionStatus.BuiltIn);
            v0.IsActive.Should().BeTrue();
            v0.Algorithm.Should().Be(ModelVersion.BuiltInAlgorithm);
            v0.ModelSha256.Should().Be(TestModelVersions.ShippedSha(model));
            v0.Settings.Should().Be(ModelSettings.None);
            v0.RunId.Should().BeNull();
            v0.CreatedBy.Should().BeNull();
            v0.ActivatedBy.Should().BeNull();
            v0.ActivatedAt.Should().BeOnOrAfter(before.ToMicroseconds()).And.BeOnOrBefore(DateTimeOffset.UtcNow);
        }

        var categoryV0 = (await VersionsAsync(MlModel.Category)).Single();
        body!.ActiveVersionId.Should().Be(categoryV0.Id);
        body.LoadedVersionId.Should().Be(categoryV0.Id);
        body.Versions.Select(v => v.Id).Should().Equal(categoryV0.Id);
        (await QueryDbAsync(db => db.Set<AuditEntry>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_SameShippedFile_When_TheApiStartsAgain_Then_NoVersionIsAdded()
    {
        // Arrange
        var categoryV0 = (await VersionsAsync(MlModel.Category)).Single();
        var spamV0 = (await VersionsAsync(MlModel.Spam)).Single();
        await using var api = RestartedApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(CategoryUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetModelVersionsResponse>(Json);
        body!.LoadedVersionId.Should().Be(categoryV0.Id);
        body.Versions.Select(v => v.Id).Should().Equal(categoryV0.Id);

        var category = (await VersionsAsync(MlModel.Category)).Should().ContainSingle().Subject;
        category.IsActive.Should().BeTrue();
        category.ActivatedAt.Should().Be(categoryV0.ActivatedAt);
        (await VersionsAsync(MlModel.Spam)).Select(v => v.Id).Should().Equal(spamV0.Id);
    }

    [Fact]
    public async Task Given_NewShippedFileAndBuiltInActive_When_TheApiStarts_Then_ANewBuiltInVersionIsAddedAndActivated()
    {
        // Arrange
        await MakeV0StaleAsync(MlModel.Category);
        var spamV0 = (await VersionsAsync(MlModel.Spam)).Single();
        await using var api = RestartedApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(CategoryUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var versions = await VersionsAsync(MlModel.Category);
        versions.Select(v => v.Version).Should().Equal(0, 1);
        var (v0, v1) = (versions[0], versions[1]);
        v0.IsActive.Should().BeFalse();
        v1.IsActive.Should().BeTrue();
        v1.Status.Should().Be(ModelVersionStatus.BuiltIn);
        v1.ModelSha256.Should().Be(TestModelVersions.ShippedSha(MlModel.Category));
        v1.ActivatedBy.Should().BeNull();
        v1.ActivatedAt.Should().NotBeNull();

        var body = await response.Content.ReadFromJsonAsync<GetModelVersionsResponse>(Json);
        body!.ActiveVersionId.Should().Be(v1.Id);
        body.LoadedVersionId.Should().Be(v1.Id);
        body.Versions.Select(v => v.Id).Should().Equal(v1.Id, v0.Id);
        body.Versions.Select(v => v.Available).Should().Equal(true, false);

        // The Spam file did not change: nothing new for Spam.
        (await VersionsAsync(MlModel.Spam)).Select(v => v.Id).Should().Equal(spamV0.Id);
        (await QueryDbAsync(db => db.Set<AuditEntry>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_NewShippedFileAndAcceptedVersionActive_When_TheApiStarts_Then_ANewBuiltInVersionIsAddedButNotActivated()
    {
        // Arrange: an Admin had activated a retrained v1, then a deploy shipped a new file.
        var content = TestModelVersions.ShippedBytes(MlModel.Category);
        var accepted = TestModelVersions.Accepted(MlModel.Category, 1, content, new ModelSettings(MinConfidence: 0.55));
        await SeedAsync(accepted, TestModelVersions.ArtifactOf(accepted, content));
        await MakeV0StaleAsync(MlModel.Category);
        await ExecuteSqlAsync("""UPDATE "ModelVersions" SET "IsActive" = false WHERE "Model" = 'Category' AND "Version" = 0""");
        await ExecuteSqlAsync("""UPDATE "ModelVersions" SET "IsActive" = true WHERE "Model" = 'Category' AND "Version" = 1""");
        await using var api = RestartedApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(CategoryUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var versions = await VersionsAsync(MlModel.Category);
        versions.Select(v => v.Version).Should().Equal(0, 1, 2);
        versions.Where(v => v.IsActive).Select(v => v.Id).Should().Equal(accepted.Id);
        var v2 = versions[2];
        v2.Status.Should().Be(ModelVersionStatus.BuiltIn);
        v2.ModelSha256.Should().Be(TestModelVersions.ShippedSha(MlModel.Category));
        v2.ActivatedAt.Should().BeNull();

        var body = await response.Content.ReadFromJsonAsync<GetModelVersionsResponse>(Json);
        body!.ActiveVersionId.Should().Be(accepted.Id);
        body.LoadedVersionId.Should().Be(accepted.Id);
        body.Versions.Select(v => v.Version).Should().Equal(2, 1, 0);
        body.Versions.Select(v => v.Available).Should().Equal(true, true, false);
        (await QueryDbAsync(db => db.Set<AuditEntry>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_NoActiveVersion_When_TheApiStarts_Then_TheKnownShippedVersionIsActivatedAgain()
    {
        // Arrange: every version inactive; the shipped files are still the ones of v0.
        await ExecuteSqlAsync("""UPDATE "ModelVersions" SET "IsActive" = false""");
        var categoryV0 = (await VersionsAsync(MlModel.Category)).Single();
        var before = DateTimeOffset.UtcNow;
        await using var api = RestartedApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(CategoryUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetModelVersionsResponse>(Json);
        body!.ActiveVersionId.Should().Be(categoryV0.Id);
        body.LoadedVersionId.Should().Be(categoryV0.Id);

        foreach (var model in Enum.GetValues<MlModel>())
        {
            var v0 = (await VersionsAsync(model)).Should().ContainSingle().Subject;
            v0.IsActive.Should().BeTrue();
            v0.ActivatedBy.Should().BeNull();
            v0.ActivatedAt.Should().BeOnOrAfter(before.ToMicroseconds()).And.BeOnOrBefore(DateTimeOffset.UtcNow);
            RegistryOf(api).ActiveVersionId(model).Should().Be(v0.Id);
        }

        (await QueryDbAsync(db => db.Set<AuditEntry>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_ShippedFilesMissing_When_TheApiStarts_Then_NoModelIsLoadedAndTheAppsettingsThresholdsApply()
    {
        // Arrange: v0 of each model is active, but the folder of the shipped files does not exist.
        var categoryV0 = (await VersionsAsync(MlModel.Category)).Single();
        var spamV0 = (await VersionsAsync(MlModel.Spam)).Single();
        var logs = new CapturingLoggerProvider();
        await using var api = RestartedApi(logs, "no-such-models-folder");
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(CategoryUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetModelVersionsResponse>(Json);
        body!.ActiveVersionId.Should().Be(categoryV0.Id);
        body.LoadedVersionId.Should().BeNull();
        var item = body.Versions.Should().ContainSingle().Subject;
        item.Id.Should().Be(categoryV0.Id);
        item.Available.Should().BeFalse();

        foreach (var (model, file) in new[] { (MlModel.Category, ShippedModels.CategoryFileName), (MlModel.Spam, ShippedModels.SpamFileName) })
        {
            logs.Entries.Should().Contain(e => e.Category == StartupCategory && e.Level == LogLevel.Warning
                && e.Message == $"The shipped {model} model file {file} is missing.");
            StartupFailure(logs, model).Exception.Should().BeOfType<InvalidOperationException>()
                .Which.Message.Should().Be($"The shipped model file {file} is missing.");
        }

        var registry = RegistryOf(api);
        registry.ActiveVersionId(MlModel.Spam).Should().BeNull();
        registry.CategoryMinConfidence.Should().Be(0.65);
        registry.SpamThreshold.Should().Be(0.45);
        registry.Invoking(r => r.GetTransformer(MlModel.Category)).Should().Throw<InvalidOperationException>()
            .WithMessage("No version of the Category model is loaded.");

        (await VersionsAsync(MlModel.Category)).Select(v => (v.Id, v.IsActive)).Should().Equal((categoryV0.Id, true));
        (await VersionsAsync(MlModel.Spam)).Select(v => (v.Id, v.IsActive)).Should().Equal((spamV0.Id, true));
        (await QueryDbAsync(db => db.Set<AuditEntry>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_NoVersionsAndShippedFilesMissing_When_TheApiStarts_Then_NoVersionIsCreatedAndNoneIsActive()
    {
        // Arrange
        await ExecuteSqlAsync("""DELETE FROM "ModelVersions" """);
        var logs = new CapturingLoggerProvider();
        await using var api = RestartedApi(logs, "no-such-models-folder");
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(CategoryUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetModelVersionsResponse>(Json);
        body!.ActiveVersionId.Should().BeNull();
        body.LoadedVersionId.Should().BeNull();
        body.Versions.Should().BeEmpty();

        StartupErrors(logs).Select(e => e.Message).Should().BeEquivalentTo(
            "The Category model has no active version; its predictions will fail.",
            "The Spam model has no active version; its predictions will fail.");
        (await QueryDbAsync(db => db.Set<ModelVersion>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_ActiveBuiltInVersionWhoseFileChanged_When_TheApiStarts_Then_TheModelIsNotLoaded()
    {
        // Arrange: v1 is the shipped file (inactive); v0 is still active but its file is gone (another SHA-256).
        var v1 = ModelVersion.CreateBuiltIn(MlModel.Category, 1, TestModelVersions.ShippedSha(MlModel.Category),
            TestModelVersions.CreatedAt).Value;
        await SeedAsync(v1);
        await MakeV0StaleAsync(MlModel.Category);
        var categoryV0 = (await VersionsAsync(MlModel.Category))[0];
        var spamV0 = (await VersionsAsync(MlModel.Spam)).Single();
        var logs = new CapturingLoggerProvider();
        await using var api = RestartedApi(logs);
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(CategoryUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetModelVersionsResponse>(Json);
        body!.ActiveVersionId.Should().Be(categoryV0.Id);
        body.LoadedVersionId.Should().BeNull();
        body.Versions.Select(v => (v.Id, v.Available)).Should().Equal((v1.Id, true), (categoryV0.Id, false));

        StartupFailure(logs, MlModel.Category).Exception.Should().BeOfType<InvalidOperationException>()
            .Which.Message.Should().Be("The shipped model file of Category is not the one of v0 any more (SHA-256 differs).");
        StartupErrors(logs).Should().ContainSingle();
        RegistryOf(api).ActiveVersionId(MlModel.Spam).Should().Be(spamV0.Id);

        (await VersionsAsync(MlModel.Category)).Select(v => (v.Id, v.IsActive))
            .Should().Equal((categoryV0.Id, true), (v1.Id, false));
        (await QueryDbAsync(db => db.Set<AuditEntry>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_ActiveRejectedVersion_When_TheApiStarts_Then_TheModelIsNotLoaded()
    {
        // Arrange: a Rejected version can never be activated through the API; here it is made active with SQL.
        var rejected = TestModelVersions.Rejected(MlModel.Category, 1);
        await SeedAsync(rejected);
        await ActivateOnlyAsync(MlModel.Category, 1);
        var logs = new CapturingLoggerProvider();
        await using var api = RestartedApi(logs);
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(CategoryUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetModelVersionsResponse>(Json);
        body!.ActiveVersionId.Should().Be(rejected.Id);
        body.LoadedVersionId.Should().BeNull();

        StartupFailure(logs, MlModel.Category).Exception.Should().BeOfType<InvalidOperationException>()
            .Which.Message.Should().Be("A rejected version has no model to load.");
        StartupErrors(logs).Should().ContainSingle();
        (await VersionsAsync(MlModel.Category)).Select(v => (v.Version, v.IsActive)).Should().Equal((0, false), (1, true));
        (await QueryDbAsync(db => db.Set<AuditEntry>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_ActiveAcceptedVersionWithoutArtifact_When_TheApiStarts_Then_TheModelIsNotLoaded()
    {
        // Arrange
        var content = TestModelVersions.ShippedBytes(MlModel.Category);
        var accepted = TestModelVersions.Accepted(MlModel.Category, 1, content, ModelSettings.None);
        await SeedAsync(accepted);
        await ActivateOnlyAsync(MlModel.Category, 1);
        var logs = new CapturingLoggerProvider();
        await using var api = RestartedApi(logs);
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(CategoryUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetModelVersionsResponse>(Json);
        body!.ActiveVersionId.Should().Be(accepted.Id);
        body.LoadedVersionId.Should().BeNull();

        StartupFailure(logs, MlModel.Category).Exception.Should().BeOfType<InvalidOperationException>()
            .Which.Message.Should().Be("v1 of Category has no stored model.");
        StartupErrors(logs).Should().ContainSingle();
        (await VersionsAsync(MlModel.Category)).Select(v => (v.Version, v.IsActive)).Should().Equal((0, false), (1, true));
        (await QueryDbAsync(db => db.Set<AuditEntry>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_ActiveAcceptedVersionWhoseArtifactDoesNotMatchItsSha_When_TheApiStarts_Then_TheModelIsNotLoaded()
    {
        // Arrange: the stored bytes are a valid model, but the version now has another SHA-256.
        var content = TestModelVersions.ShippedBytes(MlModel.Category);
        var accepted = TestModelVersions.Accepted(MlModel.Category, 1, content, ModelSettings.None);
        await SeedAsync(accepted, TestModelVersions.ArtifactOf(accepted, content));
        await ExecuteSqlAsync($"""UPDATE "ModelVersions" SET "ModelSha256" = '{TestModelVersions.StaleSha}' WHERE "Model" = 'Category' AND "Version" = 1""");
        await ActivateOnlyAsync(MlModel.Category, 1);
        var logs = new CapturingLoggerProvider();
        await using var api = RestartedApi(logs);
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(CategoryUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetModelVersionsResponse>(Json);
        body!.ActiveVersionId.Should().Be(accepted.Id);
        body.LoadedVersionId.Should().BeNull();

        StartupFailure(logs, MlModel.Category).Exception.Should().BeOfType<InvalidOperationException>()
            .Which.Message.Should().Be("The stored model of v1 of Category does not match its SHA-256.");
        StartupErrors(logs).Should().ContainSingle();
        (await VersionsAsync(MlModel.Category)).Select(v => (v.Version, v.IsActive)).Should().Equal((0, false), (1, true));
        (await QueryDbAsync(db => db.Set<AuditEntry>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_NewShippedFileAndNoValidNextVersionNumber_When_TheApiStarts_Then_NothingIsAddedAndTheModelIsNotLoaded()
    {
        // Arrange: the highest version number is int.MaxValue, so max + 1 wraps to a negative number,
        // which ModelVersion.CreateBuiltIn refuses.
        await MakeV0StaleAsync(MlModel.Category);
        await ExecuteSqlAsync($"""UPDATE "ModelVersions" SET "Version" = {int.MaxValue} WHERE "Model" = 'Category'""");
        var categoryV0 = (await VersionsAsync(MlModel.Category)).Single();
        var logs = new CapturingLoggerProvider();
        await using var api = RestartedApi(logs);
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(CategoryUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetModelVersionsResponse>(Json);
        body!.ActiveVersionId.Should().Be(categoryV0.Id);
        body.LoadedVersionId.Should().BeNull();

        StartupFailure(logs, MlModel.Category).Exception.Should().BeOfType<InvalidOperationException>()
            .Which.Message.Should().Be("The version number must not be negative.");
        StartupErrors(logs).Should().ContainSingle();
        var saved = (await VersionsAsync(MlModel.Category)).Should().ContainSingle().Subject;
        saved.IsActive.Should().BeTrue();
        saved.ModelSha256.Should().Be(TestModelVersions.StaleSha);
        (await QueryDbAsync(db => db.Set<AuditEntry>().CountAsync())).Should().Be(0);
    }
}
