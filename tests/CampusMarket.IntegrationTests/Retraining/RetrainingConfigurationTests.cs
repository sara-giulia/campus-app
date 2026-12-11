using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CampusMarket.IntegrationTests.Retraining;

// Ml:Retraining is validated when the API starts, and the in-process executor needs both CSV files.
public sealed class RetrainingConfigurationTests : RetrainingTestBase
{
    // A temp folder with no CSV, or with listings.csv only (external.csv missing).
    private static string IncompleteDataFolder(bool withListings)
    {
        var folder = Path.Combine(Path.GetTempPath(), $"campusmarket-ml-data-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        if (withListings)
            File.Copy(Path.Combine(DataPath(SmallData), "listings.csv"), Path.Combine(folder, "listings.csv"));
        return folder;
    }

    [Theory]
    [InlineData("FeedbackWeight", "0", "Ml:Retraining:FeedbackWeight must be between 1 and 100.")]
    [InlineData("FeedbackWeight", "101", "Ml:Retraining:FeedbackWeight must be between 1 and 100.")]
    [InlineData("FeedbackHoldoutPercent", "-1", "Ml:Retraining:FeedbackHoldoutPercent must be between 0 and 90.")]
    [InlineData("FeedbackHoldoutPercent", "91", "Ml:Retraining:FeedbackHoldoutPercent must be between 0 and 90.")]
    [InlineData("MinNewExamples", "-1", "Ml:Retraining minimums must not be negative.")]
    [InlineData("MinSpamPerLabel", "-1", "Ml:Retraining minimums must not be negative.")]
    [InlineData("MinCategoryExamples", "-1", "Ml:Retraining minimums must not be negative.")]
    [InlineData("QueuedTimeoutMinutes", "0", "Ml:Retraining:QueuedTimeoutMinutes and RunningTimeoutMinutes must be at least 1.")]
    [InlineData("RunningTimeoutMinutes", "0", "Ml:Retraining:QueuedTimeoutMinutes and RunningTimeoutMinutes must be at least 1.")]
    [InlineData("GitHub:ApiBaseUrl", "api.github.com", "Ml:Retraining:GitHub:ApiBaseUrl must be an absolute URL.")]
    public async Task Given_AnInvalidSetting_When_TheApiStarts_Then_ItStopsWithTheSettingInTheMessage(
        string setting, string value, string message)
    {
        // Arrange
        await using var api = RetrainingApi(builder => builder.UseSetting($"Ml:Retraining:{setting}", value));

        // Act
        var start = () => api.CreateClient();

        // Assert
        start.Should().Throw<OptionsValidationException>().Which.Message.Should().Contain(message);
        (await QueryDbAsync(db => db.RetrainingRuns.CountAsync())).Should().Be(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Given_TheTrainingDataIsMissing_When_StartingAnInProcessRetraining_Then_Returns503(bool onlyListings)
    {
        // Arrange
        await SeedFeedbackAsync([.. CategoryFeedback(CreatedAt), .. SpamFeedback(CreatedAt)]);
        var folder = IncompleteDataFolder(onlyListings);
        try
        {
            await using var api = RetrainingApi(builder => builder.UseSetting("Ml:Retraining:DataPath", folder));
            using var client = AdminClient(api);

            // Act
            var response = await client.PostAsync(StartUrl, null);

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
            var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
            problem.Should().Be(new Error("Retraining.Disabled",
                "The training data (listings.csv and external.csv) is not on this server (Ml:Retraining:DataPath).",
                ErrorType.Unavailable));
            (await QueryDbAsync(db => db.RetrainingRuns.CountAsync())).Should().Be(0);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
