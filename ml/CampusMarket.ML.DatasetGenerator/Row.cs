namespace CampusMarket.ML.DatasetGenerator;

public sealed record Row(
    string Title,
    string Description,
    Category Category,
    Condition Condition,
    int Price,
    bool IsSpam,
    string TemplateId);
