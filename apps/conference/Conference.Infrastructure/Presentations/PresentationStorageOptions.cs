namespace Conference.Infrastructure.Presentations;

/// <summary>
/// Where presentations are kept: a Cloudflare R2 bucket, bound from the <c>PresentationStorage</c> section (feature 018,
/// research R8). The key pair is a secret: user-secrets locally, environment variables on Render
/// (<c>PresentationStorage__AccessKeyId</c>, <c>PresentationStorage__SecretAccessKey</c>), never in appsettings.json
/// and never logged.
/// </summary>
/// <remarks>
/// <c>ToString</c> is not overridden on purpose: a record or a custom one could print the secret into a log.
/// </remarks>
public sealed class PresentationStorageOptions
{
    /// <summary>The configuration section name.</summary>
    public const string SectionName = "PresentationStorage";

    private const int RequiredCount = 4;

    /// <summary>The Cloudflare account id; the R2 address is built from it (<c>PresentationStorage:AccountId</c>).</summary>
    public string? AccountId { get; set; }

    /// <summary>The bucket, one per environment (<c>PresentationStorage:Bucket</c>).</summary>
    public string? Bucket { get; set; }

    /// <summary>The R2 token's access key id (<c>PresentationStorage:AccessKeyId</c>). Secret.</summary>
    public string? AccessKeyId { get; set; }

    /// <summary>The R2 token's secret access key (<c>PresentationStorage:SecretAccessKey</c>). Secret.</summary>
    public string? SecretAccessKey { get; set; }

    /// <summary>
    /// Replaces the R2 address <c>https://{AccountId}.r2.cloudflarestorage.com</c> (<c>PresentationStorage:ServiceUrl</c>).
    /// Optional; the MinIO tests use it.
    /// </summary>
    public string? ServiceUrl { get; set; }

    /// <summary>Whether all four required settings are set.</summary>
    public bool IsConfigured => MissingKeys().Count == 0;

    /// <summary>Whether none of the four required settings is set.</summary>
    public bool IsEmpty => MissingKeys().Count == RequiredCount;

    /// <summary>The names of the required settings that aren't set, as <c>PresentationStorage:Name</c>.</summary>
    /// <returns>The missing settings' names; never their values.</returns>
    public IReadOnlyList<string> MissingKeys()
    {
        List<string> missing = [];
        AddIfMissing(missing, nameof(AccountId), AccountId);
        AddIfMissing(missing, nameof(Bucket), Bucket);
        AddIfMissing(missing, nameof(AccessKeyId), AccessKeyId);
        AddIfMissing(missing, nameof(SecretAccessKey), SecretAccessKey);
        return missing;
    }

    private static void AddIfMissing(List<string> missing, string name, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            missing.Add($"{SectionName}:{name}");
        }
    }
}
