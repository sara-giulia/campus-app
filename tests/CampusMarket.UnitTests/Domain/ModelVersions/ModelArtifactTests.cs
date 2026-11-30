using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.UnitTests.Domain.ModelVersions;

public class ModelArtifactTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid RunId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AdminId = new("22222222-2222-2222-2222-222222222222");
    private static readonly byte[] Content = "abc"u8.ToArray();
    private static readonly byte[] OtherContent = "abd"u8.ToArray();
    private static readonly byte[] EmptyContent = [];
    private const string ContentSha = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
    private static readonly string[] NoReasons = [];
    private static readonly string[] OneReason = ["F1 too low"];

    private static TrainedModel Trained(string modelSha) => new(
        MlModel.Category, 2, RunId, AdminId, Now, "SdcaMaximumEntropy", ModelSettings.None, null, 100, 5,
        new string('b', 64), modelSha);

    private static ModelVersion Accepted(string modelSha = ContentSha) =>
        ModelVersion.CreateTrained(Trained(modelSha), NoReasons).Value;

    [Fact]
    public void Given_Content_When_ComputingSha256_Then_ReturnsLowerCaseHex()
    {
        var sha = ModelArtifact.Sha256Of(Content);

        sha.Should().Be(ContentSha);
    }

    [Fact]
    public void Given_AcceptedVersionAndMatchingContent_When_Creating_Then_ReturnsArtifactOfTheVersion()
    {
        var version = Accepted();

        var result = ModelArtifact.Create(version, Content);

        result.IsSuccess.Should().BeTrue();
        result.Value.VersionId.Should().Be(version.Id);
        result.Value.Content.Should().Equal(Content);
    }

    [Fact]
    public void Given_VersionWithUpperCaseSha_When_Creating_Then_ReturnsSuccess()
    {
        var version = Accepted(ContentSha.ToUpperInvariant());

        var result = ModelArtifact.Create(version, Content);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Given_BuiltInVersion_When_Creating_Then_ReturnsNotAccepted()
    {
        var version = ModelVersion.CreateBuiltIn(MlModel.Category, 1, ContentSha, Now).Value;

        var result = ModelArtifact.Create(version, Content);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelArtifact.NotAccepted", "Only an accepted version can have a stored model.", ErrorType.Validation));
    }

    [Fact]
    public void Given_RejectedVersion_When_Creating_Then_ReturnsNotAccepted()
    {
        var version = ModelVersion.CreateTrained(Trained(ContentSha), OneReason).Value;

        var result = ModelArtifact.Create(version, Content);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ModelArtifact.NotAccepted");
    }

    [Fact]
    public void Given_EmptyContent_When_Creating_Then_ReturnsEmpty()
    {
        var version = Accepted();

        var result = ModelArtifact.Create(version, EmptyContent);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelArtifact.Empty", "The model content must not be empty.", ErrorType.Validation));
    }

    [Fact]
    public void Given_RejectedVersionAndEmptyContent_When_Creating_Then_ReturnsNotAcceptedFirst()
    {
        var version = ModelVersion.CreateTrained(Trained(ContentSha), OneReason).Value;

        var result = ModelArtifact.Create(version, EmptyContent);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ModelArtifact.NotAccepted");
    }

    [Fact]
    public void Given_ContentOfAnotherModel_When_Creating_Then_ReturnsShaMismatch()
    {
        var version = Accepted();

        var result = ModelArtifact.Create(version, OtherContent);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelArtifact.ShaMismatch", "The model content does not match the SHA-256 of the version.",
            ErrorType.Validation));
    }
}
