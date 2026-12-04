using System.Security.Cryptography;
using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.Api.Infrastructure.ML.Versions;

// The model files shipped with the API (ml/models, copied to ml-models/ by the csproj): what a BuiltIn version is.
public static class ShippedModels
{
    public const string CategoryFileName = "category-classification.zip";
    public const string SpamFileName = "spam-detection.zip";

    public static string FileName(MlModel model) => model switch
    {
        MlModel.Category => CategoryFileName,
        MlModel.Spam => SpamFileName,
        _ => throw new ArgumentOutOfRangeException(nameof(model), model, "Unknown model.")
    };

    public static string PathOf(MlOptions options, MlModel model) =>
        Path.Combine(AppContext.BaseDirectory, options.ModelsPath, FileName(model));

    /// <summary>Lower-case hex SHA-256 of the file (the format of ModelVersion.ModelSha256).</summary>
    public static async Task<string> Sha256Async(string path, CancellationToken ct)
    {
        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream, ct);
        return Convert.ToHexStringLower(hash);
    }
}
