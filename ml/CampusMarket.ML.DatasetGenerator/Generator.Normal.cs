namespace CampusMarket.ML.DatasetGenerator;

public sealed partial class Generator
{
    private static readonly string[] SpamyWordsForNormal =
    {
        "urgent", "promotie", "pret final", "rapid", "nu ratati", "oferta",
    };

    private Row GenerateNormal()
    {
        var item = _items[_rng.Next(_items.Length)];
        var title = PickTitle(item);
        var condition = PickCondition();
        var description = BuildDescription(item.DescriptionLines);
        var price = ComputePrice(item.BasePriceMin, item.BasePriceMax, condition);

        if (_rng.NextDouble() < NormalWithSpamyWordRate)
        {
            description = SprinkleSpamyWord(description);
        }

        var label = item.Category;
        if (_rng.NextDouble() < WrongCategoryRate)
        {
            label = PickDifferentCategory(item.Category);
        }

        title = DecorateTitle(title);
        description = DecorateDescription(description, _rng);

        return new Row(
            Title: ClampTitle(title),
            Description: ClampDescription(description),
            Category: label,
            Condition: condition,
            Price: price,
            IsSpam: false,
            TemplateId: item.Id);
    }

    private Category PickDifferentCategory(Category exclude)
    {
        while (true)
        {
            var pick = _allCategories[_rng.Next(_allCategories.Length)];
            if (pick != exclude)
            {
                return pick;
            }
        }
    }

    private string BuildDescription(string[] source)
    {
        var roll = _rng.NextDouble();
        if (roll < EmptyDescriptionRate)
        {
            return string.Empty;
        }

        int sentences;
        if (roll < EmptyDescriptionRate + LongDescriptionRate)
        {
            sentences = 4 + _rng.Next(3);
        }
        else
        {
            sentences = 1 + _rng.Next(3);
        }

        sentences = Math.Min(sentences, source.Length);
        var picked = new HashSet<int>();
        var parts = new List<string>(sentences);
        while (parts.Count < sentences)
        {
            var index = _rng.Next(source.Length);
            if (picked.Add(index))
            {
                parts.Add(source[index]);
            }
        }
        return string.Join(" ", parts);
    }

    private string SprinkleSpamyWord(string description)
    {
        var word = SpamyWordsForNormal[_rng.Next(SpamyWordsForNormal.Length)];
        return string.IsNullOrEmpty(description) ? word : description + " " + word + ".";
    }
}
