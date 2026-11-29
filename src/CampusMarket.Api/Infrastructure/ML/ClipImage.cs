using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Infrastructure.Images;
using SkiaSharp;

namespace CampusMarket.Api.Infrastructure.ML;

// A photo the way CLIP was trained to see it: upright, the shorter side made 224 pixels, the middle 224 x 224
// square cut out, RGB values scaled to 0–1 and normalised with the mean and deviation of the CLIP training
// images, channels first (1 x 3 x 224 x 224). Decoded with the same code as the uploads (SkiaPhotoProcessor),
// so a phone photo is opened at a fraction of its size and its EXIF orientation is applied.
public static class ClipImage
{
    public const int Size = 224;

    private static readonly float[] Mean = [0.48145466f, 0.4578275f, 0.40821073f];
    private static readonly float[] Deviation = [0.26862954f, 0.26130258f, 0.27577711f];
    private static readonly SKSamplingOptions Sampling = new(SKCubicResampler.CatmullRom);

    public static Result<float[]> ToPixels(byte[] content)
    {
        // The longer side that makes the shorter one Size pixels.
        var upright = SkiaPhotoProcessor.DecodeUpright(content, size =>
            (int)Math.Ceiling(Size * (double)Math.Max(size.Width, size.Height) / Math.Max(1, Math.Min(size.Width, size.Height))));
        if (upright.IsFailure)
            return Result<float[]>.Failure(upright.Error);

        using var image = upright.Value;
        var info = new SKImageInfo(Size, Size, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(info);
        using (var canvas = new SKCanvas(bitmap))
        {
            // A transparent PNG is seen on white, the way it shows on the page (and every pixel is opaque, so
            // premultiplied values are the plain ones).
            canvas.Clear(SKColors.White);
            var scale = (float)Size / Math.Min(image.Width, image.Height);
            canvas.Translate((Size - image.Width * scale) / 2, (Size - image.Height * scale) / 2);
            canvas.Scale(scale);
            canvas.DrawImage(image, 0, 0, Sampling);
        }

        return Normalise(bitmap.Bytes);
    }

    // RGBA bytes, row after row → the three channels one after another, each (value / 255 - mean) / deviation.
    public static float[] Normalise(byte[] rgba)
    {
        const int plane = Size * Size;
        var pixels = new float[3 * plane];
        for (var i = 0; i < plane; i++)
            for (var channel = 0; channel < 3; channel++)
                pixels[channel * plane + i] = (rgba[i * 4 + channel] / 255f - Mean[channel]) / Deviation[channel];
        return pixels;
    }
}
