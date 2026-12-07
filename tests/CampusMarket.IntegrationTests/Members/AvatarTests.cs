using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Members.GetPublicProfile;
using CampusMarket.Api.Features.Members.UploadMyAvatar;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Members;

public sealed class AvatarTests : IntegrationTestBase
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Given_Member_When_UploadingJpeg_Then_Returns200AndServesWebPImageAndThumbnail()
    {
        // Arrange
        var member = await SeedMemberAsync();
        AuthenticateAs(member.Id);
        using var form = Form(TestImages.Jpeg(60, 60, orientation: 6), "me.jpg", "image/jpeg");

        // Act
        var response = await Client.PutAsync("/api/v1/members/me/avatar", form);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<UploadMyAvatarResponse>(Json);
        var saved = await GetSavedAsync();
        body!.AvatarUrl.Should().Be($"/api/v1/members/{member.Id}/avatar/{saved.AvatarId}");

        Client.DefaultRequestHeaders.Authorization = null;
        foreach (var url in new[] { body.AvatarUrl, $"{body.AvatarUrl}/thumbnail" })
        {
            var file = await Client.GetAsync(url);
            file.StatusCode.Should().Be(HttpStatusCode.OK);
            file.Content.Headers.ContentType!.MediaType.Should().Be("image/webp");
            var bytes = await file.Content.ReadAsByteArrayAsync();
            TestImages.IsWebP(bytes).Should().BeTrue();
            bytes.AsSpan().IndexOf("Exif"u8).Should().Be(-1);
        }

        var profile = await Client.GetFromJsonAsync<GetPublicProfileResponse>($"/api/v1/members/{member.Id}/profile", Json);
        profile!.AvatarUrl.Should().Be(body.AvatarUrl);
    }

    [Fact]
    public async Task Given_MemberWithAvatar_When_ReplacingAndRemoving_Then_OldUrlsAreNotFound()
    {
        // Arrange
        var member = await SeedMemberAsync();
        AuthenticateAs(member.Id);
        var first = await UploadAsync();

        // Act
        var second = await UploadAsync();
        var firstAfterReplace = await Client.GetAsync(first);
        var removed = await Client.DeleteAsync("/api/v1/members/me/avatar");
        var secondAfterRemove = await Client.GetAsync(second);

        // Assert
        second.Should().NotBe(first);
        firstAfterReplace.StatusCode.Should().Be(HttpStatusCode.NotFound);
        removed.StatusCode.Should().Be(HttpStatusCode.NoContent);
        secondAfterRemove.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await GetSavedAsync()).AvatarId.Should().BeNull();
        Directory.GetFiles(Path.Combine(Factory.PhotosPath, member.Id.ToString())).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_Member_When_UploadingGif_Then_Returns400AndSavesNothing()
    {
        // Arrange
        var member = await SeedMemberAsync();
        AuthenticateAs(member.Id);
        using var form = Form("GIF89a"u8.ToArray(), "me.png", "image/png");

        // Act
        var response = await Client.PutAsync("/api/v1/members/me/avatar", form);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var error = await response.Content.ReadFromJsonAsync<Error>(Json);
        error!.Code.Should().Be("Photo.InvalidFormat");
        (await GetSavedAsync()).AvatarId.Should().BeNull();
    }

    [Fact]
    public async Task Given_NoToken_When_UploadingOrRemoving_Then_Returns401()
    {
        // Arrange
        await SeedMemberAsync();
        using var form = Form(TestImages.Png(20, 20), "me.png", "image/png");

        // Act
        var upload = await Client.PutAsync("/api/v1/members/me/avatar", form);
        var remove = await Client.DeleteAsync("/api/v1/members/me/avatar");

        // Assert
        upload.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        remove.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await GetSavedAsync()).AvatarId.Should().BeNull();
    }

    private async Task<Member> SeedMemberAsync()
    {
        var member = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        await SeedAsync(member);
        return member;
    }

    private Task<Member> GetSavedAsync() => QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync());

    private async Task<string> UploadAsync()
    {
        using var form = Form(TestImages.Png(20, 20), "me.png", "image/png");
        var response = await Client.PutAsync("/api/v1/members/me/avatar", form);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<UploadMyAvatarResponse>(Json))!.AvatarUrl;
    }

    private static MultipartFormDataContent Form(byte[] content, string fileName, string contentType)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { file, "file", fileName } };
    }
}
