using CampusMarket.ML.Pipelines;
using Microsoft.ML;

namespace CampusMarket.ML.Training;

// The split of the messages, by template: the normal templates and the spam templates are each sorted,
// shuffled with Random(Seed), the first 15% go to test and the rest are dealt into 5 folds. So test and
// every fold only hold kinds of messages (and spam patterns) the model did not see while training, and
// every part gets some of both. The folds choose the thresholds (cross-validation); test is used once.
public sealed class MessageSplit
{
    public const int FoldCount = 5;
    public const double TestFraction = 0.15;
    public const string Description = "85/15 grouped by TemplateId, thresholds by 5-fold grouped cross-validation on the 85%";

    private const int TestPart = -1;
    private readonly Dictionary<string, int> _partOf;

    private MessageSplit(Dictionary<string, int> partOf) => _partOf = partOf;

    public static MessageSplit Of(IEnumerable<MessageRow> rows)
    {
        var list = rows.ToList();
        var partOf = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var isSpam in new[] { false, true })
        {
            var ids = list.Where(r => r.IsSpam == isSpam).Select(r => r.TemplateId).Distinct()
                .OrderBy(id => id, StringComparer.Ordinal).ToList();
            var rng = new Random(DatasetSplit.Seed); // NOSONAR: deterministic split, not security
            for (var i = ids.Count - 1; i > 0; i--)
            {
                var j = rng.Next(i + 1);
                (ids[i], ids[j]) = (ids[j], ids[i]);
            }

            var testCount = (int)Math.Round(ids.Count * TestFraction, MidpointRounding.AwayFromZero);
            for (var i = 0; i < ids.Count; i++)
                partOf[ids[i]] = i < testCount ? TestPart : (i - testCount) % FoldCount;
        }

        return new MessageSplit(partOf);
    }

    public bool IsTest(MessageRow row) => _partOf[row.TemplateId] == TestPart;

    public int FoldOf(MessageRow row) => _partOf[row.TemplateId];

    public IDataView Test(MLContext mlContext, IDataView data) =>
        mlContext.Data.FilterByCustomPredicate<MessageRow>(data, row => !IsTest(row));

    public IDataView Training(MLContext mlContext, IDataView data) =>
        mlContext.Data.FilterByCustomPredicate<MessageRow>(data, IsTest);

    // The training rows without one fold, and that fold.
    public (IDataView Train, IDataView Held) Fold(MLContext mlContext, IDataView data, int fold) => (
        mlContext.Data.FilterByCustomPredicate<MessageRow>(data, row => IsTest(row) || FoldOf(row) == fold),
        mlContext.Data.FilterByCustomPredicate<MessageRow>(data, row => IsTest(row) || FoldOf(row) != fold));
}
