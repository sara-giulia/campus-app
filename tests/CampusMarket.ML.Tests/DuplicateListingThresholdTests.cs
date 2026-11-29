extern alias api;

using api::CampusMarket.Api.Common.Search;
using api::CampusMarket.Api.Infrastructure.Persistence.Seed;
using api::CampusMarket.Api.Infrastructure.Search;
using CampusMarket.ML.Tests.Support;
using Microsoft.Extensions.Options;
using Xunit.Abstractions;

namespace CampusMarket.ML.Tests;

// The threshold of the duplicate warning (Ml:Duplicates:Threshold, 0.88) with the real model
// (EmbeddingGemma-300m, EmbedListing on both sides, like DuplicateListingFinder), on two catalogs:
// - ml/data/listings.csv (3 listings of every item type, not spam): the "reposts" are made here from
//   each listing, the way a seller posts the same item again (the title in capitals with two letters
//   swapped; one sentence of the description added or removed), with a fixed seed;
// - the 60 listings of the demo seed (DemoListings), none of which is a repost of another.
// Measured by this test (2026-11-29, 250 reposts, seed 7): 98.8% of the capitals+typo reposts and
// 86.8% of the edited descriptions reach 0.88 (the analysis of the task, on other random reposts:
// 95.2% and 81.6%). Over ALL the pairs of different items of listings.csv the closest is 0.869
// ("Manual admitere ASE Bucuresti" <> "Manual admitere Politehnica Bucuresti"), so the margin is only
// 0.011; the analysis saw 0.787 because it compared 400 random pairs. The closest pair of the seed is
// 0.760. The share bars (90%, 75%) are under both measurements; the two "no pair" tests have no slack:
// a lower threshold or a worse model fails them. The data is synthetic: the threshold must be checked
// again on real reposts after the launch.
public sealed class DuplicateListingThresholdTests(DuplicateListingThresholdTests.Catalogs catalogs, ITestOutputHelper output)
    : IClassFixture<DuplicateListingThresholdTests.Catalogs>
{
    private static readonly double Threshold = new DuplicateListingOptions().Threshold;

    [SearchModelFact]
    public void The_threshold_is_the_one_measured_for_the_warning()
    {
        Threshold.Should().Be(0.88);
    }

    [SearchModelFact]
    public void An_identical_repost_has_similarity_one()
    {
        var listing = catalogs.Dataset[0].Listing;

        var similarity = Dot(
            catalogs.Embedder.EmbedListing(listing.Title, listing.Description),
            catalogs.Embedder.EmbedListing(listing.Title, listing.Description));

        similarity.Should().BeApproximately(1, 1e-4);
    }

    [SearchModelFact]
    public void Reposts_with_the_title_in_capitals_and_a_typo_reach_the_threshold_in_at_least_90_percent()
    {
        var share = Share(catalogs.CapitalsAndTypo, "title in capitals + a typo");

        share.Should().BeGreaterThanOrEqualTo(0.90);
    }

    [SearchModelFact]
    public void Reposts_with_one_sentence_added_or_removed_reach_the_threshold_in_at_least_75_percent()
    {
        var share = Share(catalogs.EditedDescription, "one sentence added or removed");

        share.Should().BeGreaterThanOrEqualTo(0.75);
    }

    [SearchModelFact]
    public void No_two_different_items_of_the_dataset_reach_the_threshold()
    {
        var (best, a, b) = Closest(catalogs.Dataset.Count, catalogs.DatasetVectors,
            (i, j) => catalogs.Dataset[i].Label != catalogs.Dataset[j].Label);

        output.WriteLine($"listings.csv, different items: closest {best:F3} ({catalogs.Dataset[a].Listing.Title} <> {catalogs.Dataset[b].Listing.Title})");
        best.Should().BeLessThan(Threshold);
    }

    [SearchModelFact]
    public void No_two_listings_of_the_demo_seed_reach_the_threshold()
    {
        var (best, a, b) = Closest(catalogs.Demo.Count, catalogs.DemoVectors, (_, _) => true);

        output.WriteLine($"demo seed: closest {best:F3} ({catalogs.Demo[a].Title} <> {catalogs.Demo[b].Title})");
        best.Should().BeLessThan(Threshold);
    }

    private double Share(IReadOnlyList<double> similarities, string name)
    {
        var share = similarities.Count(s => s >= Threshold) / (double)similarities.Count;
        var sorted = similarities.Order().ToList();
        output.WriteLine($"{name}: {similarities.Count} reposts, {share:P1} >= {Threshold}, min {sorted[0]:F3}, p5 {sorted[(int)(0.05 * (sorted.Count - 1))]:F3}, median {sorted[sorted.Count / 2]:F3}");
        return share;
    }

    private static (double Best, int A, int B) Closest(int count, float[][] vectors, Func<int, int, bool> include)
    {
        var (best, a, b) = (double.MinValue, 0, 0);
        for (var i = 0; i < count; i++)
            for (var j = i + 1; j < count; j++)
            {
                if (!include(i, j))
                    continue;
                var similarity = Dot(vectors[i], vectors[j]);
                if (similarity > best)
                    (best, a, b) = (similarity, i, j);
            }
        return (best, a, b);
    }

    private static double Dot(float[] a, float[] b)
    {
        double sum = 0;
        for (var i = 0; i < a.Length; i++)
            sum += (double)a[i] * b[i];
        return sum;
    }

    // The model and every vector, made once for the class (~1500 texts, under a minute on 4 threads).
    public sealed class Catalogs : IDisposable
    {
        private const int Reposts = 250;
        private static readonly DateTimeOffset Now = new(2026, 11, 25, 12, 0, 0, TimeSpan.Zero);

        public Catalogs()
        {
            if (!GemmaTextEmbedder.FilesExist(SearchModelFactAttribute.ModelFolder))
                return;

            Embedder = new GemmaTextEmbedder(Options.Create(new SemanticSearchOptions
            {
                ModelPath = SearchModelFactAttribute.ModelFolder,
                Threads = 4
            }));

            Dataset = SearchEvaluation.DatasetCatalog(Now);
            DatasetVectors = Dataset.Select(c => Embedder.EmbedListing(c.Listing.Title, c.Listing.Description)).ToArray();

            var sellers = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToList();
            Demo = DemoListings.BuildListings(sellers, Now).Select(l => (l.Title, l.Description)).ToList();
            DemoVectors = Demo.Select(d => Embedder.EmbedListing(d.Title, d.Description)).ToArray();

            var random = new Random(7);
            var sample = Enumerable.Range(0, Dataset.Count).OrderBy(_ => random.Next()).Take(Reposts).ToList();
            CapitalsAndTypo = sample
                .Select(i => Dot(DatasetVectors[i], Embedder.EmbedListing(
                    Typo(Dataset[i].Listing.Title.ToUpperInvariant(), random), Dataset[i].Listing.Description)))
                .ToList();
            EditedDescription = sample
                .Select(i => Dot(DatasetVectors[i], Embedder.EmbedListing(
                    Dataset[i].Listing.Title, EditDescription(Dataset[i].Listing.Description, random))))
                .ToList();
        }

        public GemmaTextEmbedder Embedder { get; } = null!;
        public IReadOnlyList<CatalogItem> Dataset { get; } = [];
        public float[][] DatasetVectors { get; } = [];
        public IReadOnlyList<(string Title, string? Description)> Demo { get; } = [];
        public float[][] DemoVectors { get; } = [];
        public IReadOnlyList<double> CapitalsAndTypo { get; } = [];
        public IReadOnlyList<double> EditedDescription { get; } = [];

        public void Dispose() => Embedder?.Dispose();

        // Two neighbouring letters swapped, never the first or the last one.
        private static string Typo(string text, Random random)
        {
            if (text.Length < 4)
                return text;
            var i = random.Next(1, text.Length - 2);
            var chars = text.ToCharArray();
            (chars[i], chars[i + 1]) = (chars[i + 1], chars[i]);
            return new string(chars);
        }

        // Half of the time the last sentence is removed (when there are two or more), otherwise one is added.
        private static string EditDescription(string? description, Random random)
        {
            var text = description ?? string.Empty;
            var sentences = text.Split(". ", StringSplitOptions.RemoveEmptyEntries).ToList();
            if (sentences.Count > 1 && random.Next(2) == 0)
                return string.Join(". ", sentences.Take(sentences.Count - 1)) + ".";
            return (text + " Pret negociabil.").Trim();
        }
    }
}
