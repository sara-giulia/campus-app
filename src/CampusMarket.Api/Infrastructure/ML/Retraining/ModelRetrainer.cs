using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Domain.TrainingExamples;
using CampusMarket.ML.Pipelines;
using Microsoft.ML;

namespace CampusMarket.Api.Infrastructure.ML.Retraining;

// One feedback example as the retraining uses it (a copy of the TrainingExample, no tracking).
public sealed record FeedbackExample(Guid ListingId, MlModel Model, string Title, string? Description, decimal? Price, string Label);

// A model trained by the run, ready to be saved as a version: the .zip, its threshold chosen on validation, and
// what it was trained on.
public sealed record CandidateModel(
    MlModel Model,
    ITransformer Transformer,
    byte[] Content,
    string Algorithm,
    ModelSettings Settings,
    int TrainRowCount,
    int FeedbackRowCount,
    string DatasetSha256);

// The ML part of a retraining, with no database: loads listings.csv and external.csv, adds the feedback to the
// train part only, trains the Category and Spam candidates with the pipelines of CampusMarket.ML.Pipelines, and
// measures a model (the candidate or the active one) on the same sets.
//  - listings.csv is split exactly as the training program does (DatasetSplit, unchanged): the feedback never goes
//    through DatasetSplit, so the validation and test parts are the same rows as for the shipped models.
//  - The feedback of a model is split by a stable hash of the listing id: FeedbackHoldoutPercent % is only measured
//    (F), the rest is added to the train part FeedbackWeight times. A row without a price gets the median price of
//    the non-spam rows of listings.csv (only here, never in the database).
//  - Each model is trained on its own MLContext (seed 2026, one thread) so the API's contexts are never touched.
// Not thread safe: one instance per run, used by one thread at a time.
public sealed class ModelRetrainer
{
    public const string FeedbackTemplatePrefix = "feedback-";

    // The least a set must have before a model is fitted on it or its threshold is chosen on it. With a single
    // category the multiclass SDCA trainer never returns (and ML.NET cannot cancel it); a set without spam or without
    // good listings has no AUC and no F1 to compare.
    public const int MinCategories = 2;
    public const int MinRowsPerClass = 1;

    private readonly byte[] _listingsCsvBytes;
    private readonly string _listingsCsvPath;
    private readonly List<ListingRow> _external;
    private readonly List<ListingRow> _train;
    private readonly IReadOnlyList<FeedbackExample> _feedback;
    private readonly int _feedbackWeight;
    private readonly int _holdoutPercent;
    private readonly CancellationToken _ct;

    // One context to read the sets for the measurements; the trainings each use their own.
    private readonly MLContext _measure = new(seed: DatasetSplit.Seed);

    private ModelRetrainer(
        string listingsCsvPath, string externalCsvPath, IReadOnlyList<FeedbackExample> feedback,
        int feedbackWeight, int holdoutPercent, CancellationToken ct)
    {
        _listingsCsvPath = listingsCsvPath;
        _listingsCsvBytes = File.ReadAllBytes(listingsCsvPath);
        _feedback = feedback;
        _feedbackWeight = feedbackWeight;
        _holdoutPercent = holdoutPercent;
        _ct = ct;
        _external = _measure.Data.CreateEnumerable<ListingRow>(Load(_measure, externalCsvPath), reuseRowObject: false).ToList();

        var all = _measure.Data.CreateEnumerable<ListingRow>(Load(_measure, listingsCsvPath), reuseRowObject: false).ToList();
        var nonSpamPrices = all.Where(r => !r.IsSpam).Select(r => r.Price).Order().ToList();
        MedianNonSpamPrice = nonSpamPrices.Count == 0 ? 0 : Median(nonSpamPrices);

        var split = Split(_measure);
        _train = split.Train;
        Validation = split.Validation;
        Test = split.Test;
    }

    public float MedianNonSpamPrice { get; }

    // The validation and test parts of listings.csv (all rows, spam included).
    public IReadOnlyList<ListingRow> Validation { get; }

    public IReadOnlyList<ListingRow> Test { get; }

    public IReadOnlyList<ListingRow> External => _external;

    public static ModelRetrainer Load(
        string dataPath, IReadOnlyList<FeedbackExample> feedback, int feedbackWeight, int holdoutPercent, CancellationToken ct)
    {
        var listings = Path.Combine(dataPath, "listings.csv");
        var external = Path.Combine(dataPath, "external.csv");
        if (!File.Exists(listings) || !File.Exists(external))
            throw new FileNotFoundException($"The training data (listings.csv and external.csv) was not found in '{dataPath}'.");
        if (feedbackWeight < 1)
            throw new ArgumentOutOfRangeException(nameof(feedbackWeight), feedbackWeight, "The feedback weight must be at least 1.");

        return new ModelRetrainer(listings, external, feedback, feedbackWeight, holdoutPercent, ct);
    }

    /// <summary>True for the examples kept out of training (stable: it only depends on the listing id).</summary>
    public static bool IsHoldout(Guid listingId, int holdoutPercent)
    {
        var hash = SHA256.HashData(listingId.ToByteArray());
        return BitConverter.ToUInt32(hash, 0) % 100 < (uint)Math.Clamp(holdoutPercent, 0, 100);
    }

    public static FeedbackExample From(TrainingExample example) => new(
        example.ListingId, RetrainingEligibility.ModelOf(example.Kind), example.Title, example.Description,
        example.Price, example.Label);

    public IReadOnlyList<FeedbackExample> TrainFeedback(MlModel model) =>
        _feedback.Where(f => f.Model == model && !IsHoldout(f.ListingId, _holdoutPercent)).OrderBy(f => f.ListingId).ToList();

    public IReadOnlyList<FeedbackExample> HoldoutFeedback(MlModel model) =>
        _feedback.Where(f => f.Model == model && IsHoldout(f.ListingId, _holdoutPercent)).OrderBy(f => f.ListingId).ToList();

    /// <summary>
    /// Why <paramref name="model"/> cannot be trained on this data, one line per missing part; empty when it can.
    /// The train part is the train part of listings.csv plus the model's feedback (as it is fitted); the validation
    /// part is where its threshold is chosen and where the gate measures it.
    /// </summary>
    public IReadOnlyList<string> DataProblemsOf(MlModel model)
    {
        var train = _train.Concat(TrainFeedback(model).Select(ToRow)).ToList();
        var problems = new List<string>();
        if (model == MlModel.Category)
        {
            var categories = train.Where(r => !r.IsSpam).Select(r => r.Category).Distinct(StringComparer.Ordinal).Count();
            Require(problems, categories, MinCategories,
                $"Category: {categories} categories in the training data, at least {MinCategories} needed.");
            var validation = Validation.Count(r => !r.IsSpam);
            Require(problems, validation, MinRowsPerClass,
                $"Category: {validation} listings that are not spam in the validation data, at least {MinRowsPerClass} needed.");
            return problems;
        }

        foreach (var (set, rows) in new[] { ("training", (IReadOnlyList<ListingRow>)train), ("validation", Validation) })
        {
            foreach (var isSpam in new[] { true, false })
            {
                var n = rows.Count(r => r.IsSpam == isSpam);
                var label = isSpam ? TrainingExample.SpamLabel : TrainingExample.NotSpamLabel;
                Require(problems, n, MinRowsPerClass,
                    $"Spam: {n} '{label}' rows in the {set} data, at least {MinRowsPerClass} needed.");
            }
        }

        return problems;
    }

    private static void Require(List<string> problems, int count, int minimum, FormattableString problem)
    {
        if (count < minimum)
            problems.Add(problem.ToString(CultureInfo.InvariantCulture));
    }

    // ---- training -----------------------------------------------------------------------------------------------

    public CandidateModel TrainCategory()
    {
        var mlContext = NewTrainingContext();
        var (data, train) = TrainWithFeedback(mlContext, MlModel.Category);

        // The same order of calls as the training program: the filter, then the label map and the pipeline.
        var trainNonSpam = CategoryPipeline.WithoutSpam(mlContext, train);
        var fitted = CategoryPipeline.Fit(mlContext, trainNonSpam);
        _ct.ThrowIfCancellationRequested();

        var selection = new MLContext(seed: DatasetSplit.Seed);
        var (_, minConfidence) = CategoryPipeline.ChooseMinConfidence(selection, fitted.Model, View(selection, Validation));

        var feedback = TrainFeedback(MlModel.Category);
        var trainRows = mlContext.Data.CreateEnumerable<ListingRow>(trainNonSpam, reuseRowObject: false).Count();
        return new CandidateModel(
            MlModel.Category, fitted.Model, Save(mlContext, fitted.Model, data.Schema), CategoryPipeline.Algorithm,
            new ModelSettings(MinConfidence: minConfidence), trainRows, feedback.Count, DatasetSha256(feedback));
    }

    public CandidateModel TrainSpam()
    {
        var mlContext = NewTrainingContext();
        var (data, train) = TrainWithFeedback(mlContext, MlModel.Spam);

        var model = SpamPipeline.Fit(mlContext, train);
        _ct.ThrowIfCancellationRequested();

        var selection = new MLContext(seed: DatasetSplit.Seed);
        var (_, threshold) = SpamPipeline.ChooseThreshold(selection, model, View(selection, Validation));

        var feedback = TrainFeedback(MlModel.Spam);
        var trainRows = mlContext.Data.CreateEnumerable<ListingRow>(train, reuseRowObject: false).Count();
        return new CandidateModel(
            MlModel.Spam, model, Save(mlContext, model, data.Schema), SpamPipeline.Algorithm,
            new ModelSettings(Threshold: threshold), trainRows, feedback.Count, DatasetSha256(feedback));
    }

    // ---- measuring ----------------------------------------------------------------------------------------------

    /// <summary>Loads a saved model (the active version's .zip) on the measuring context.</summary>
    public ITransformer LoadModel(byte[] content)
    {
        using var stream = new MemoryStream(content, writable: false);
        return _measure.Model.Load(stream, out _);
    }

    public CategoryEvaluation EvaluateCategory(ITransformer model, double minConfidence)
    {
        CategorySetMetrics On(IEnumerable<ListingRow> rows) =>
            RetrainingMetrics.Category(CategoryPredictions(model, rows.Where(r => !r.IsSpam).ToList()), minConfidence);

        var holdout = HoldoutFeedback(MlModel.Category).Select(ToRow).ToList();
        return new CategoryEvaluation(minConfidence, On(Validation), On(External), On(holdout), On(Test));
    }

    public SpamEvaluation EvaluateSpam(ITransformer model, double threshold)
    {
        SpamSetMetrics On(IEnumerable<ListingRow> rows) =>
            RetrainingMetrics.Spam(SpamPredictions(model, rows.ToList()), threshold);

        var holdout = HoldoutFeedback(MlModel.Spam).Select(ToRow).ToList();
        return new SpamEvaluation(threshold, On(Validation), On(External), On(holdout), On(Test));
    }

    // ---- helpers ------------------------------------------------------------------------------------------------

    private MLContext NewTrainingContext()
    {
        _ct.ThrowIfCancellationRequested();
        // ML.NET 5 cannot cancel a Fit in progress: a stop of the host is noticed between the steps.
        return new MLContext(seed: DatasetSplit.Seed);
    }

    // listings.csv split as always, then the train part plus the feedback of the model, FeedbackWeight times.
    private (IDataView Data, IDataView Train) TrainWithFeedback(MLContext mlContext, MlModel model)
    {
        var data = Load(mlContext, _listingsCsvPath);
        var (train, _, _) = DatasetSplit.Split(mlContext, data);

        var rows = mlContext.Data.CreateEnumerable<ListingRow>(train, reuseRowObject: false).ToList();
        var feedback = TrainFeedback(model).Select(ToRow).ToList();
        for (var i = 0; i < _feedbackWeight; i++)
            rows.AddRange(feedback);

        return (data, mlContext.Data.LoadFromEnumerable(rows));
    }

    private (List<ListingRow> Train, List<ListingRow> Validation, List<ListingRow> Test) Split(MLContext mlContext)
    {
        var (train, validation, test) = DatasetSplit.Split(mlContext, Load(mlContext, _listingsCsvPath));
        return (
            mlContext.Data.CreateEnumerable<ListingRow>(train, reuseRowObject: false).ToList(),
            mlContext.Data.CreateEnumerable<ListingRow>(validation, reuseRowObject: false).ToList(),
            mlContext.Data.CreateEnumerable<ListingRow>(test, reuseRowObject: false).ToList());
    }

    // A category example is a non-spam listing labelled with the seller's category; a spam example is labelled by the
    // Admin's decision ("spam" / "not spam") and has no category the spam model would use.
    private ListingRow ToRow(FeedbackExample f) => new()
    {
        Title = f.Title,
        Description = f.Description ?? string.Empty,
        Category = f.Model == MlModel.Category ? f.Label : string.Empty,
        Condition = string.Empty,
        Price = f.Price is { } price ? (float)price : MedianNonSpamPrice,
        IsSpam = f.Model == MlModel.Spam && string.Equals(f.Label, TrainingExample.SpamLabel, StringComparison.Ordinal),
        TemplateId = FeedbackTemplatePrefix + f.ListingId.ToString("N")
    };

    private List<ClassificationReport.MulticlassPrediction> CategoryPredictions(ITransformer model, List<ListingRow> rows)
    {
        if (rows.Count == 0)
            return [];
        var scored = _measure.Data.CreateEnumerable<CategoryScored>(model.Transform(_measure.Data.LoadFromEnumerable(rows)), reuseRowObject: false).ToList();
        return rows.Zip(scored, (row, s) => new ClassificationReport.MulticlassPrediction(row.Category, s.PredictedLabel, s.Score.Length == 0 ? 0 : s.Score.Max()))
            .ToList();
    }

    private List<ClassificationReport.BinaryPrediction> SpamPredictions(ITransformer model, List<ListingRow> rows)
    {
        if (rows.Count == 0)
            return [];
        var scored = _measure.Data.CreateEnumerable<SpamScored>(model.Transform(_measure.Data.LoadFromEnumerable(rows)), reuseRowObject: false).ToList();
        return rows.Zip(scored, (row, s) => new ClassificationReport.BinaryPrediction(row.IsSpam, s.Probability)).ToList();
    }

    private static IDataView View(MLContext mlContext, IEnumerable<ListingRow> rows) => mlContext.Data.LoadFromEnumerable(rows);

    private static IDataView Load(MLContext mlContext, string path) =>
        mlContext.Data.LoadFromTextFile<ListingRow>(path, hasHeader: true, separatorChar: ',', allowQuoting: true);

    private static byte[] Save(MLContext mlContext, ITransformer model, DataViewSchema inputSchema)
    {
        using var stream = new MemoryStream();
        mlContext.Model.Save(model, inputSchema, stream);
        return stream.ToArray();
    }

    // listings.csv and the feedback the model was trained on (with the weight), so two versions trained on the same
    // data have the same hash.
    private string DatasetSha256(IReadOnlyList<FeedbackExample> feedback)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(_listingsCsvBytes);
        hash.AppendData(Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"\nweight={_feedbackWeight}\n")));
        foreach (var f in feedback)
        {
            var line = string.Create(CultureInfo.InvariantCulture,
                $"{f.ListingId:N}\t{f.Model}\t{f.Label}\t{f.Price}\t{f.Title}\t{f.Description}\n");
            hash.AppendData(Encoding.UTF8.GetBytes(line));
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private static float Median(List<float> sorted) =>
        sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2f;

    private sealed class CategoryScored
    {
        public string PredictedLabel { get; set; } = string.Empty;
        public float[] Score { get; set; } = [];
    }

    private sealed class SpamScored
    {
        public float Probability { get; set; }
    }
}
