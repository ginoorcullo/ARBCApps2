using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;

namespace Conference.Infrastructure.Presentations.Storage;

/// <summary>
/// The bucket on Cloudflare R2, through its S3-compatible endpoint and the AWS SDK for .NET (feature 018, research R4).
/// Only the API talks to it; browsers never see the bucket.
/// </summary>
/// <remarks>
/// <para>
/// R2-specific settings, checked against Cloudflare's "aws-sdk-net" example and its S3 compatibility page on
/// 2026-12-01 (the example is written for SDK v3; this project uses v4):
/// </para>
/// <list type="bullet">
/// <item>Path-style addresses, and the region <c>auto</c> (R2 also accepts empty or <c>us-east-1</c>).</item>
/// <item>
/// Checksums only when an operation requires them: SDK v4 adds CRC checksums to every upload by default, which R2 doesn't
/// accept on every operation.
/// </item>
/// <item>
/// <c>DisablePayloadSigning</c> and <c>DisableDefaultChecksumValidation</c> on uploads: R2 doesn't support the streaming
/// SigV4 the SDK uses otherwise.
/// </item>
/// </list>
/// <para>
/// Every failure other than a missing object becomes <see cref="ObjectStorageException"/>, whose message never holds a
/// credential.
/// </para>
/// </remarks>
public sealed class R2ObjectStorage : IObjectStorage, IDisposable
{
    /// <summary>How long one request may take before it counts as failed.</summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);

    /// <summary>The most keys one DeleteObjects or ListObjectsV2 request handles (S3's limit).</summary>
    public const int MaxKeysPerRequest = 1000;

    private readonly AmazonS3Client _client;
    private readonly string _bucket;
    private readonly int _pageSize;
    private readonly bool _https;

    /// <summary>Creates the client once, for the app's lifetime.</summary>
    /// <param name="options">The settings; all four required ones must be set.</param>
    /// <param name="pageSize">Keys per listing request; <see cref="MaxKeysPerRequest"/> unless a test asks for fewer.</param>
    /// <exception cref="ArgumentException">A required setting is missing.</exception>
    public R2ObjectStorage(PresentationStorageOptions options, int pageSize = MaxKeysPerRequest)
    {
        if (!options.IsConfigured)
        {
            throw new ArgumentException($"PresentationStorage settings missing: {string.Join(", ", options.MissingKeys())}.", nameof(options));
        }

        // IsConfigured checked every required value above.
        _bucket = options.Bucket!;
        _pageSize = Math.Clamp(pageSize, 1, MaxKeysPerRequest);

        string serviceUrl = string.IsNullOrWhiteSpace(options.ServiceUrl)
            ? $"https://{options.AccountId}.r2.cloudflarestorage.com"
            : options.ServiceUrl;
        _https = serviceUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

        AmazonS3Config config = new()
        {
            ServiceURL = serviceUrl,
            ForcePathStyle = true,
            AuthenticationRegion = "auto",
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            Timeout = RequestTimeout,
        };

        _client = new AmazonS3Client(new BasicAWSCredentials(options.AccessKeyId, options.SecretAccessKey), config);
    }

    /// <inheritdoc />
    public async Task PutAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken)
    {
        await CallAsync("put", key, cancellationToken, async () =>
        {
            using MemoryStream body = new(content.ToArray(), writable: false);
            PutObjectRequest request = new()
            {
                BucketName = _bucket,
                Key = key,
                InputStream = body,
                ContentType = contentType,
                // The SDK allows it only over HTTPS, which R2 always is; the plain-HTTP MinIO tests sign normally.
                DisablePayloadSigning = _https,
                DisableDefaultChecksumValidation = true,
                AutoCloseStream = false,
            };
            await _client.PutObjectAsync(request, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<StoredObject?> GetAsync(string key, CancellationToken cancellationToken)
    {
        return await CallAsync("get", key, cancellationToken, async () =>
        {
            try
            {
                using GetObjectResponse response = await _client.GetObjectAsync(_bucket, key, cancellationToken);
                using MemoryStream content = response.ContentLength > 0 ? new((int)response.ContentLength) : new();
                await response.ResponseStream.CopyToAsync(content, cancellationToken);
                return new StoredObject(content.ToArray(), response.Headers.ContentType ?? "application/octet-stream");
            }
            catch (AmazonS3Exception missing) when (missing.StatusCode == HttpStatusCode.NotFound || missing.ErrorCode == "NoSuchKey")
            {
                return null;
            }
        });
    }

    /// <inheritdoc />
    public async Task CopyAsync(string sourceKey, string targetKey, CancellationToken cancellationToken)
    {
        await CallAsync("copy", targetKey, cancellationToken, async () =>
        {
            CopyObjectRequest request = new()
            {
                SourceBucket = _bucket,
                SourceKey = sourceKey,
                DestinationBucket = _bucket,
                DestinationKey = targetKey,
                MetadataDirective = S3MetadataDirective.COPY,
            };
            await _client.CopyObjectAsync(request, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task DeleteAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken)
    {
        foreach (string[] batch in keys.Distinct(StringComparer.Ordinal).Chunk(MaxKeysPerRequest))
        {
            await CallAsync("delete", batch[0], cancellationToken, async () =>
            {
                DeleteObjectsRequest request = new()
                {
                    BucketName = _bucket,
                    Objects = batch.Select(key => new KeyVersion { Key = key }).ToList(),
                    Quiet = true,
                };
                DeleteObjectsResponse response = await _client.DeleteObjectsAsync(request, cancellationToken);

                // A key that doesn't exist counts as deleted in S3, so any error here is a real failure.
                DeleteError? error = response.DeleteErrors?.FirstOrDefault();
                if (error is not null)
                {
                    throw new ObjectStorageException("delete", error.Key);
                }
            });
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StoredKey>> ListAsync(string prefix, CancellationToken cancellationToken)
    {
        return await CallAsync("list", prefix, cancellationToken, async () =>
        {
            List<StoredKey> found = [];
            string? continuation = null;
            do
            {
                ListObjectsV2Request request = new()
                {
                    BucketName = _bucket,
                    Prefix = prefix,
                    MaxKeys = _pageSize,
                    ContinuationToken = continuation,
                };
                ListObjectsV2Response response = await _client.ListObjectsV2Async(request, cancellationToken);

                // SDK v4 leaves collections null when a page is empty.
                foreach (S3Object stored in response.S3Objects ?? [])
                {
                    DateTimeOffset lastModified = stored.LastModified is DateTime written
                        ? new DateTimeOffset(DateTime.SpecifyKind(written.ToUniversalTime(), DateTimeKind.Utc))
                        : DateTimeOffset.MinValue;
                    found.Add(new StoredKey(stored.Key, lastModified));
                }

                continuation = response.IsTruncated == true ? response.NextContinuationToken : null;
            }
            while (continuation is not null);

            found.Sort((left, right) => string.CompareOrdinal(left.Key, right.Key));
            return (IReadOnlyList<StoredKey>)found;
        });
    }

    /// <inheritdoc />
    public void Dispose() => _client.Dispose();

    private static async Task CallAsync(string operation, string key, CancellationToken cancellationToken, Func<Task> call) =>
        await CallAsync<bool>(operation, key, cancellationToken, async () =>
        {
            await call();
            return true;
        });

    /// <summary>Runs one SDK call and turns its failures into <see cref="ObjectStorageException"/>.</summary>
    private static async Task<T> CallAsync<T>(string operation, string key, CancellationToken cancellationToken, Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (ObjectStorageException)
        {
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception failure) when (failure is AmazonServiceException or AmazonClientException or HttpRequestException or IOException
            or OperationCanceledException)
        {
            // OperationCanceledException without the caller cancelling is the request timeout.
            throw new ObjectStorageException(operation, key, failure);
        }
    }
}
