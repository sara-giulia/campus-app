using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Common.Images;

// The picture of a share preview (og:image): the cover photo cropped to 1200x630 and encoded as JPEG,
// because WhatsApp and Facebook do not show SVG and are not reliable with WebP, and every stored photo
// is one of the two. SkiaShareImageRenderer does it.
public interface IShareImageRenderer
{
    public const int Width = 1200;
    public const int Height = 630;

    // Photo.InvalidFormat when the bytes cannot be read, Photo.TooManyPixels for a too large image.
    Result<byte[]> Render(byte[] photo);

    // The share preview of a listing whose only picture is an AI-generated SVG (which WhatsApp and
    // Facebook do not render): a 1200x630 JPEG in the category's colours, with the title and the
    // category name. Keeps the look consistent with the on-site SVG illustration.
    byte[] RenderBranded(string title, string categoryName, Category category);
}
