using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Domain.TrainingExamples;
using CampusMarket.Api.Features.Admin.Retraining;
using CampusMarket.Api.Features.Admin.Retraining.StartRetraining;
using CampusMarket.Api.Infrastructure.ML.Retraining;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CampusMarket.IntegrationTests.Retraining;

// What the retraining test classes share. The base Factory runs the retraining InProcess (appsettings.Development.json)
// on the real ml-data (5000 rows); every test that trains starts a copy of the API (RetrainingApi) on the same
// database with a small training set (Retraining/Data, through Ml:Retraining:DataPath), small minimums and a quality
// gate set so the outcome is known: Category always passes, Spam always fails on one rule (V.auc below 1.010).
public abstract class RetrainingTestBase : IntegrationTestBase
{
    protected const string StartUrl = "/api/v1/admin/ml/retraining";
    protected const string RunsUrl = "/api/v1/admin/ml/retraining/runs";
    protected const string SmallData = "Small";
    protected const int HoldoutPercent = 20;
    protected const string RunnerCategory = "CampusMarket.Api.Infrastructure.ML.Retraining.RetrainingRunner";
    protected const string SpamRejectedReasonEnd = "< 1.010 (the minimum)";

    protected static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    protected static readonly Guid SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    protected static readonly Guid OtherStudentId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    protected static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    // Never a real token: a generated test string, checked to be absent from every log entry.
    protected static readonly string GitHubToken = $"ghp_test_{Guid.NewGuid():N}";

    // How long a run may take before a test gives up. A run on the small set takes 5-30 s here, but the training thread
    // has a below-normal priority, so a busy or small CI runner can starve it for minutes; the limit only bounds a
    // hang, every test still checks the final state of the run.
    public static readonly TimeSpan RunTimeout = TimeSpan.FromMinutes(5);

    public static string DataPath(string fixture) => Path.Combine(AppContext.BaseDirectory, "Retraining", "Data", fixture);

    // A copy of the API that retrains on a small set. configure runs after the defaults, so its settings win.
    protected WebApplicationFactory<Program> RetrainingApi(
        Action<IWebHostBuilder>? configure = null, CapturingLoggerProvider? logs = null) =>
        Factory.WithWebHostBuilder(builder =>
        {
            UseRetraining(builder, SmallData);
            if (logs is not null)
                builder.ConfigureLogging(logging => logging.AddProvider(logs));
            configure?.Invoke(builder);
        });

    protected static void UseRetraining(IWebHostBuilder builder, string fixture)
    {
        builder.UseSetting("Ml:Retraining:Enabled", "true");
        builder.UseSetting("Ml:Retraining:Executor", "InProcess");
        builder.UseSetting("Ml:Retraining:DataPath", DataPath(fixture));
        builder.UseSetting("Ml:Retraining:MinNewExamples", "2");
        builder.UseSetting("Ml:Retraining:MinSpamPerLabel", "1");
        builder.UseSetting("Ml:Retraining:MinCategoryExamples", "2");
        builder.UseSetting("Ml:Retraining:FeedbackWeight", "5");
        builder.UseSetting("Ml:Retraining:FeedbackHoldoutPercent", HoldoutPercent.ToString(System.Globalization.CultureInfo.InvariantCulture));
        foreach (var (key, value) in GateSettings(categoryPasses: true, spamPasses: false))
            builder.UseSetting(key, value);
    }

    // Every rule loose except, when a model must fail, its absolute minimum above 1 (one reason, known text).
    public static Dictionary<string, string> GateSettings(bool categoryPasses, bool spamPasses) => new()
    {
        ["Ml:Retraining:Gate:CategoryValidationMicroAccuracyDrop"] = "1",
        ["Ml:Retraining:Gate:CategoryValidationMacroF1Drop"] = "1",
        ["Ml:Retraining:Gate:CategoryMinAccuracyAtMinConfidence"] = "0",
        ["Ml:Retraining:Gate:CategoryExternalMicroAccuracyDrop"] = "1",
        ["Ml:Retraining:Gate:CategoryMinValidationMicroAccuracy"] = categoryPasses ? "0" : "1.01",
        ["Ml:Retraining:Gate:SpamValidationAucDrop"] = "1",
        ["Ml:Retraining:Gate:SpamMinValidationAuc"] = spamPasses ? "0" : "1.01",
        ["Ml:Retraining:Gate:SpamValidationF1Drop"] = "1",
        ["Ml:Retraining:Gate:SpamMinValidationF1"] = "0",
        ["Ml:Retraining:Gate:SpamExternalExtraFalsePositives"] = "1000",
        ["Ml:Retraining:Gate:SpamExternalExtraFalseNegatives"] = "1000",
        ["Ml:Retraining:Gate:SpamExternalF1Drop"] = "1"
    };

    protected static void UseGate(IWebHostBuilder builder, bool categoryPasses, bool spamPasses)
    {
        foreach (var (key, value) in GateSettings(categoryPasses, spamPasses))
            builder.UseSetting(key, value);
    }

    // The GitHub settings of the tests: spaces around them (they are trimmed) and a base URL without the final '/'.
    protected static void UseGitHub(IWebHostBuilder builder, string? token = null)
    {
        builder.UseSetting("Ml:Retraining:Executor", "GitHubActions");
        builder.UseSetting("Ml:Retraining:GitHub:ApiBaseUrl", "http://github.test/api");
        builder.UseSetting("Ml:Retraining:GitHub:Owner", " sara-test ");
        builder.UseSetting("Ml:Retraining:GitHub:Repo", "campus app");
        builder.UseSetting("Ml:Retraining:GitHub:Workflow", "retrain.yml");
        builder.UseSetting("Ml:Retraining:GitHub:Ref", " main");
        builder.UseSetting("Ml:Retraining:GitHub:Token", token ?? $" {GitHubToken} ");
    }

    protected static void UseFakeGitHub(IServiceCollection services, FakeGitHubHandler gitHub) =>
        services.AddHttpClient<IRetrainingExecutor, GitHubActionsRetrainingExecutor>()
            .ConfigurePrimaryHttpMessageHandler(() => gitHub);

    protected static HttpClient AdminClient(WebApplicationFactory<Program> api)
    {
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(AdminId, "Admin"));
        return client;
    }

    // Arrange step: POST /retraining must be 202; returns the run id.
    protected static async Task<Guid> StartRunAsync(HttpClient client)
    {
        var response = await client.PostAsync(StartUrl, null);
        response.StatusCode.Should().Be(HttpStatusCode.Accepted, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<StartRetrainingResponse>(Json))!.RunId;
    }

    // Polls GET /retraining/runs/{id} every 200 ms until the run is no longer Queued or Running, for at most 120 s.
    protected static async Task<RetrainingRunItem> WaitForRunAsync(HttpClient client, Guid runId)
    {
        var until = DateTimeOffset.UtcNow + RunTimeout;
        RetrainingRunItem? last = null;
        while (DateTimeOffset.UtcNow < until)
        {
            last = await client.GetFromJsonAsync<RetrainingRunItem>($"{RunsUrl}/{runId}", Json);
            if (last!.Status is not (RetrainingRunStatus.Queued or RetrainingRunStatus.Running))
                return last;
            await Task.Delay(200);
        }

        throw new TimeoutException($"Run {runId} did not finish within {RunTimeout.TotalSeconds} s (last status {last?.Status}, stage {last?.Stage}, progress {last?.Progress}%).");
    }

    // Polls the database every 100 ms until the condition holds, for at most `seconds`.
    protected async Task<RetrainingRun> WaitForRunInDbAsync(Guid runId, Func<RetrainingRun, bool> condition, int seconds = 10)
    {
        var until = DateTimeOffset.UtcNow.AddSeconds(seconds);
        RetrainingRun? last = null;
        while (DateTimeOffset.UtcNow < until)
        {
            last = await QueryDbAsync(db => db.RetrainingRuns.AsNoTracking().SingleAsync(r => r.Id == runId));
            if (condition(last))
                return last;
            await Task.Delay(100);
        }

        throw new TimeoutException($"Run {runId} did not reach the expected state within {seconds} s (status {last?.Status}).");
    }

    // ---- feedback --------------------------------------------------------------------------------------------------

    // A listing whose id puts its example in the holdout (or not), so the counts of a run are known in advance.
    protected static Listing ListingIn(bool holdout, string title, Category category, decimal price, string? description)
    {
        while (true)
        {
            var listing = Listing.Create(new Listing.NewListing(SellerId, title, category, Condition.Good, price, CreatedAt, description)).Value;
            if (ModelRetrainer.IsHoldout(listing.Id, HoldoutPercent) == holdout)
                return listing;
        }
    }

    protected static TrainingExample CategoryExample(Listing listing, string suggested, DateTimeOffset createdAt) =>
        TrainingExample.ForCategoryChoice(listing, suggested, SellerId, createdAt).Value;

    protected static TrainingExample SpamExample(Listing listing, bool isSpam, DateTimeOffset createdAt) =>
        TrainingExample.ForSpamDecision(listing, isSpam, AdminId, createdAt).Value;

    // Three Category examples (two in train, one in the holdout; one without a description) and four Spam examples
    // (two "spam", one of them in the holdout, and two "not spam" in train).
    protected static List<TrainingExample> CategoryFeedback(DateTimeOffset createdAt) =>
    [
        CategoryExample(ListingIn(false, "Manual Analiza matematica, editia 2", Category.Textbook, 40m,
            "Manual pentru anul I, cu exercitii rezolvate."), "Notes", createdAt),
        CategoryExample(ListingIn(false, "Culegere de probleme de algebra", Category.Textbook, 25m, null), "Other", createdAt),
        CategoryExample(ListingIn(true, "Notite curs Structuri de date", Category.Notes, 20m,
            "Notite scrise de mana, cursurile din anul II."), "Textbook", createdAt)
    ];

    protected static List<TrainingExample> SpamFeedback(DateTimeOffset createdAt) =>
    [
        SpamExample(ListingIn(false, "BANI RAPIZI, SUNA ACUM!!!", Category.Other, 1m,
            "Castig sigur online, suna la 0739 465 387."), true, createdAt),
        SpamExample(ListingIn(true, "Castiga 500 lei pe zi de acasa", Category.Other, 5m,
            "Scrie-mi pe whatsapp si iti explic metoda."), true, createdAt),
        SpamExample(ListingIn(false, "Calculator Casio fx-991", Category.Electronics, 90m,
            "Functioneaza perfect, cu husa."), false, createdAt),
        SpamExample(ListingIn(false, "Halat laborator marimea M", Category.LabEquipment, 35m, null), false, createdAt)
    ];

    protected Task SeedFeedbackAsync(IEnumerable<TrainingExample> examples) => SeedAsync([.. examples]);
}
