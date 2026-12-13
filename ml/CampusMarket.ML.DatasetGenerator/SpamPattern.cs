namespace CampusMarket.ML.DatasetGenerator;

// One spam pattern: its own titles (for loud rows) and description texts. Every row of a pattern,
// loud or disguised, gets TemplateId = Id, so the group-aware split keeps the whole pattern (its
// titles and its texts) in one part: a spam text in test is never also in train.
public sealed record SpamPattern(string Id, string Style, string[] Titles, string[] Descriptions, SpamPrice Price);
