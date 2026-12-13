namespace CampusMarket.ML.DatasetGenerator;

public sealed partial class Generator
{
    // The main stream (_rng) makes exactly the draws of the original generator, in the same order,
    // so every non-spam row is unchanged. Which pattern the row finally uses, and the text of the
    // new patterns, come from _spamRng, which only spam rows touch. Every spam row, loud or
    // disguised, gets its pattern as TemplateId, so a pattern's texts stay in one part of the split.
    private Row GenerateSpam()
    {
        var disguised = _rng.NextDouble() < DisguisedSpamShare;

        if (disguised)
        {
            var item = _items[_rng.Next(_items.Length)];
            var title = PickTitle(item);
            var condition = PickCondition();
            var (description, legacyIndex) = Spam.PickDescriptionWithIndex(_rng);
            var price = ComputePrice(item.BasePriceMin, item.BasePriceMax, condition);

            title = DecorateTitle(title);
            description = DecorateDescription(description, _rng, allowAbbrev: false);

            var pattern = PickPattern(legacyIndex);
            if (IsNewPattern(pattern))
            {
                price = SpamPriceFor(pattern, price, disguised: true);
                var template = pattern.Descriptions[_spamRng.Next(pattern.Descriptions.Length)];
                description = DecorateDescription(Spam.Fill(template, _spamRng, price), _spamRng, allowAbbrev: false);
            }

            return new Row(
                Title: ClampTitle(title),
                Description: ClampDescription(description),
                Category: item.Category,
                Condition: condition,
                Price: price,
                IsSpam: true,
                TemplateId: pattern.Id);
        }
        else
        {
            // Drawn only to keep the main stream aligned; the title now belongs to the pattern.
            _ = Spam.PickTitle(_rng);
            var condition = PickCondition();
            var (description, legacyIndex) = Spam.PickDescriptionWithIndex(_rng);

            int price;
            var trick = _rng.Next(3);
            if (trick == 0)
            {
                price = 1;
            }
            else if (trick == 1)
            {
                price = _rng.Next(50000, 100000);
            }
            else
            {
                price = _rng.Next(5, 50);
            }

            var pattern = PickPattern(legacyIndex);
            var title = pattern.Titles[_spamRng.Next(pattern.Titles.Length)];
            if (IsNewPattern(pattern))
            {
                price = SpamPriceFor(pattern, price, disguised: false);
                var template = pattern.Descriptions[_spamRng.Next(pattern.Descriptions.Length)];
                description = Spam.Fill(template, _spamRng, price);
            }

            return new Row(
                Title: ClampTitle(title),
                Description: ClampDescription(description),
                Category: Category.Other,
                Condition: condition,
                Price: price,
                IsSpam: true,
                TemplateId: pattern.Id);
        }
    }

    // About half of the spam keeps its original pattern (spam-00 ... spam-11, the text already
    // drawn on the main stream); the rest gets one of the new patterns. Always two draws.
    private SpamPattern PickPattern(int legacyIndex)
    {
        var useNew = _spamRng.NextDouble() < NewPatternShare;
        var newIndex = _spamRng.Next(Spam.New.Count);
        return useNew ? Spam.New[newIndex] : Spam.Patterns[legacyIndex];
    }

    private static bool IsNewPattern(SpamPattern pattern) => Spam.New.Contains(pattern);

    // Absurd keeps the price already drawn (loud: 1 leu, 5-49 or 50000-99999; disguised: the
    // item's price). TooCheap is 10-25% of the item's price, or 49-399 lei for a loud row.
    // Plausible keeps the item's price, or 20-299 lei for a loud row.
    private int SpamPriceFor(SpamPattern pattern, int drawnPrice, bool disguised)
    {
        return pattern.Price switch
        {
            SpamPrice.TooCheap when disguised =>
                Math.Max(1, (int)Math.Round(drawnPrice * (0.10 + _spamRng.NextDouble() * 0.15), MidpointRounding.AwayFromZero)),
            SpamPrice.TooCheap => _spamRng.Next(49, 400),
            SpamPrice.Plausible when !disguised => _spamRng.Next(20, 300),
            _ => drawnPrice,
        };
    }
}
