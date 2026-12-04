using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using SkiaSharp;

namespace CampusMarket.Api.Infrastructure.Images;

// The photo is decoded just large enough to cover 1200x630, centred and cropped (like CSS
// object-fit: cover), drawn on white (a transparent PNG/WebP would turn black in a JPEG) and encoded.
// The branded fallback draws the title and the category name on the category's background colour,
// so a listing whose only photo is an AI-generated SVG still shares with its own preview.
public sealed class SkiaShareImageRenderer : IShareImageRenderer
{
    public const int Quality = 85;

    private const float TitleFontSize = 72;
    private const float CategoryFontSize = 36;
    private const float TitleLineHeight = 86;
    private const float CategoryGap = 48;

    private static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    public Result<byte[]> Render(byte[] photo)
    {
        var decoded = SkiaPhotoProcessor.DecodeUpright(photo, CoverSide);
        if (decoded.IsFailure)
            return Result<byte[]>.Failure(decoded.Error);

        using var image = decoded.Value;
        var scale = Math.Max((float)IShareImageRenderer.Width / image.Width, (float)IShareImageRenderer.Height / image.Height);
        var width = image.Width * scale;
        var height = image.Height * scale;
        var destination = SKRect.Create(
            (IShareImageRenderer.Width - width) / 2, (IShareImageRenderer.Height - height) / 2, width, height);

        using var surface = SKSurface.Create(new SKImageInfo(
            IShareImageRenderer.Width, IShareImageRenderer.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.Clear(SKColors.White);
        surface.Canvas.DrawImage(image, destination, Sampling);

        using var snapshot = surface.Snapshot();
        using var encoded = snapshot.Encode(SKEncodedImageFormat.Jpeg, Quality);
        return encoded.ToArray();
    }

    public byte[] RenderBranded(string title, string categoryName, Category category)
    {
        var (background, accent) = CategoryPalette.ColorsFor(category);
        var lines = TitleWrap.Lines(title);

        using var surface = SKSurface.Create(new SKImageInfo(
            IShareImageRenderer.Width, IShareImageRenderer.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(SKColor.Parse(background));

        using var titleFont = new SKFont { Size = TitleFontSize, Embolden = true };
        using var categoryFont = new SKFont { Size = CategoryFontSize };
        using var titlePaint = new SKPaint { Color = SKColor.Parse("#1f1f1f"), IsAntialias = true };
        using var categoryPaint = new SKPaint { Color = SKColor.Parse(accent), IsAntialias = true };

        var blockHeight = lines.Count * TitleLineHeight + CategoryGap + CategoryFontSize;
        var firstBaseline = (IShareImageRenderer.Height - blockHeight) / 2 + TitleFontSize;
        var centerX = IShareImageRenderer.Width / 2f;

        for (var i = 0; i < lines.Count; i++)
            canvas.DrawText(lines[i], centerX, firstBaseline + i * TitleLineHeight, SKTextAlign.Center, titleFont, titlePaint);

        var categoryY = firstBaseline + (lines.Count - 1) * TitleLineHeight + CategoryGap + CategoryFontSize;
        canvas.DrawText(categoryName, centerX, categoryY, SKTextAlign.Center, categoryFont, categoryPaint);

        using var snapshot = surface.Snapshot();
        using var encoded = snapshot.Encode(SKEncodedImageFormat.Jpeg, Quality);
        return encoded.ToArray();
    }

    // The longer side the decoded photo needs so that both of its sides cover the 1200x630 frame
    // (the stored photos are at most 1600 px, so this stays small).
    internal static int CoverSide(SKSizeI size)
    {
        var scale = Math.Max((double)IShareImageRenderer.Width / size.Width, (double)IShareImageRenderer.Height / size.Height);
        return (int)Math.Ceiling(Math.Max(size.Width, size.Height) * scale);
    }
}
