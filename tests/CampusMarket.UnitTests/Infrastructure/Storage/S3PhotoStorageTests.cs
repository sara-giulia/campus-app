using System.Net;
using System.Text;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using CampusMarket.Api.Common.Storage;
using CampusMarket.Api.Infrastructure.Storage;
using Microsoft.Extensions.Options;
using Moq;

namespace CampusMarket.UnitTests.Infrastructure.Storage;

// S3PhotoStorage is the IPhotoStorage used on Render (Supabase Storage) and the only part that talks to
// the bucket. These tests mock IAmazonS3 and check that it sends the right requests (key shape, content
// type, bucket), swallows a missing file on delete, and builds the public URL from the configured base.
public sealed class S3PhotoStorageTests
{
    private const string Bucket = "photos";
    private const string PublicBaseUrl = "https://project.supabase.co/storage/v1/object/public/photos";
    private static readonly Guid ListingId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly byte[] WebPBytes = Encoding.UTF8.GetBytes("fake-webp");

    private static S3PhotoStorage Build(Mock<IAmazonS3> s3, string publicBaseUrl = PublicBaseUrl) =>
        new(s3.Object, Options.Create(new S3PhotoStorageOptions
        {
            ServiceUrl = "https://project.supabase.co/storage/v1/s3",
            Region = "eu-central-1",
            Bucket = Bucket,
            PublicBaseUrl = publicBaseUrl
        }));

    [Fact]
    public async Task Given_FileNameAndContentType_When_Saving_Then_PutsObjectUnderListingKey()
    {
        PutObjectRequest? sent = null;
        var s3 = new Mock<IAmazonS3>(MockBehavior.Strict);
        s3.Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .Callback<PutObjectRequest, CancellationToken>((req, _) => sent = req)
            .ReturnsAsync(new PutObjectResponse());

        await Build(s3).SaveAsync(ListingId, "cover.webp", WebPBytes, "image/webp");

        sent.Should().NotBeNull();
        sent!.BucketName.Should().Be(Bucket);
        sent.Key.Should().Be($"{ListingId}/cover.webp");
        sent.ContentType.Should().Be("image/webp");
        // Supabase does not sign payloads, and the integrity header has to be off so the request stays small.
        sent.DisablePayloadSigning.Should().BeTrue();
    }

    [Fact]
    public async Task Given_SvgContentType_When_SavingGeneratedImage_Then_ContentTypeIsForwarded()
    {
        PutObjectRequest? sent = null;
        var s3 = new Mock<IAmazonS3>(MockBehavior.Strict);
        s3.Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .Callback<PutObjectRequest, CancellationToken>((req, _) => sent = req)
            .ReturnsAsync(new PutObjectResponse());

        await Build(s3).SaveAsync(ListingId, "gen.svg", WebPBytes, "image/svg+xml");

        sent!.ContentType.Should().Be("image/svg+xml");
    }

    private static Mock<IAmazonS3> PutThrows(Exception failure)
    {
        var s3 = new Mock<IAmazonS3>(MockBehavior.Strict);
        s3.Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);
        return s3;
    }

    // xUnit1045: the rows are exception type names (serializable), the exception is built in the test.
    public static TheoryData<string> SdkFailures => new()
    {
        nameof(AmazonServiceException),
        nameof(AmazonS3Exception),
        nameof(AmazonClientException),
        nameof(HttpRequestException)
    };

    private static Exception SdkFailure(string name) => name switch
    {
        nameof(AmazonServiceException) => new AmazonServiceException("refused"),
        nameof(AmazonS3Exception) => new AmazonS3Exception("forbidden") { StatusCode = HttpStatusCode.Forbidden },
        nameof(AmazonClientException) => new AmazonClientException("network failure after retries"),
        nameof(HttpRequestException) => new HttpRequestException("connection reset"),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown SDK failure.")
    };

    // IPhotoStorage promises an IOException for a failed save, so the handlers catch only that.
    [Theory]
    [MemberData(nameof(SdkFailures))]
    public async Task Given_SdkFailure_When_Saving_Then_ThrowsIOExceptionWithTheKeyAndTheOriginalAsInner(string failureName)
    {
        var failure = SdkFailure(failureName);
        var storage = Build(PutThrows(failure));

        var act = () => storage.SaveAsync(ListingId, "cover.webp", WebPBytes, "image/webp");

        var thrown = (await act.Should().ThrowExactlyAsync<IOException>()).Which;
        thrown.Message.Should().Be($"Saving '{ListingId}/cover.webp' to the photo bucket failed.");
        thrown.InnerException.Should().BeSameAs(failure);
    }

    public static TheoryData<string> Cancellations => new()
    {
        nameof(OperationCanceledException),
        nameof(TaskCanceledException)
    };

    private static OperationCanceledException Cancellation(string name) => name switch
    {
        nameof(OperationCanceledException) => new OperationCanceledException(),
        nameof(TaskCanceledException) => new TaskCanceledException(),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown cancellation.")
    };

    [Theory]
    [MemberData(nameof(Cancellations))]
    public async Task Given_CancelledSave_When_Saving_Then_TheCancellationPassesThroughUnwrapped(string cancellationName)
    {
        var cancellation = Cancellation(cancellationName);
        var storage = Build(PutThrows(cancellation));

        var act = () => storage.SaveAsync(ListingId, "cover.webp", WebPBytes, "image/webp");

        (await act.Should().ThrowAsync<OperationCanceledException>()).Which.Should().BeSameAs(cancellation);
    }

    [Fact]
    public async Task Given_MissingObject_When_Reading_Then_ReturnsNull()
    {
        var s3 = new Mock<IAmazonS3>(MockBehavior.Strict);
        s3.Setup(c => c.GetObjectAsync(It.IsAny<GetObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("not found") { StatusCode = HttpStatusCode.NotFound });

        var stream = await Build(s3).OpenReadAsync(ListingId, "cover.webp");

        stream.Should().BeNull();
    }

    [Fact]
    public async Task Given_PresentObject_When_Reading_Then_ReturnsItsStream()
    {
        var content = new MemoryStream(WebPBytes);
        var s3 = new Mock<IAmazonS3>(MockBehavior.Strict);
        s3.Setup(c => c.GetObjectAsync(
                It.Is<GetObjectRequest>(r => r.BucketName == Bucket && r.Key == $"{ListingId}/cover.webp"),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetObjectResponse { ResponseStream = content });

        var stream = await Build(s3).OpenReadAsync(ListingId, "cover.webp");

        stream.Should().BeSameAs(content);
    }

    [Fact]
    public async Task Given_NonNotFoundS3Error_When_Reading_Then_PropagatesTheException()
    {
        var s3 = new Mock<IAmazonS3>(MockBehavior.Strict);
        s3.Setup(c => c.GetObjectAsync(It.IsAny<GetObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("boom") { StatusCode = HttpStatusCode.InternalServerError });

        var act = async () => await Build(s3).OpenReadAsync(ListingId, "cover.webp");

        await act.Should().ThrowAsync<AmazonS3Exception>().Where(ex => ex.StatusCode == HttpStatusCode.InternalServerError);
    }

    [Fact]
    public async Task Given_NonNotFoundS3Error_When_Deleting_Then_PropagatesTheException()
    {
        var s3 = new Mock<IAmazonS3>(MockBehavior.Strict);
        s3.Setup(c => c.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("boom") { StatusCode = HttpStatusCode.Forbidden });

        var act = async () => await Build(s3).DeleteAsync(ListingId, "cover.webp");

        await act.Should().ThrowAsync<AmazonS3Exception>().Where(ex => ex.StatusCode == HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Given_MissingObject_When_Deleting_Then_SwallowsTheNotFound()
    {
        var s3 = new Mock<IAmazonS3>(MockBehavior.Strict);
        s3.Setup(c => c.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("not found") { StatusCode = HttpStatusCode.NotFound });

        var act = async () => await Build(s3).DeleteAsync(ListingId, "cover.webp");

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Given_FileName_When_Deleting_Then_DeletesTheExpectedKey()
    {
        DeleteObjectRequest? sent = null;
        var s3 = new Mock<IAmazonS3>(MockBehavior.Strict);
        s3.Setup(c => c.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()))
            .Callback<DeleteObjectRequest, CancellationToken>((req, _) => sent = req)
            .ReturnsAsync(new DeleteObjectResponse());

        await Build(s3).DeleteAsync(ListingId, "cover.webp");

        sent!.BucketName.Should().Be(Bucket);
        sent.Key.Should().Be($"{ListingId}/cover.webp");
    }

    [Fact]
    public async Task Given_ListingWithPhotos_When_DeletingListing_Then_RemovesEveryKeyUnderItsPrefix()
    {
        var objects = new List<S3Object>
        {
            new() { Key = $"{ListingId}/cover.webp" },
            new() { Key = $"{ListingId}/cover.thumb.webp" }
        };
        ListObjectsV2Request? listed = null;
        DeleteObjectsRequest? deleted = null;
        var s3 = new Mock<IAmazonS3>(MockBehavior.Strict);
        s3.Setup(c => c.ListObjectsV2Async(It.IsAny<ListObjectsV2Request>(), It.IsAny<CancellationToken>()))
            .Callback<ListObjectsV2Request, CancellationToken>((req, _) => listed = req)
            .ReturnsAsync(new ListObjectsV2Response { S3Objects = objects, IsTruncated = false });
        s3.Setup(c => c.DeleteObjectsAsync(It.IsAny<DeleteObjectsRequest>(), It.IsAny<CancellationToken>()))
            .Callback<DeleteObjectsRequest, CancellationToken>((req, _) => deleted = req)
            .ReturnsAsync(new DeleteObjectsResponse());

        await Build(s3).DeleteListingAsync(ListingId);

        listed!.BucketName.Should().Be(Bucket);
        listed.Prefix.Should().Be($"{ListingId}/");
        deleted!.BucketName.Should().Be(Bucket);
        deleted.Objects.Select(k => k.Key).Should().BeEquivalentTo(objects.Select(o => o.Key));
    }

    [Fact]
    public async Task Given_TruncatedListing_When_DeletingListing_Then_FollowsTheContinuationToken()
    {
        var page1 = new List<S3Object> { new() { Key = $"{ListingId}/a" } };
        var page2 = new List<S3Object> { new() { Key = $"{ListingId}/b" } };
        var s3 = new Mock<IAmazonS3>(MockBehavior.Strict);
        s3.SetupSequence(c => c.ListObjectsV2Async(It.IsAny<ListObjectsV2Request>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ListObjectsV2Response { S3Objects = page1, IsTruncated = true, NextContinuationToken = "token-2" })
            .ReturnsAsync(new ListObjectsV2Response { S3Objects = page2, IsTruncated = false });
        s3.Setup(c => c.DeleteObjectsAsync(It.IsAny<DeleteObjectsRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteObjectsResponse());

        await Build(s3).DeleteListingAsync(ListingId);

        s3.Verify(c => c.ListObjectsV2Async(
            It.Is<ListObjectsV2Request>(r => r.ContinuationToken == null), It.IsAny<CancellationToken>()), Times.Once);
        s3.Verify(c => c.ListObjectsV2Async(
            It.Is<ListObjectsV2Request>(r => r.ContinuationToken == "token-2"), It.IsAny<CancellationToken>()), Times.Once);
        s3.Verify(c => c.DeleteObjectsAsync(It.IsAny<DeleteObjectsRequest>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Given_EmptyListing_When_DeletingListing_Then_SendsNoDelete()
    {
        var s3 = new Mock<IAmazonS3>(MockBehavior.Strict);
        s3.Setup(c => c.ListObjectsV2Async(It.IsAny<ListObjectsV2Request>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ListObjectsV2Response { S3Objects = new List<S3Object>(), IsTruncated = false });

        await Build(s3).DeleteListingAsync(ListingId);

        s3.Verify(c => c.DeleteObjectsAsync(It.IsAny<DeleteObjectsRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Given_ListingAndFile_When_BuildingPublicUrl_Then_JoinsBaseAndKey()
    {
        var s3 = new Mock<IAmazonS3>(MockBehavior.Strict);
        var url = Build(s3).TryGetPublicUrl(ListingId, "cover.webp");

        url.Should().Be($"{PublicBaseUrl}/{ListingId}/cover.webp");
    }

    [Fact]
    public void Given_PublicBaseUrlWithTrailingSlash_When_BuildingUrl_Then_DoesNotDoubleSlash()
    {
        var s3 = new Mock<IAmazonS3>(MockBehavior.Strict);
        var url = Build(s3, PublicBaseUrl + "/").TryGetPublicUrl(ListingId, "cover.webp");

        url.Should().Be($"{PublicBaseUrl}/{ListingId}/cover.webp");
    }

    [Fact]
    public void Given_NullPublicBaseUrl_When_BuildingUrl_Then_UsesEmptyBase()
    {
        var s3 = new Mock<IAmazonS3>(MockBehavior.Strict);
        var url = Build(s3, null!).TryGetPublicUrl(ListingId, "cover.webp");

        url.Should().Be($"/{ListingId}/cover.webp");
    }

    [Fact]
    public async Task Given_NullS3Objects_When_DeletingListing_Then_SendsNoDelete()
    {
        var s3 = new Mock<IAmazonS3>(MockBehavior.Strict);
        s3.Setup(c => c.ListObjectsV2Async(It.IsAny<ListObjectsV2Request>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ListObjectsV2Response { S3Objects = null, IsTruncated = false });

        await Build(s3).DeleteListingAsync(ListingId);

        s3.Verify(c => c.DeleteObjectsAsync(It.IsAny<DeleteObjectsRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
