using System.Globalization;
using System.Text;

namespace CampusMarket.ML.DatasetGenerator;

public sealed partial class Generator
{
    private static readonly string[] Emojis =
    {
        "📚", "💻", "📱", "🎧", "🔬", "⚡", "🔥", "✨", "👌", "🎓", "🏷️", "💡", "🛒", "📖",
    };

    private static readonly (string Pattern, string Replacement)[] Abbreviations =
    {
        ("vand ", "vand "),
        ("Vand ", "Vand "),
        ("stare foarte buna", "stare f buna"),
        ("Stare foarte buna", "Stare f buna"),
        ("pentru", "pt"),
        ("Pentru", "Pt"),
        ("negociabil", "neg."),
        ("Negociabil", "Neg."),
        ("semestru", "sem"),
        ("semestrul", "sem"),
        ("editie", "ed."),
        ("volum", "vol."),
        ("ca nou", "ca nou, impecabil"),
    };

    private string DecorateTitle(string title)
    {
        var text = title;
        if (_rng.NextDouble() < StripDiacriticsRate)
        {
            text = StripDiacritics(text);
        }
        if (_rng.NextDouble() < TypoRate)
        {
            text = IntroduceTypo(text, _rng);
        }
        if (_rng.NextDouble() < AbbreviationRate)
        {
            text = ApplyAbbreviations(text, _rng);
        }
        var capsRoll = _rng.NextDouble();
        if (capsRoll < AllCapsRate)
        {
            text = text.ToUpperInvariant();
        }
        else if (capsRoll < AllCapsRate + RandomCapsRate)
        {
            text = RandomizeCaps(text);
        }
        if (_rng.NextDouble() < EmojiRate)
        {
            text = AddEmoji(text, _rng);
        }
        return text;
    }

    private static string DecorateDescription(string description, Random rng, bool allowAbbrev = true)
    {
        if (string.IsNullOrEmpty(description))
        {
            return description;
        }
        var text = description;
        if (rng.NextDouble() < StripDiacriticsRate)
        {
            text = StripDiacritics(text);
        }
        if (allowAbbrev && rng.NextDouble() < AbbreviationRate)
        {
            text = ApplyAbbreviations(text, rng);
        }
        if (rng.NextDouble() < TypoRate)
        {
            text = IntroduceTypo(text, rng);
        }
        if (rng.NextDouble() < EmojiRate)
        {
            text = AddEmoji(text, rng);
        }
        return text;
    }

    private static string StripDiacritics(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var character in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(character);
            if (category != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(character);
            }
        }
        return sb.ToString()
            .Normalize(NormalizationForm.FormC)
            .Replace('ș', 's')
            .Replace('Ș', 'S')
            .Replace('ț', 't')
            .Replace('Ț', 'T');
    }

    private static string ApplyAbbreviations(string value, Random rng)
    {
        var text = value;
        foreach (var (pattern, replacement) in Abbreviations)
        {
            if (rng.NextDouble() < 0.6)
            {
                text = text.Replace(pattern, replacement, StringComparison.Ordinal);
            }
        }
        return text;
    }

    private static string IntroduceTypo(string value, Random rng)
    {
        if (value.Length < 4)
        {
            return value;
        }
        var chars = value.ToCharArray();
        var attempts = 0;
        while (attempts++ < 6)
        {
            var idx = rng.Next(chars.Length - 1);
            if (char.IsLetter(chars[idx]) && char.IsLetter(chars[idx + 1]) && chars[idx] != ' ')
            {
                (chars[idx], chars[idx + 1]) = (chars[idx + 1], chars[idx]);
                return new string(chars);
            }
        }
        return value;
    }

    private string RandomizeCaps(string value)
    {
        var chars = value.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (!char.IsLetter(chars[i]))
            {
                continue;
            }
            chars[i] = _rng.NextDouble() < 0.5
                ? char.ToUpperInvariant(chars[i])
                : char.ToLowerInvariant(chars[i]);
        }
        return new string(chars);
    }

    private static string AddEmoji(string value, Random rng)
    {
        var emoji = Emojis[rng.Next(Emojis.Length)];
        return rng.NextDouble() < 0.5 ? emoji + " " + value : value + " " + emoji;
    }

    private static string ClampTitle(string title)
    {
        if (title.Length > MaxTitleLength)
        {
            title = title[..MaxTitleLength];
        }
        if (title.Length < MinTitleLength)
        {
            title = title.PadRight(MinTitleLength, '.');
        }
        return title;
    }

    private static string ClampDescription(string description)
    {
        if (description.Length > MaxDescriptionLength)
        {
            description = description[..MaxDescriptionLength];
        }
        return description;
    }
}
