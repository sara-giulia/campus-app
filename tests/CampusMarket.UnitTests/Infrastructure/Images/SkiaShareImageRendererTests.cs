using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Infrastructure.Images;
using SkiaSharp;

namespace CampusMarket.UnitTests.Infrastructure.Images;

public class SkiaShareImageRendererTests
{
    // A bitmap: left half red, right half blue, transparent when asked, encoded in the given format.
    private static byte[] BuildImage(SKEncodedImageFormat format, int width, int height, bool transparent = false)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(transparent ? SKColors.Transparent : SKColors.Blue);
        if (!transparent)
        {
            using var canvas = new SKCanvas(bitmap);
            using var paint = new SKPaint { Color = SKColors.Red };
            canvas.DrawRect(0, 0, width / 2f, height, paint);
        }
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 95);
        return data.ToArray();
    }

    private static (SKEncodedImageFormat Format, int Width, int Height, SKBitmap Pixels) Decode(byte[] bytes)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        return (codec.EncodedFormat, codec.Info.Width, codec.Info.Height, SKBitmap.Decode(bytes));
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Webp, 1600, 1200)]
    [InlineData(SKEncodedImageFormat.Png, 300, 900)]
    [InlineData(SKEncodedImageFormat.Jpeg, 4000, 1000)]
    public void Given_Photo_When_Rendering_Then_Returns1200x630Jpeg(SKEncodedImageFormat format, int width, int height)
    {
        var result = new SkiaShareImageRenderer().Render(BuildImage(format, width, height));

        result.IsSuccess.Should().BeTrue();
        var (encoded, w, h, pixels) = Decode(result.Value);
        using (pixels)
        {
            encoded.Should().Be(SKEncodedImageFormat.Jpeg);
            w.Should().Be(IShareImageRenderer.Width);
            h.Should().Be(IShareImageRenderer.Height);
        }
    }

    [Fact]
    public void Given_WidePhoto_When_Rendering_Then_KeepsTheCentreAndFillsTheFrame()
    {
        var result = new SkiaShareImageRenderer().Render(BuildImage(SKEncodedImageFormat.Png, 1600, 600));

        var (_, _, _, pixels) = Decode(result.Value);
        using (pixels)
        {
            var left = pixels.GetPixel(10, 315);
            var right = pixels.GetPixel(1190, 315);
            left.Red.Should().BeGreaterThan(200);
            left.Blue.Should().BeLessThan(60);
            right.Blue.Should().BeGreaterThan(200);
            right.Red.Should().BeLessThan(60);
        }
    }

    [Fact]
    public void Given_TransparentPhoto_When_Rendering_Then_BackgroundIsWhite()
    {
        var result = new SkiaShareImageRenderer().Render(BuildImage(SKEncodedImageFormat.Png, 400, 300, transparent: true));

        var (_, _, _, pixels) = Decode(result.Value);
        using (pixels)
        {
            var pixel = pixels.GetPixel(600, 315);
            pixel.Red.Should().BeGreaterThan(240);
            pixel.Green.Should().BeGreaterThan(240);
            pixel.Blue.Should().BeGreaterThan(240);
        }
    }

    [Fact]
    public void Given_BytesThatAreNotAnImage_When_Rendering_Then_ReturnsInvalidFormat()
    {
        var result = new SkiaShareImageRenderer().Render([1, 2, 3, 4, 5]);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Photo.InvalidFormat");
    }

    [Theory]
    [InlineData(1600, 1200, 1200)]
    [InlineData(1200, 630, 1200)]
    [InlineData(300, 900, 3600)]
    [InlineData(4000, 1000, 2520)]
    public void Given_Size_When_ComputingTheCoverSide_Then_BothSidesCoverTheFrame(int width, int height, int expected)
    {
        SkiaShareImageRenderer.CoverSide(new SKSizeI(width, height)).Should().Be(expected);
    }
}
