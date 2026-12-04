using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Infrastructure.ML;
using CampusMarket.Api.Infrastructure.ML.Versions;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarket.IntegrationTests.Admin;

// The default arms for a model that is not defined. No request reaches them (the domain refuses an undefined
// MlModel, the routes go through MlModels.Parse, startup loops over the defined models), so these tests call
// ShippedModels and ActiveModelRegistry directly with (MlModel)99.
public sealed class ModelVersionUndefinedModelTests : IntegrationTestBase
{
    private const MlModel UndefinedModel = (MlModel)99;

    [Fact]
    public void Given_UndefinedModel_When_GettingItsShippedFile_Then_ThrowsArgumentOutOfRange()
    {
        // Act
        var act = () => ShippedModels.PathOf(new MlOptions(), UndefinedModel);

        // Assert
        act.Should().Throw<ArgumentOutOfRangeException>()
            .Where(e => e.ParamName == "model" && Equals(e.ActualValue, UndefinedModel))
            .WithMessage("Unknown model.*");
    }

    [Fact]
    public async Task Given_AcceptedVersionOfAnUndefinedModel_When_LoadingIt_Then_ThrowsArgumentOutOfRangeAndNothingIsSwapped()
    {
        // Arrange: a stored model that loads, on a version whose Model column was changed to "99" with SQL
        // (EF Core reads the text "99" back as (MlModel)99).
        var content = TestModelVersions.ShippedBytes(MlModel.Category);
        var accepted = TestModelVersions.Accepted(MlModel.Category, 1, content, ModelSettings.None);
        await SeedAsync(accepted, TestModelVersions.ArtifactOf(accepted, content));
        await QueryDbAsync(db => db.Database.ExecuteSqlAsync(
            $"""UPDATE "ModelVersions" SET "Model" = '99' WHERE "Id" = {accepted.Id}"""));
        var version = await QueryDbAsync(db => db.Set<ModelVersion>().AsNoTracking().SingleAsync(v => v.Id == accepted.Id));
        version.Model.Should().Be(UndefinedModel);
        var registry = Factory.Services.GetRequiredService<ActiveModelRegistry>();
        var categoryV0 = registry.ActiveVersionId(MlModel.Category);
        var spamV0 = registry.ActiveVersionId(MlModel.Spam);

        // Act
        var act = () => registry.LoadAsync(version, CancellationToken.None);

        // Assert
        (await act.Should().ThrowAsync<ArgumentOutOfRangeException>())
            .Where(e => e.ParamName == "model" && Equals(e.ActualValue, UndefinedModel))
            .WithMessage("Unknown model.*");
        registry.ActiveVersionId(MlModel.Category).Should().Be(categoryV0);
        registry.ActiveVersionId(MlModel.Spam).Should().Be(spamV0);
        (await QueryDbAsync(db => db.Set<ModelVersion>().CountAsync(v => v.IsActive))).Should().Be(2);
    }
}
