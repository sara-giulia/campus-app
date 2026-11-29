using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Infrastructure.ML;
using SkiaSharp;

namespace CampusMarket.UnitTests.Infrastructure.ML;

public class ClipImageTests
{
    private const int Plane = ClipImage.Size * ClipImage.Size;
    private const int OutputLength = 3 * Plane;

    private static readonly float[] Mean = [0.48145466f, 0.4578275f, 0.40821073f];
    private static readonly float[] Deviation = [0.26862954f, 0.26130258f, 0.27577711f];

    private static readonly byte[] JpegStartWithGarbage = [0xFF, 0xD8, 0xFF, 0x13, 0x37, 0x42, 0x00, 0x99, 0xAB, 0xCD, 0xEF, 0x01, 0x02, 0x03];

    private static float White(int channel) => (1f - Mean[channel]) / Deviation[channel];

    private static float Black(int channel) => -Mean[channel] / Deviation[channel];

    private static float At(float[] pixels, int channel, int x, int y) => pixels[channel * Plane + y * ClipImage.Size + x];

    private static byte[] Encode(SKBitmap bitmap, SKEncodedImageFormat format)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 95);
        return data.ToArray();
    }

    private static byte[] BuildFilled(SKEncodedImageFormat format, int width, int height, SKColor color)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(color);
        return Encode(bitmap, format);
    }

    // Blue, with a red quarter in the top-left corner (the same picture as in SkiaPhotoProcessorTests).
    private static byte[] BuildRedCorner(SKEncodedImageFormat format, int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Blue);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint { Color = SKColors.Red })
            canvas.DrawRect(0, 0, width / 2f, height / 2f, paint);
        return Encode(bitmap, format);
    }

    // Red on the left quarter, green in the middle half, blue on the right quarter.
    private static byte[] BuildThreeBands(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Green);
        using (var canvas = new SKCanvas(bitmap))
        using (var red = new SKPaint { Color = SKColors.Red })
        using (var blue = new SKPaint { Color = SKColors.Blue })
        {
            canvas.DrawRect(0, 0, width / 4f, height, red);
            canvas.DrawRect(width * 3 / 4f, 0, width / 4f, height, blue);
        }
        return Encode(bitmap, SKEncodedImageFormat.Png);
    }

    // The EXIF APP1 block of SkiaPhotoProcessorTests (Model "Pixel 9 Pro" and the given Orientation), right after FF D8.
    private static byte[] WithExif(byte[] jpeg, byte orientation)
    {
        byte[] app1 =
        [
            0xFF, 0xE1, 0x00, 0x3A,
            .. "Exif\0\0"u8,
            .. "II"u8, 0x2A, 0x00, 0x08, 0x00, 0x00, 0x00,
            0x02, 0x00,
            0x10, 0x01, 0x02, 0x00, 0x0C, 0x00, 0x00, 0x00, 0x26, 0x00, 0x00, 0x00,
            0x12, 0x01, 0x03, 0x00, 0x01, 0x00, 0x00, 0x00, orientation, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00,
            .. "Pixel 9 Pro\0"u8
        ];
        return [.. jpeg.AsSpan(0, 2), .. app1, .. jpeg.AsSpan(2)];
    }

    [Fact]
    public void Given_Jpeg640x480_When_ConvertingToPixels_Then_Returns3x224x224Values()
    {
        var content = BuildRedCorner(SKEncodedImageFormat.Jpeg, 640, 480);

        var result = ClipImage.ToPixels(content);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(OutputLength);
    }

    [Fact]
    public void Given_Png100x300_When_ConvertingToPixels_Then_Returns3x224x224Values()
    {
        var content = BuildRedCorner(SKEncodedImageFormat.Png, 100, 300);

        var result = ClipImage.ToPixels(content);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(OutputLength);
    }

    [Fact]
    public void Given_SmallWebP50x50_When_ConvertingToPixels_Then_IsEnlargedTo3x224x224Values()
    {
        var content = BuildRedCorner(SKEncodedImageFormat.Webp, 50, 50);

        var result = ClipImage.ToPixels(content);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(OutputLength);
    }

    [Fact]
    public void Given_VeryWidePng3000x2_When_ConvertingToPixels_Then_Returns3x224x224Values()
    {
        var content = BuildRedCorner(SKEncodedImageFormat.Png, 3000, 2);

        var result = ClipImage.ToPixels(content);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(OutputLength);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Given_WhitePng_When_ConvertingToPixels_Then_EveryValueOfTheChannelIsTheWhiteValue(int channel)
    {
        var content = BuildFilled(SKEncodedImageFormat.Png, 300, 200, SKColors.White);

        var result = ClipImage.ToPixels(content);

        result.IsSuccess.Should().BeTrue();
        result.Value.Skip(channel * Plane).Take(Plane).Should().OnlyContain(v => Math.Abs(v - White(channel)) < 1e-4);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Given_BlackPng_When_ConvertingToPixels_Then_EveryValueOfTheChannelIsTheBlackValue(int channel)
    {
        var content = BuildFilled(SKEncodedImageFormat.Png, 300, 200, SKColors.Black);

        var result = ClipImage.ToPixels(content);

        result.IsSuccess.Should().BeTrue();
        result.Value.Skip(channel * Plane).Take(Plane).Should().OnlyContain(v => Math.Abs(v - Black(channel)) < 1e-4);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Given_WhiteJpeg_When_ConvertingToPixels_Then_EveryValueOfTheChannelIsCloseToTheWhiteValue(int channel)
    {
        var content = BuildFilled(SKEncodedImageFormat.Jpeg, 300, 200, SKColors.White);

        var result = ClipImage.ToPixels(content);

        result.IsSuccess.Should().BeTrue();
        result.Value.Skip(channel * Plane).Take(Plane).Should().OnlyContain(v => Math.Abs(v - White(channel)) < 0.02);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Given_BlackJpeg_When_ConvertingToPixels_Then_EveryValueOfTheChannelIsCloseToTheBlackValue(int channel)
    {
        var content = BuildFilled(SKEncodedImageFormat.Jpeg, 300, 200, SKColors.Black);

        var result = ClipImage.ToPixels(content);

        result.IsSuccess.Should().BeTrue();
        result.Value.Skip(channel * Plane).Take(Plane).Should().OnlyContain(v => Math.Abs(v - Black(channel)) < 0.02);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 223)]
    [InlineData(223, 0)]
    [InlineData(223, 223)]
    public void Given_Png448x224WithThreeBands_When_ConvertingToPixels_Then_OnlyTheGreenMiddleIsKept(int x, int y)
    {
        var content = BuildThreeBands(448, 224);

        var result = ClipImage.ToPixels(content);

        result.IsSuccess.Should().BeTrue();
        At(result.Value, 0, x, y).Should().BeApproximately(Black(0), 1e-3f);
        At(result.Value, 1, x, y).Should().BeApproximately((128f / 255f - Mean[1]) / Deviation[1], 1e-3f);
        At(result.Value, 2, x, y).Should().BeApproximately(Black(2), 1e-3f);
    }

    [Fact]
    public void Given_TransparentPng_When_ConvertingToPixels_Then_EveryValueIsTheWhiteValue()
    {
        var content = BuildFilled(SKEncodedImageFormat.Png, 100, 100, SKColors.Transparent);

        var result = ClipImage.ToPixels(content);

        result.IsSuccess.Should().BeTrue();
        result.Value.Take(Plane).Should().OnlyContain(v => Math.Abs(v - White(0)) < 1e-4);
        result.Value.Skip(Plane).Take(Plane).Should().OnlyContain(v => Math.Abs(v - White(1)) < 1e-4);
        result.Value.Skip(2 * Plane).Should().OnlyContain(v => Math.Abs(v - White(2)) < 1e-4);
    }

    [Fact]
    public void Given_JpegWithExifOrientation6_When_ConvertingToPixels_Then_RedCornerIsAtTheTopRight()
    {
        var content = WithExif(BuildRedCorner(SKEncodedImageFormat.Jpeg, 40, 20), 6);

        var result = ClipImage.ToPixels(content);

        result.IsSuccess.Should().BeTrue();
        At(result.Value, 0, 200, 20).Should().BeApproximately(White(0), 0.15f);
        At(result.Value, 2, 200, 20).Should().BeApproximately(Black(2), 0.15f);
        At(result.Value, 0, 20, 20).Should().BeApproximately(Black(0), 0.15f);
        At(result.Value, 2, 20, 20).Should().BeApproximately(White(2), 0.15f);
    }

    [Fact]
    public void Given_GarbageAfterJpegStart_When_ConvertingToPixels_Then_ReturnsInvalidFormat()
    {
        var result = ClipImage.ToPixels(JpegStartWithGarbage);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Photo.InvalidFormat");
        result.Error.Message.Should().Be("Only JPEG, PNG and WebP images are allowed.");
    }

    [Fact]
    public void Given_Gray8Png8000x5001_When_ConvertingToPixels_Then_ReturnsTooManyPixels()
    {
        using var bitmap = new SKBitmap(new SKImageInfo(8000, 5001, SKColorType.Gray8, SKAlphaType.Opaque));
        bitmap.Erase(SKColors.Gray);
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var content = encoded.ToArray();

        var result = ClipImage.ToPixels(content);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Photo.TooManyPixels");
        result.Error.Message.Should().Be("A photo can have at most 40 megapixels.");
    }

    [Fact]
    public void Given_RgbaWithKnownValues_When_Normalising_Then_ReturnsTheExactValuesChannelsFirst()
    {
        var rgba = new byte[Plane * 4];
        rgba[0] = 255;
        rgba[1] = 0;
        rgba[2] = 128;
        rgba[3] = 77;

        var pixels = ClipImage.Normalise(rgba);

        pixels.Should().HaveCount(OutputLength);
        pixels[0].Should().BeApproximately((1f - 0.48145466f) / 0.26862954f, 1e-6f);
        pixels[Plane].Should().BeApproximately(-0.4578275f / 0.26130258f, 1e-6f);
        pixels[2 * Plane].Should().BeApproximately((128f / 255f - 0.40821073f) / 0.27577711f, 1e-6f);
    }

    [Fact]
    public void Given_SecondPixel_When_Normalising_Then_ItsValuesAreAtIndexOneOfEachChannel()
    {
        var rgba = new byte[Plane * 4];
        rgba[4] = 51;
        rgba[5] = 102;
        rgba[6] = 204;

        var pixels = ClipImage.Normalise(rgba);

        pixels[1].Should().BeApproximately((0.2f - 0.48145466f) / 0.26862954f, 1e-5f);
        pixels[Plane + 1].Should().BeApproximately((0.4f - 0.4578275f) / 0.26130258f, 1e-5f);
        pixels[2 * Plane + 1].Should().BeApproximately((0.8f - 0.40821073f) / 0.27577711f, 1e-5f);
    }

    [Fact]
    public void Given_TwoArraysThatDifferOnlyInAlpha_When_Normalising_Then_ResultsAreEqual()
    {
        var opaque = new byte[Plane * 4];
        var transparent = new byte[Plane * 4];
        opaque[0] = transparent[0] = 10;
        opaque[3] = 255;
        transparent[3] = 0;

        var first = ClipImage.Normalise(opaque);
        var second = ClipImage.Normalise(transparent);

        first.Should().Equal(second);
    }
}
