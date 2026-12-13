namespace CampusMarket.ML.DatasetGenerator;

// Dataset v2. Reads the full item catalog from JSON (see Catalog.LoadAll) and layers on top of it
// the kinds of noise a scraped student marketplace would actually contain: stripped diacritics,
// typos, abbreviations, casing changes, emojis, missing or very long descriptions, spam that does
// not shout, label-noise where the seller picked the wrong category, and prices that drift. The
// rng is always the seeded Random from Program.cs so two runs produce identical rows.
public sealed partial class Generator
{
    public const int TotalRows = 5000;
    public const int MaxTitleLength = 100;
    public const int MinTitleLength = 3;
    public const int MaxDescriptionLength = 1000;
    public const double SpamRate = 0.10;
    public const double DisguisedSpamShare = 1.0 / 3.0;
    public const double WrongCategoryRate = 0.03;
    public const double EmptyDescriptionRate = 0.12;
    public const double LongDescriptionRate = 0.08;
    public const double StripDiacriticsRate = 0.55;
    public const double RandomCapsRate = 0.10;
    public const double AllCapsRate = 0.04;
    public const double EmojiRate = 0.12;
    public const double TypoRate = 0.18;
    public const double AbbreviationRate = 0.35;
    public const double NormalWithSpamyWordRate = 0.06;
    public const double NewPatternShare = 0.5;

    private readonly Random _rng;
    private readonly Random _spamRng;
    private readonly ItemTemplate[] _items;
    private readonly Dictionary<Category, ItemTemplate[]> _byCategory;
    private readonly Category[] _allCategories;

    // rng drives every row; spamRng only decides the pattern and the text of spam rows, so adding
    // spam patterns does not move the main stream that the non-spam rows are drawn from.
    public Generator(Random rng, Random spamRng, IReadOnlyList<ItemTemplate> items)
    {
        _rng = rng;
        _spamRng = spamRng;
        _items = items.ToArray();
        _byCategory = _items
            .GroupBy(i => i.Category)
            .ToDictionary(g => g.Key, g => g.ToArray());
        _allCategories = _byCategory.Keys.OrderBy(c => (int)c).ToArray();
    }

    public IReadOnlyDictionary<Category, int> ItemTypeCountPerCategory() =>
        _byCategory.ToDictionary(kv => kv.Key, kv => kv.Value.Length);

    public IEnumerable<Row> Generate()
    {
        var spamCount = (int)Math.Round(TotalRows * SpamRate);
        var normalCount = TotalRows - spamCount;

        var kinds = new List<int>(TotalRows);
        kinds.AddRange(Enumerable.Repeat(0, normalCount));
        kinds.AddRange(Enumerable.Repeat(1, spamCount));
        Shuffle(kinds, _rng);

        foreach (var kind in kinds)
        {
            yield return kind == 0 ? GenerateNormal() : GenerateSpam();
        }
    }

    private string PickTitle(ItemTemplate item) =>
        item.Titles[_rng.Next(item.Titles.Length)];

    private Condition PickCondition()
    {
        var roll = _rng.NextDouble();
        return roll switch
        {
            < 0.25 => Condition.New,
            < 0.75 => Condition.Good,
            _ => Condition.Worn,
        };
    }

    private int ComputePrice(int basePriceMin, int basePriceMax, Condition condition)
    {
        var baseValue = basePriceMin + _rng.NextDouble() * (basePriceMax - basePriceMin);
        var multiplier = condition switch
        {
            Condition.New => 1.0,
            Condition.Good => 0.7,
            Condition.Worn => 0.45,
            _ => 1.0,
        };
        var noise = 0.80 + _rng.NextDouble() * 0.40;
        var price = (int)Math.Round(baseValue * multiplier * noise, MidpointRounding.AwayFromZero);
        return Math.Max(1, price);
    }

    private static void Shuffle<T>(List<T> list, Random rng)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
