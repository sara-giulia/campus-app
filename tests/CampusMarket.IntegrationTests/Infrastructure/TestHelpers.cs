using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Common.Storage;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CampusMarket.IntegrationTests.Infrastructure;

// Small helpers shared by the test classes that start their own copy of the API (the generated images
// tests and others), so each class does not keep its own copy of them.
public static class TestHelpers
{
    // A client of that copy of the API, logged in as this member (a Student unless another role is given).
    public static HttpClient LoggedInClient(WebApplicationFactory<Program> app, Guid memberId, string role = "Student")
    {
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(memberId, role));
        return client;
    }

    // A copy of the API on the same database whose photo storage fails every save with this exception
    // ("io": IOException, a full or unreachable disk; "access": UnauthorizedAccessException, a disk without
    // write access), with its logs captured. Used by the listing photo and the avatar upload tests.
    public static WebApplicationFactory<Program> WithFailingPhotoStorage(
        CampusMarketApiFactory factory, string failure, CapturingLoggerProvider logs)
    {
        Exception exception = failure switch
        {
            "io" => new IOException(ThrowingPhotoStorage.SecretMessage),
            "access" => new UnauthorizedAccessException(ThrowingPhotoStorage.SecretMessage),
            _ => throw new ArgumentOutOfRangeException(nameof(failure), failure, "Use io or access.")
        };
        return factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPhotoStorage>();
                services.AddSingleton<IPhotoStorage>(new ThrowingPhotoStorage(exception));
            });
        });
    }

    // The 503 ProblemDetails Photo.StorageFailed of an upload whose storage failed: the exception message stays
    // out of the body and is logged once as a Warning, with the exception, by the handler (logCategory).
    public static async Task AssertStorageFailedAsync(
        HttpResponseMessage response, string instance, CapturingLoggerProvider logs, string logCategory, string failure)
    {
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>();
        problem!.Status.Should().Be((int)HttpStatusCode.ServiceUnavailable);
        problem.Code.Should().Be("Photo.StorageFailed");
        problem.Instance.Should().Be(instance);
        problem.TraceId.Should().NotBeEmpty();
        (await response.Content.ReadAsStringAsync()).Should().NotContain("secret");

        var expectedType = failure == "io" ? typeof(IOException) : typeof(UnauthorizedAccessException);
        logs.Entries.Where(e => e.Category == logCategory).Should().ContainSingle()
            .Which.Should().Match<CapturingLoggerProvider.Entry>(e =>
                e.Level == LogLevel.Warning
                && e.Exception != null
                && e.Exception.GetType() == expectedType
                && e.Message.Contains("could not be stored"));
    }

    // The 400 ValidationProblem of the ValidationFilter for an offer amount that is not above 0.
    public static async Task AssertAmountValidationProblemAsync(HttpResponseMessage response, string instance)
    {
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        problem!.Status.Should().Be((int)HttpStatusCode.BadRequest);
        problem.Instance.Should().Be(instance);
        problem.Errors.Should().ContainSingle().Which.Key.Should().Be("amount");
        problem.Errors["amount"].Should().ContainSingle().Which.Should().Be("The amount must be greater than 0.");
        problem.Extensions["code"]!.ToString().Should().Be("Request.Invalid");
        problem.Extensions["traceId"]!.ToString().Should().NotBeEmpty();
    }

    // Checks every 50 ms until the condition holds or the time runs out; the only place with Task.Delay.
    public static async Task<bool> WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
                return true;

            await Task.Delay(50);
        }

        return condition();
    }

    // The upload form of POST /listings/{id}/photos with a PNG in the field "file".
    public static MultipartFormDataContent PngForm(byte[] content)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return new MultipartFormDataContent { { file, "file", "listing-photo.png" } };
    }

    // A file of the repository (for example postman/files/listing-photo.png), found above the test output folder.
    public static string FindRepoFile(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine([dir.FullName, .. parts])))
            dir = dir.Parent;

        return dir is null
            ? throw new FileNotFoundException($"Could not find {Path.Combine(parts)} above {AppContext.BaseDirectory}")
            : Path.Combine([dir.FullName, .. parts]);
    }
}
