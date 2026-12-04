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

    // Same wrap limits as the SVG illustration (SvgImageGenerator), so a title fits the same way on both.
    private const int MaxLineLength = 24;
    private const int MaxLines = 3;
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
        var lines = WrapTitle(title);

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

    // Same wrapping as SvgImageGenerator.WrapTitle so the share preview looks like the on-site illustration.
    private static List<string> WrapTitle(string title)
    {
        var lines = new List<string>();
        var current = new System.Text.StringBuilder();
        foreach (var word in title.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var piece = word.Length > MaxLineLength ? word[..(MaxLineLength - 1)] + "…" : word;
            if (current.Length > 0 && current.Length + 1 + piece.Length > MaxLineLength)
            {
                lines.Add(current.ToString());
                current.Clear();
            }

            current.Append(current.Length > 0 ? " " : string.Empty).Append(piece);
        }

        if (current.Length > 0)
            lines.Add(current.ToString());
        if (lines.Count == 0)
            lines.Add(string.Empty);

        if (lines.Count <= MaxLines)
            return lines;

        var kept = lines.Take(MaxLines).ToList();
        var last = kept[^1].TrimEnd('…');
        while (last.Length + 1 > MaxLineLength && last.Contains(' '))
            last = last[..last.LastIndexOf(' ')];
        kept[^1] = last[..Math.Min(last.Length, MaxLineLength - 1)] + "…";
        return kept;
    }
}
