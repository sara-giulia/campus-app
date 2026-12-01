using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.UnitTests.Domain.ModelVersions;

public class QualityGateTests
{
    // The active version: every candidate below starts from these values and changes one metric with `with`.
    private static readonly CategoryGateMetrics CurrentCategory = new(0.85, 0.80, 0.92, 0.70);
    private static readonly SpamGateMetrics CurrentSpam = new(0.98, 0.90, 2, 3, 0.85);

    private static QualityGate DefaultGate() => new(new QualityGateTolerances());

    [Fact]
    public void Given_DefaultTolerances_When_Creating_Then_EveryToleranceHasItsDefault()
    {
        var tolerances = new QualityGateTolerances();

        tolerances.CategoryValidationMicroAccuracyDrop.Should().Be(0.005);
        tolerances.CategoryValidationMacroF1Drop.Should().Be(0.01);
        tolerances.CategoryMinAccuracyAtMinConfidence.Should().Be(0.90);
        tolerances.CategoryExternalMicroAccuracyDrop.Should().Be(0.01);
        tolerances.CategoryMinValidationMicroAccuracy.Should().Be(0.80);
        tolerances.SpamValidationAucDrop.Should().Be(0.005);
        tolerances.SpamMinValidationAuc.Should().Be(0.95);
        tolerances.SpamValidationF1Drop.Should().Be(0.01);
        tolerances.SpamMinValidationF1.Should().Be(0.84);
        tolerances.SpamExternalExtraFalsePositives.Should().Be(0);
        tolerances.SpamExternalExtraFalseNegatives.Should().Be(1);
        tolerances.SpamExternalF1Drop.Should().Be(0.02);
    }

    [Fact]
    public void Given_Tolerances_When_CreatingGate_Then_GateKeepsTheSameInstance()
    {
        var tolerances = new QualityGateTolerances();

        var gate = new QualityGate(tolerances);

        gate.Tolerances.Should().BeSameAs(tolerances);
    }

    // ---------- Category ----------

    [Fact]
    public void Given_CategoryCandidateEqualToActive_When_Evaluating_Then_HasNoReasons()
    {
        var gate = DefaultGate();

        var reasons = gate.EvaluateCategory(CurrentCategory, CurrentCategory);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_CategoryCandidateBetterThanActive_When_Evaluating_Then_HasNoReasons()
    {
        var gate = DefaultGate();
        var candidate = new CategoryGateMetrics(0.95, 0.90, 0.99, 0.80);

        var reasons = gate.EvaluateCategory(CurrentCategory, candidate);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_ValidationMicroAccuracyExactlyAtDropLimit_When_EvaluatingCategory_Then_HasNoReasons()
    {
        var gate = DefaultGate();
        var candidate = CurrentCategory with { ValidationMicroAccuracy = 0.845 };

        var reasons = gate.EvaluateCategory(CurrentCategory, candidate);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_ValidationMicroAccuracyBelowDropLimit_When_EvaluatingCategory_Then_ReturnsActiveVersionReason()
    {
        var gate = DefaultGate();
        var candidate = CurrentCategory with { ValidationMicroAccuracy = 0.844 };

        var reasons = gate.EvaluateCategory(CurrentCategory, candidate);

        reasons.Should().Equal("V.microAccuracy 0.844 < 0.845 (the active version)");
    }

    [Fact]
    public void Given_ValidationMacroF1ExactlyAtDropLimit_When_EvaluatingCategory_Then_HasNoReasons()
    {
        var gate = DefaultGate();
        var candidate = CurrentCategory with { ValidationMacroF1 = 0.79 };

        var reasons = gate.EvaluateCategory(CurrentCategory, candidate);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_ValidationMacroF1BelowDropLimit_When_EvaluatingCategory_Then_ReturnsActiveVersionReason()
    {
        var gate = DefaultGate();
        var candidate = CurrentCategory with { ValidationMacroF1 = 0.789 };

        var reasons = gate.EvaluateCategory(CurrentCategory, candidate);

        reasons.Should().Equal("V.macroF1 0.789 < 0.790 (the active version)");
    }

    [Fact]
    public void Given_AccuracyAtMinConfidenceExactlyAtMinimum_When_EvaluatingCategory_Then_HasNoReasons()
    {
        var gate = DefaultGate();
        var candidate = CurrentCategory with { ValidationAccuracyAtMinConfidence = 0.90 };

        var reasons = gate.EvaluateCategory(CurrentCategory, candidate);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_AccuracyAtMinConfidenceBelowMinimum_When_EvaluatingCategory_Then_ReturnsMinimumReason()
    {
        var gate = DefaultGate();
        var candidate = CurrentCategory with { ValidationAccuracyAtMinConfidence = 0.899 };

        var reasons = gate.EvaluateCategory(CurrentCategory, candidate);

        reasons.Should().Equal("V.accuracyAtMinConfidence 0.899 < 0.900 (the minimum)");
    }

    [Fact]
    public void Given_ActiveAccuracyAtMinConfidenceLower_When_EvaluatingCategory_Then_OnlyTheMinimumCounts()
    {
        var gate = DefaultGate();
        var current = CurrentCategory with { ValidationAccuracyAtMinConfidence = 0.50 };
        var candidate = CurrentCategory with { ValidationAccuracyAtMinConfidence = 0.899 };

        var reasons = gate.EvaluateCategory(current, candidate);

        reasons.Should().Equal("V.accuracyAtMinConfidence 0.899 < 0.900 (the minimum)");
    }

    [Fact]
    public void Given_ExternalMicroAccuracyExactlyAtDropLimit_When_EvaluatingCategory_Then_HasNoReasons()
    {
        var gate = DefaultGate();
        var candidate = CurrentCategory with { ExternalMicroAccuracy = 0.69 };

        var reasons = gate.EvaluateCategory(CurrentCategory, candidate);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_ExternalMicroAccuracyBelowDropLimit_When_EvaluatingCategory_Then_ReturnsActiveVersionReason()
    {
        var gate = DefaultGate();
        var candidate = CurrentCategory with { ExternalMicroAccuracy = 0.689 };

        var reasons = gate.EvaluateCategory(CurrentCategory, candidate);

        reasons.Should().Equal("E.microAccuracy 0.689 < 0.690 (the active version)");
    }

    [Fact]
    public void Given_ValidationMicroAccuracyExactlyAtFloor_When_EvaluatingCategory_Then_HasNoReasons()
    {
        var gate = DefaultGate();
        var current = CurrentCategory with { ValidationMicroAccuracy = 0.78 };
        var candidate = CurrentCategory with { ValidationMicroAccuracy = 0.80 };

        var reasons = gate.EvaluateCategory(current, candidate);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_ValidationMicroAccuracyBelowFloorButWithinDrop_When_EvaluatingCategory_Then_ReturnsMinimumReason()
    {
        var gate = DefaultGate();
        var current = CurrentCategory with { ValidationMicroAccuracy = 0.78 };
        var candidate = CurrentCategory with { ValidationMicroAccuracy = 0.799 };

        var reasons = gate.EvaluateCategory(current, candidate);

        reasons.Should().Equal("V.microAccuracy 0.799 < 0.800 (the minimum)");
    }

    [Fact]
    public void Given_ValidationMicroAccuracyBelowDropAndFloor_When_EvaluatingCategory_Then_ReturnsBothReasons()
    {
        var gate = DefaultGate();
        var candidate = CurrentCategory with { ValidationMicroAccuracy = 0.75 };

        var reasons = gate.EvaluateCategory(CurrentCategory, candidate);

        reasons.Should().Equal(
            "V.microAccuracy 0.750 < 0.845 (the active version)",
            "V.microAccuracy 0.750 < 0.800 (the minimum)");
    }

    [Fact]
    public void Given_EveryCategoryMetricWorse_When_Evaluating_Then_ReturnsEveryReasonInRuleOrder()
    {
        var gate = DefaultGate();
        var candidate = new CategoryGateMetrics(0.70, 0.60, 0.50, 0.40);

        var reasons = gate.EvaluateCategory(CurrentCategory, candidate);

        reasons.Should().Equal(
            "V.microAccuracy 0.700 < 0.845 (the active version)",
            "V.macroF1 0.600 < 0.790 (the active version)",
            "V.accuracyAtMinConfidence 0.500 < 0.900 (the minimum)",
            "E.microAccuracy 0.400 < 0.690 (the active version)",
            "V.microAccuracy 0.700 < 0.800 (the minimum)");
    }

    [Fact]
    public void Given_ValueWithinEpsilonBelowLimit_When_EvaluatingCategory_Then_CountsAsOnTheLimit()
    {
        var gate = DefaultGate();
        var candidate = CurrentCategory with { ValidationAccuracyAtMinConfidence = 0.90 - 1e-10 };

        var reasons = gate.EvaluateCategory(CurrentCategory, candidate);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_ValueExactlyEpsilonBelowLimit_When_EvaluatingCategory_Then_StillPasses()
    {
        var gate = DefaultGate();
        var candidate = CurrentCategory with { ValidationAccuracyAtMinConfidence = 0.90 - 1e-9 };

        var reasons = gate.EvaluateCategory(CurrentCategory, candidate);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_ValueFurtherThanEpsilonBelowLimit_When_EvaluatingCategory_Then_Fails()
    {
        var gate = DefaultGate();
        var candidate = CurrentCategory with { ValidationAccuracyAtMinConfidence = 0.90 - 1e-8 };

        var reasons = gate.EvaluateCategory(CurrentCategory, candidate);

        reasons.Should().Equal("V.accuracyAtMinConfidence 0.900 < 0.900 (the minimum)");
    }

    [Fact]
    public void Given_NaNMetric_When_EvaluatingCategory_Then_NeverPasses()
    {
        var gate = DefaultGate();
        var candidate = CurrentCategory with { ExternalMicroAccuracy = double.NaN };

        var reasons = gate.EvaluateCategory(CurrentCategory, candidate);

        reasons.Should().Equal("E.microAccuracy NaN < 0.690 (the active version)");
    }

    [Fact]
    public void Given_CustomCategoryTolerances_When_Evaluating_Then_UsesThem()
    {
        var gate = new QualityGate(new QualityGateTolerances
        {
            CategoryValidationMicroAccuracyDrop = 0.10,
            CategoryMinValidationMicroAccuracy = 0.70
        });
        var candidate = CurrentCategory with { ValidationMicroAccuracy = 0.76 };

        var reasons = gate.EvaluateCategory(CurrentCategory, candidate);

        reasons.Should().BeEmpty();
    }

    // ---------- Spam ----------

    [Fact]
    public void Given_SpamCandidateEqualToActive_When_Evaluating_Then_HasNoReasons()
    {
        var gate = DefaultGate();

        var reasons = gate.EvaluateSpam(CurrentSpam, CurrentSpam);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_SpamCandidateBetterThanActive_When_Evaluating_Then_HasNoReasons()
    {
        var gate = DefaultGate();
        var candidate = new SpamGateMetrics(0.99, 0.95, 0, 0, 0.95);

        var reasons = gate.EvaluateSpam(CurrentSpam, candidate);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_AucExactlyAtDropLimit_When_EvaluatingSpam_Then_HasNoReasons()
    {
        var gate = DefaultGate();
        var candidate = CurrentSpam with { ValidationAuc = 0.975 };

        var reasons = gate.EvaluateSpam(CurrentSpam, candidate);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_AucBelowDropLimit_When_EvaluatingSpam_Then_ReturnsActiveVersionReason()
    {
        var gate = DefaultGate();
        var candidate = CurrentSpam with { ValidationAuc = 0.974 };

        var reasons = gate.EvaluateSpam(CurrentSpam, candidate);

        reasons.Should().Equal("V.auc 0.974 < 0.975 (the active version)");
    }

    [Fact]
    public void Given_AucExactlyAtFloor_When_EvaluatingSpam_Then_HasNoReasons()
    {
        var gate = DefaultGate();
        var current = CurrentSpam with { ValidationAuc = 0.952 };
        var candidate = CurrentSpam with { ValidationAuc = 0.95 };

        var reasons = gate.EvaluateSpam(current, candidate);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_AucBelowFloorButWithinDrop_When_EvaluatingSpam_Then_ReturnsMinimumReason()
    {
        var gate = DefaultGate();
        var current = CurrentSpam with { ValidationAuc = 0.952 };
        var candidate = CurrentSpam with { ValidationAuc = 0.949 };

        var reasons = gate.EvaluateSpam(current, candidate);

        reasons.Should().Equal("V.auc 0.949 < 0.950 (the minimum)");
    }

    [Fact]
    public void Given_F1ExactlyAtDropLimit_When_EvaluatingSpam_Then_HasNoReasons()
    {
        var gate = DefaultGate();
        var candidate = CurrentSpam with { ValidationF1AtThreshold = 0.89 };

        var reasons = gate.EvaluateSpam(CurrentSpam, candidate);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_F1BelowDropLimit_When_EvaluatingSpam_Then_ReturnsActiveVersionReason()
    {
        var gate = DefaultGate();
        var candidate = CurrentSpam with { ValidationF1AtThreshold = 0.889 };

        var reasons = gate.EvaluateSpam(CurrentSpam, candidate);

        reasons.Should().Equal("V.f1AtThreshold 0.889 < 0.890 (the active version)");
    }

    [Fact]
    public void Given_F1ExactlyAtFloor_When_EvaluatingSpam_Then_HasNoReasons()
    {
        var gate = DefaultGate();
        var current = CurrentSpam with { ValidationF1AtThreshold = 0.845 };
        var candidate = CurrentSpam with { ValidationF1AtThreshold = 0.84 };

        var reasons = gate.EvaluateSpam(current, candidate);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_F1BelowFloorButWithinDrop_When_EvaluatingSpam_Then_ReturnsMinimumReason()
    {
        var gate = DefaultGate();
        var current = CurrentSpam with { ValidationF1AtThreshold = 0.845 };
        var candidate = CurrentSpam with { ValidationF1AtThreshold = 0.839 };

        var reasons = gate.EvaluateSpam(current, candidate);

        reasons.Should().Equal("V.f1AtThreshold 0.839 < 0.840 (the minimum)");
    }

    [Fact]
    public void Given_FalsePositivesExactlyAtLimit_When_EvaluatingSpam_Then_HasNoReasons()
    {
        var gate = DefaultGate();
        var candidate = CurrentSpam with { ExternalFalsePositives = 2 };

        var reasons = gate.EvaluateSpam(CurrentSpam, candidate);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_OneMoreFalsePositive_When_EvaluatingSpam_Then_ReturnsActiveVersionReason()
    {
        var gate = DefaultGate();
        var candidate = CurrentSpam with { ExternalFalsePositives = 3 };

        var reasons = gate.EvaluateSpam(CurrentSpam, candidate);

        reasons.Should().Equal("E.falsePositives 3 > 2 (the active version)");
    }

    [Fact]
    public void Given_OneExtraFalseNegative_When_EvaluatingSpam_Then_HasNoReasons()
    {
        var gate = DefaultGate();
        var candidate = CurrentSpam with { ExternalFalseNegatives = 4 };

        var reasons = gate.EvaluateSpam(CurrentSpam, candidate);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_TwoExtraFalseNegatives_When_EvaluatingSpam_Then_ReturnsActiveVersionReason()
    {
        var gate = DefaultGate();
        var candidate = CurrentSpam with { ExternalFalseNegatives = 5 };

        var reasons = gate.EvaluateSpam(CurrentSpam, candidate);

        reasons.Should().Equal("E.falseNegatives 5 > 4 (the active version)");
    }

    [Fact]
    public void Given_ExternalF1ExactlyAtDropLimit_When_EvaluatingSpam_Then_HasNoReasons()
    {
        var gate = DefaultGate();
        var candidate = CurrentSpam with { ExternalF1AtThreshold = 0.83 };

        var reasons = gate.EvaluateSpam(CurrentSpam, candidate);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_ExternalF1BelowDropLimit_When_EvaluatingSpam_Then_ReturnsActiveVersionReason()
    {
        var gate = DefaultGate();
        var candidate = CurrentSpam with { ExternalF1AtThreshold = 0.829 };

        var reasons = gate.EvaluateSpam(CurrentSpam, candidate);

        reasons.Should().Equal("E.f1AtThreshold 0.829 < 0.830 (the active version)");
    }

    [Fact]
    public void Given_EverySpamMetricWorse_When_Evaluating_Then_ReturnsEveryReasonInRuleOrder()
    {
        var gate = DefaultGate();
        var candidate = new SpamGateMetrics(0.90, 0.70, 6, 9, 0.60);

        var reasons = gate.EvaluateSpam(CurrentSpam, candidate);

        reasons.Should().Equal(
            "V.auc 0.900 < 0.975 (the active version)",
            "V.auc 0.900 < 0.950 (the minimum)",
            "V.f1AtThreshold 0.700 < 0.890 (the active version)",
            "V.f1AtThreshold 0.700 < 0.840 (the minimum)",
            "E.falsePositives 6 > 2 (the active version)",
            "E.falseNegatives 9 > 4 (the active version)",
            "E.f1AtThreshold 0.600 < 0.830 (the active version)");
    }

    [Fact]
    public void Given_NaNAuc_When_EvaluatingSpam_Then_BothAucRulesFail()
    {
        var gate = DefaultGate();
        var candidate = CurrentSpam with { ValidationAuc = double.NaN };

        var reasons = gate.EvaluateSpam(CurrentSpam, candidate);

        reasons.Should().Equal(
            "V.auc NaN < 0.975 (the active version)",
            "V.auc NaN < 0.950 (the minimum)");
    }

    [Fact]
    public void Given_CustomSpamTolerances_When_Evaluating_Then_UsesThem()
    {
        var gate = new QualityGate(new QualityGateTolerances
        {
            SpamExternalExtraFalsePositives = 1,
            SpamExternalExtraFalseNegatives = 0
        });
        var candidate = CurrentSpam with { ExternalFalsePositives = 3, ExternalFalseNegatives = 4 };

        var reasons = gate.EvaluateSpam(CurrentSpam, candidate);

        reasons.Should().Equal("E.falseNegatives 4 > 3 (the active version)");
    }

    // ---------- Both models are judged on their own ----------

    [Fact]
    public void Given_CategoryFailsAndSpamPasses_When_EvaluatingBothWithOneGate_Then_OnlyCategoryHasReasons()
    {
        var gate = DefaultGate();
        var badCategory = CurrentCategory with { ExternalMicroAccuracy = 0.60 };

        var category = gate.EvaluateCategory(CurrentCategory, badCategory);
        var spam = gate.EvaluateSpam(CurrentSpam, CurrentSpam);

        category.Should().Equal("E.microAccuracy 0.600 < 0.690 (the active version)");
        spam.Should().BeEmpty();
    }

    [Fact]
    public void Given_SpamFailsAndCategoryPasses_When_EvaluatingBothWithOneGate_Then_OnlySpamHasReasons()
    {
        var gate = DefaultGate();
        var badSpam = CurrentSpam with { ExternalFalsePositives = 4 };

        var spam = gate.EvaluateSpam(CurrentSpam, badSpam);
        var category = gate.EvaluateCategory(CurrentCategory, CurrentCategory);

        spam.Should().Equal("E.falsePositives 4 > 2 (the active version)");
        category.Should().BeEmpty();
    }

    [Fact]
    public void Given_TwoEvaluations_When_Evaluating_Then_EachCallReturnsItsOwnList()
    {
        var gate = DefaultGate();
        var badCategory = CurrentCategory with { ValidationMacroF1 = 0.50 };

        var first = gate.EvaluateCategory(CurrentCategory, badCategory);
        var second = gate.EvaluateCategory(CurrentCategory, CurrentCategory);

        first.Should().Equal("V.macroF1 0.500 < 0.790 (the active version)");
        second.Should().BeEmpty();
    }
}
