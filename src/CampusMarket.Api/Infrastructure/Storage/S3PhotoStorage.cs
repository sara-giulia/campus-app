using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using CampusMarket.Api.Common.Storage;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.Storage;

// Photos in an S3-compatible bucket (Supabase Storage on Render, where the container's own disk is
// wiped on every deploy). The key is the same shape as on the local disk, "<listingId>/<fileName>", so
// the handlers do not change when the storage switches. The bucket is set to public in Supabase so the
// public URL can be fetched directly from a browser; a 302 from GetPhotoFileEndpoint sends it there.
public sealed class S3PhotoStorage : IPhotoStorage
{
    private readonly IAmazonS3 _s3;
    private readonly S3PhotoStorageOptions _options;
    private readonly string _publicBaseUrl;

    public S3PhotoStorage(IAmazonS3 s3Client, IOptions<S3PhotoStorageOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _s3 = s3Client;
        _options = options.Value;
        _publicBaseUrl = (_options.PublicBaseUrl ?? string.Empty).TrimEnd('/');
    }

    public async Task SaveAsync(Guid listingId, string fileName, byte[] content, string contentType, CancellationToken ct = default)
    {
        using var stream = new MemoryStream(content, writable: false);
        var request = new PutObjectRequest
        {
            BucketName = _options.Bucket,
            Key = Key(listingId, fileName),
            InputStream = stream,
            ContentType = contentType,
            DisablePayloadSigning = true,
            DisableDefaultChecksumValidation = true
        };
        try
        {
            await _s3.PutObjectAsync(request, ct);
        }
        // The SDK's own errors (a refused request, a network failure after its retries) become the IOException
        // the IPhotoStorage contract promises; the original stays as InnerException for the log.
        catch (AmazonServiceException ex)
        {
            throw SaveFailed(request.Key, ex);
        }
        catch (AmazonClientException ex)
        {
            throw SaveFailed(request.Key, ex);
        }
        catch (HttpRequestException ex)
        {
            throw SaveFailed(request.Key, ex);
        }
    }

    private static IOException SaveFailed(string key, Exception inner) =>
        new($"Saving '{key}' to the photo bucket failed.", inner);

    public async Task<Stream?> OpenReadAsync(Guid listingId, string fileName, CancellationToken ct = default)
    {
        try
        {
            var response = await _s3.GetObjectAsync(new GetObjectRequest
            {
                BucketName = _options.Bucket,
                Key = Key(listingId, fileName)
            }, ct);
            return response.ResponseStream;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task DeleteAsync(Guid listingId, string fileName, CancellationToken ct = default)
    {
        try
        {
            await _s3.DeleteObjectAsync(new DeleteObjectRequest
            {
                BucketName = _options.Bucket,
                Key = Key(listingId, fileName)
            }, ct);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            // LocalPhotoStorage.DeleteAsync swallows a missing file; the bucket behaves the same way.
        }
    }

    public async Task DeleteListingAsync(Guid listingId, CancellationToken ct = default)
    {
        var prefix = listingId.ToString() + "/";
        string? continuationToken = null;
        do
        {
            var list = await _s3.ListObjectsV2Async(new ListObjectsV2Request
            {
                BucketName = _options.Bucket,
                Prefix = prefix,
                ContinuationToken = continuationToken
            }, ct);

            if (list.S3Objects is { Count: > 0 } objects)
            {
                var keys = new List<KeyVersion>(objects.Count);
                foreach (var obj in objects)
                    keys.Add(new KeyVersion { Key = obj.Key });

                await _s3.DeleteObjectsAsync(new DeleteObjectsRequest
                {
                    BucketName = _options.Bucket,
                    Objects = keys
                }, ct);
            }

            continuationToken = list.IsTruncated == true ? list.NextContinuationToken : null;
        } while (continuationToken is not null);
    }

    public string TryGetPublicUrl(Guid listingId, string fileName) =>
        $"{_publicBaseUrl}/{Key(listingId, fileName)}";

    private static string Key(Guid listingId, string fileName) => $"{listingId}/{fileName}";
}
