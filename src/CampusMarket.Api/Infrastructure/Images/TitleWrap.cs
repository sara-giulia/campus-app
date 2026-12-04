using System.Text;

namespace CampusMarket.Api.Infrastructure.Images;

// Shared title wrapping for the SVG fallback illustration (SvgImageGenerator) and the branded share
// preview (SkiaShareImageRenderer), so a title lays out the same way on both. Whole words on lines of
// at most MaxLineLength characters, at most MaxLines lines, a longer word cut, and "…" when the title
// does not fit.
internal static class TitleWrap
{
    public const int MaxLineLength = 24;
    public const int MaxLines = 3;

    public static List<string> Lines(string title)
    {
        var lines = new List<string>();
        var current = new StringBuilder();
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

        lines.Add(current.ToString());

        if (lines.Count <= MaxLines)
            return lines;

        // The last kept line ends in "…": whole words dropped until it fits, so no word is cut in two.
        var kept = lines.Take(MaxLines).ToList();
        var last = kept[^1].TrimEnd('…');
        while (last.Length + 1 > MaxLineLength && last.Contains(' '))
            last = last[..last.LastIndexOf(' ')];
        kept[^1] = last[..Math.Min(last.Length, MaxLineLength - 1)] + "…";
        return kept;
    }
}
