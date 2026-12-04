using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Infrastructure.Images;

// Per-category background and accent colours, used by both the SVG fallback illustration and the
// branded share preview so a listing's preview on WhatsApp or Facebook matches its /listings page.
internal static class CategoryPalette
{
    public static (string Background, string Accent) ColorsFor(Category category) =>
        category switch
        {
            Category.Textbook => ("#fde7e1", "#c9361f"),
            Category.Notes => ("#fff4d6", "#b7791f"),
            Category.Electronics => ("#e3ecfb", "#2f5fb3"),
            Category.LabEquipment => ("#e2f4ec", "#1f7a55"),
            _ => ("#efe9f7", "#6b46c1"),
        };
}
