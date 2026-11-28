namespace CampusMarket.Api.Common.Storage;

// "Storage:S3" section of the configuration. When ServiceUrl is set (and the Storage__S3__AccessKey /
// Storage__S3__SecretKey environment variables are set), S3PhotoStorage is used instead of the local
// disk. The access key and the secret key never come from appsettings: they are read straight from
// environment variables at startup, so a copy of the configuration file cannot be used to sign requests.
// For a Supabase public bucket: ServiceUrl = "https://<project>.supabase.co/storage/v1/s3",
// Region = "eu-central-1" (any region works, path-style requests are forced), Bucket = "photos",
// PublicBaseUrl = "https://<project>.supabase.co/storage/v1/object/public/photos".
public sealed class S3PhotoStorageOptions
{
    public const string SectionName = "Storage:S3";

    public string ServiceUrl { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;
    public string Bucket { get; set; } = string.Empty;
    public string PublicBaseUrl { get; set; } = string.Empty;
}
