using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;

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
