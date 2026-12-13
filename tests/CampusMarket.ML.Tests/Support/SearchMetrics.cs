namespace CampusMarket.ML.Tests.Support;

public sealed record SearchMetrics(double HitAt3, double MrrAt10, double PrecisionAt10, double RecallAt10, double ResultsForAbsent)
{
    public override string ToString() =>
        $"Hit@3 {HitAt3:F2} | MRR@10 {MrrAt10:F2} | P@10 {PrecisionAt10:F2} | R@10 {RecallAt10:F2} | results when nothing matches {ResultsForAbsent:F1}";
}
