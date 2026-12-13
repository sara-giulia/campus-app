namespace CampusMarket.ML.Tests.Support;

public sealed record LabelledQuery(string Query, IReadOnlyList<string> Relevant);
