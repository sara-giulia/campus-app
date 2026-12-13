using System.Net;
using System.Text.Json;
using CampusMarket.Api.Common.Translation;
using CampusMarket.Api.Infrastructure.Translation;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Logging;

namespace CampusMarket.UnitTests.Infrastructure.Translation;

public class DeepLTranslatorTests
{
    private const string FreeKey = "test-key:fx";
    private const string ProKey = "test-key-pro";
    private const string Title = "Manual de algebra";
    private const string Description = "Stare foarte buna";

    private readonly FakeHttpMessageHandler _handler = new();
    private readonly FakeLogger<DeepLTranslator> _logger = new();

    private DeepLTranslator Create(string key = FreeKey) =>
        new(new HttpClient(_handler) { BaseAddress = new Uri(DeepLTranslator.BaseAddressFor(key)) }, key, _logger);

    private static string Answer(params (string Text, string Source)[] translations) =>
        JsonSerializer.Serialize(new
        {
            translations = translations.Select(t => new { detected_source_language = t.Source, text = t.Text })
        });

    [Theory]
    [InlineData("abc:fx", "https://api-free.deepl.com/")]
    [InlineData("abc", "https://api.deepl.com/")]
    [InlineData("abc:FX", "https://api.deepl.com/")]
    public void Given_Key_When_ChoosingBaseAddress_Then_FreeOnlyForFxSuffix(string key, string expected) =>
        DeepLTranslator.BaseAddressFor(key).Should().Be(expected);

    [Fact]
    public async Task Given_FreeKey_When_Translating_Then_RequestGoesToTheFreeEndpoint()
    {
        _handler.ResponseBody = Answer(("Algebra book", "RO"), ("Very good condition", "RO"));

        await Create(FreeKey).TranslateAsync(Title, Description, "en");

        var request = _handler.Requests.Single().Request;
        request.RequestUri!.ToString().Should().Be("https://api-free.deepl.com/v2/translate");
    }

    [Fact]
    public async Task Given_ProKey_When_Translating_Then_RequestGoesToTheProEndpoint()
    {
        _handler.ResponseBody = Answer(("Algebra book", "RO"), ("Very good condition", "RO"));

        await Create(ProKey).TranslateAsync(Title, Description, "en");

        _handler.Requests.Single().Request.RequestUri!.ToString().Should().Be("https://api.deepl.com/v2/translate");
    }

    [Fact]
    public async Task Given_TitleAndDescription_When_Translating_Then_SendsBothTextsWithTheKeyHeader()
    {
        _handler.ResponseBody = Answer(("Algebra book", "RO"), ("Very good condition", "RO"));

        await Create().TranslateAsync(Title, Description, "en");

        var (request, body) = _handler.Requests.Single();
        request.Method.Should().Be(HttpMethod.Post);
        request.Headers.GetValues("Authorization").Single().Should().Be($"DeepL-Auth-Key {FreeKey}");
        using var json = JsonDocument.Parse(body);
        json.RootElement.GetProperty("text").EnumerateArray().Select(e => e.GetString()).Should().Equal(Title, Description);
        json.RootElement.GetProperty("target_lang").GetString().Should().Be("EN-US");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Given_NoDescription_When_Translating_Then_SendsOnlyTheTitle(string? description)
    {
        _handler.ResponseBody = Answer(("Algebra book", "RO"));

        var result = await Create().TranslateAsync(Title, description, "en");

        using var json = JsonDocument.Parse(_handler.Requests.Single().Body);
        json.RootElement.GetProperty("text").EnumerateArray().Select(e => e.GetString()).Should().Equal(Title);
        result.Description.Should().BeNull();
    }

    [Fact]
    public async Task Given_RomanianTarget_When_Translating_Then_TargetLangIsRo()
    {
        _handler.ResponseBody = Answer(("Manual de algebra", "EN"));

        await Create().TranslateAsync("Algebra book", null, "ro");

        using var json = JsonDocument.Parse(_handler.Requests.Single().Body);
        json.RootElement.GetProperty("target_lang").GetString().Should().Be("RO");
    }

    [Fact]
    public async Task Given_ValidAnswer_When_Translating_Then_ParsesTextsAndSourceLanguage()
    {
        _handler.ResponseBody = Answer(("Algebra book", "RO"), ("Very good condition", "RO"));

        var result = await Create().TranslateAsync(Title, Description, "en");

        result.Should().Be(new TranslatedText("Algebra book", "Very good condition", "RO"));
    }

    [Fact]
    public async Task Given_AnswerWithoutDetectedLanguage_When_Translating_Then_SourceLanguageIsEmpty()
    {
        _handler.ResponseBody = "{\"translations\":[{\"text\":\"Algebra book\"}]}";

        var result = await Create().TranslateAsync(Title, null, "en");

        result.SourceLanguage.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_Status456_When_Translating_Then_QuotaExceeded()
    {
        _handler.Status = (HttpStatusCode)456;

        var act = () => Create().TranslateAsync(Title, Description, "en");

        var thrown = await act.Should().ThrowAsync<TranslationUnavailableException>();
        thrown.Which.IsQuotaExceeded.Should().BeTrue();
        _logger.Entries.Should().Contain(e => e.Level == LogLevel.Warning && e.Message.Contains("456"));
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task Given_OtherErrorStatus_When_Translating_Then_UnavailableWithoutQuota(HttpStatusCode status)
    {
        _handler.Status = status;

        var act = () => Create().TranslateAsync(Title, Description, "en");

        var thrown = await act.Should().ThrowAsync<TranslationUnavailableException>();
        thrown.Which.IsQuotaExceeded.Should().BeFalse();
        _logger.Entries.Should().Contain(e => e.Message.Contains(((int)status).ToString()));
    }

    [Fact]
    public async Task Given_NetworkFailure_When_Translating_Then_Unavailable()
    {
        _handler.Throw = new HttpRequestException("connection refused");

        var act = () => Create().TranslateAsync(Title, Description, "en");

        var thrown = await act.Should().ThrowAsync<TranslationUnavailableException>();
        thrown.Which.IsQuotaExceeded.Should().BeFalse();
        thrown.Which.InnerException.Should().BeOfType<HttpRequestException>();
    }

    [Fact]
    public async Task Given_Timeout_When_Translating_Then_Unavailable()
    {
        _handler.Throw = new TaskCanceledException("timeout");

        var act = () => Create().TranslateAsync(Title, Description, "en");

        await act.Should().ThrowAsync<TranslationUnavailableException>();
    }

    [Fact]
    public async Task Given_CancelledToken_When_Translating_Then_CancellationIsNotWrapped()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        _handler.Throw = new TaskCanceledException("cancelled", null, cts.Token);

        var act = () => Create().TranslateAsync(Title, Description, "en", cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"translations\":[]}")]
    [InlineData("{}")]
    [InlineData("null")]
    public async Task Given_UnexpectedBody_When_Translating_Then_Unavailable(string body)
    {
        _handler.ResponseBody = body;

        var act = () => Create().TranslateAsync(Title, Description, "en");

        await act.Should().ThrowAsync<TranslationUnavailableException>();
    }

    [Fact]
    public async Task Given_FewerTranslationsThanTexts_When_Translating_Then_Unavailable()
    {
        _handler.ResponseBody = Answer(("Algebra book", "RO"));

        var act = () => Create().TranslateAsync(Title, Description, "en");

        await act.Should().ThrowAsync<TranslationUnavailableException>();
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "not json")]
    [InlineData((HttpStatusCode)456, "{}")]
    [InlineData(HttpStatusCode.InternalServerError, "{}")]
    public async Task Given_AnyFailure_When_Translating_Then_TheKeyAndTheTextAreNeverLogged(HttpStatusCode status, string body)
    {
        _handler.Status = status;
        _handler.ResponseBody = body;

        var act = () => Create().TranslateAsync(Title, Description, "en");
        var thrown = await act.Should().ThrowAsync<TranslationUnavailableException>();

        _logger.Entries.Should().NotBeEmpty();
        _logger.Entries.Select(e => e.Message).Should().OnlyContain(m =>
            !m.Contains("test-key") && !m.Contains(Title) && !m.Contains(Description));
        thrown.Which.Message.Should().NotContain("test-key");
    }

    [Fact]
    public async Task Given_NetworkFailureWithKeyInMessage_When_Translating_Then_TheKeyIsNeverLogged()
    {
        _handler.Throw = new HttpRequestException("failed for DeepL-Auth-Key test-key:fx");

        var act = () => Create().TranslateAsync(Title, Description, "en");
        await act.Should().ThrowAsync<TranslationUnavailableException>();

        _logger.Entries.Should().NotBeEmpty();
        _logger.Entries.Select(e => e.Message).Should().OnlyContain(m => !m.Contains("test-key"));
    }
}
