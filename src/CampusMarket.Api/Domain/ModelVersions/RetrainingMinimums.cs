namespace CampusMarket.Api.Domain.ModelVersions;

// How much feedback a retraining needs before it is worth running (Ml:Retraining). New examples are the ones
// added or relabelled after the data of the last retrained version of the model was read.
public sealed record RetrainingMinimums(int MinNewExamples, int MinSpamPerLabel, int MinCategoryExamples);
