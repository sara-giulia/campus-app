using System.Globalization;
using System.Text;
using CampusMarket.Api.Infrastructure.ML;
using CampusMarket.ML.Pipelines;
using CampusMarket.ML.Training.Evaluation;
using Microsoft.ML;

namespace CampusMarket.ML.Training;

public sealed partial class PriceTrainer
{
    private static List<TrainingRow> NonSpamRows(MLContext mlContext, IDataView data) =>
        mlContext.Data.CreateEnumerable<ListingRow>(data, reuseRowObject: false)
            .Where(r => !r.IsSpam)
            .Select(r =>
            {
                var features = PriceTextFeatures.Extract(r.Title, r.Description);
                return new TrainingRow
                {
                    Title = r.Title,
                    Description = r.Description,
                    Category = r.Category,
                    Condition = r.Condition,
                    Price = r.Price,
                    TemplateId = r.TemplateId,
                    Brand = features.Brand,
                    StorageGb = features.StorageGb,
                    CpuTier = features.CpuTier,
                    IsNewOrSealed = features.IsNewOrSealed,
                };
            })
            .ToList();

    private static IDataView BuildView(MLContext mlContext, IReadOnlyList<TrainingRow> rows, PriceTarget target)
    {
        var withLabel = rows.Select(r => new TrainingRow
        {
            Title = r.Title,
            Description = r.Description,
            Category = r.Category,
            Condition = r.Condition,
            Price = r.Price,
            TemplateId = r.TemplateId,
            Brand = r.Brand,
            StorageGb = r.StorageGb,
            CpuTier = r.CpuTier,
            IsNewOrSealed = r.IsNewOrSealed,
            Label = target == PriceTarget.Log ? MathF.Log(r.Price + 1f) : r.Price,
        }).ToList();
        return mlContext.Data.LoadFromEnumerable(withLabel);
    }

    private sealed class TrainingRow
    {
        public string Title { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public string Category { get; set; } = string.Empty;

        public string Condition { get; set; } = string.Empty;

        public float Price { get; set; }

        public float Label { get; set; }

        public string TemplateId { get; set; } = string.Empty;

        public string Brand { get; set; } = PriceTextFeatures.NoBrand;

        public float StorageGb { get; set; }

        public float CpuTier { get; set; }

        public float IsNewOrSealed { get; set; }
    }

    private sealed class ScoredRow
    {
        public string Category { get; set; } = string.Empty;

        public float Price { get; set; }

        public float Score { get; set; }
    }
}
