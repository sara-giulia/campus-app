namespace CampusMarket.ML.DatasetGenerator;

// One kind of chat message: its TemplateId (the split keeps every row of a template in one part, so test
// has kinds of messages the model never saw), whether it is spam, and a few phrasings with {slots}.
public sealed record MessageTemplate(string Id, bool IsSpam, string[] Phrasings);
