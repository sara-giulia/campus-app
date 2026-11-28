using CampusMarket.Api;
using CampusMarket.Api.Common.Storage;
using CampusMarket.Api.Infrastructure.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;

namespace CampusMarket.UnitTests.Infrastructure.Storage;

// AddPhotoStorage branches on Storage:S3:ServiceUrl and the two Storage__S3__* env vars, so these tests
// drive it under every combination and check which implementation is registered. The env vars are read
// through Environment.GetEnvironmentVariable, which touches process-wide state; the tests set them,
// restore them in Dispose, and never run in parallel (xUnit's "Storage" collection is single-threaded).
[Collection("PhotoStorageRegistration")]
public sealed class PhotoStorageRegistrationTests : IDisposable
{
    private const string AccessKeyVar = "Storage__S3__AccessKey";
    private const string SecretKeyVar = "Storage__S3__SecretKey";

    private readonly string? _originalAccess = Environment.GetEnvironmentVariable(AccessKeyVar);
    private readonly string? _originalSecret = Environment.GetEnvironmentVariable(SecretKeyVar);

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(AccessKeyVar, _originalAccess);
        Environment.SetEnvironmentVariable(SecretKeyVar, _originalSecret);
    }

    private static IConfiguration ConfigWith(params (string Key, string? Value)[] pairs)
    {
        var dict = new Dictionary<string, string?>();
        foreach (var (key, value) in pairs)
            dict[key] = value;
        return new ConfigurationBuilder().AddInMemoryCollection(dict).Build();
    }

    private static IServiceCollection ServicesWith(IConfiguration configuration)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IWebHostEnvironment>(new FakeWebHostEnvironment());
        services.AddOptions<PhotoStorageOptions>().Bind(configuration.GetSection(PhotoStorageOptions.SectionName));
        CampusMarketSetup.AddPhotoStorage(services, configuration);
        return services;
    }

    [Fact]
    public void Given_NoS3Configuration_When_Adding_Then_RegistersLocalPhotoStorage()
    {
        Environment.SetEnvironmentVariable(AccessKeyVar, null);
        Environment.SetEnvironmentVariable(SecretKeyVar, null);

        using var provider = ServicesWith(ConfigWith()).BuildServiceProvider();

        provider.GetRequiredService<IPhotoStorage>().Should().BeOfType<LocalPhotoStorage>();
    }

    [Fact]
    public void Given_ServiceUrlAndBothKeys_When_Adding_Then_RegistersS3PhotoStorage()
    {
        Environment.SetEnvironmentVariable(AccessKeyVar, "ak");
        Environment.SetEnvironmentVariable(SecretKeyVar, "sk");

        using var provider = ServicesWith(ConfigWith(
            ("Storage:S3:ServiceUrl", "https://project.supabase.co/storage/v1/s3"),
            ("Storage:S3:Region", "eu-central-1"),
            ("Storage:S3:Bucket", "photos"),
            ("Storage:S3:PublicBaseUrl", "https://project.supabase.co/storage/v1/object/public/photos")
        )).BuildServiceProvider();

        provider.GetRequiredService<IPhotoStorage>().Should().BeOfType<S3PhotoStorage>();
    }

    [Fact]
    public void Given_ServiceUrlButAccessKeyMissing_When_Adding_Then_FallsBackToLocalPhotoStorage()
    {
        Environment.SetEnvironmentVariable(AccessKeyVar, null);
        Environment.SetEnvironmentVariable(SecretKeyVar, "sk");

        using var provider = ServicesWith(ConfigWith(
            ("Storage:S3:ServiceUrl", "https://project.supabase.co/storage/v1/s3")
        )).BuildServiceProvider();

        provider.GetRequiredService<IPhotoStorage>().Should().BeOfType<LocalPhotoStorage>();
    }

    [Fact]
    public void Given_BothKeysButServiceUrlMissing_When_Adding_Then_FallsBackToLocalPhotoStorage()
    {
        Environment.SetEnvironmentVariable(AccessKeyVar, "ak");
        Environment.SetEnvironmentVariable(SecretKeyVar, "sk");

        using var provider = ServicesWith(ConfigWith()).BuildServiceProvider();

        provider.GetRequiredService<IPhotoStorage>().Should().BeOfType<LocalPhotoStorage>();
    }

    private sealed class FakeWebHostEnvironment : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Test";
        public string ApplicationName { get; set; } = "CampusMarket.Tests";
        public string WebRootPath { get; set; } = string.Empty;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
