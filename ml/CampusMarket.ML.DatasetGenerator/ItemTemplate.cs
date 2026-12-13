namespace CampusMarket.ML.DatasetGenerator;

public sealed record ItemTemplate(
    string Id,
    Category Category,
    string[] Titles,
    string[] DescriptionLines,
    int BasePriceMin,
    int BasePriceMax);
