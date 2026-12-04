using CampusMarket.Api.Domain.Common;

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
}
