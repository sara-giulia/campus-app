using CampusMarket.Api.Domain.ModelVersions;
using Microsoft.Extensions.ML;
using Microsoft.Extensions.Primitives;
using Microsoft.ML;

namespace CampusMarket.Api.Infrastructure.ML.Versions;

// Gives the PredictionEnginePool of a versioned model (Category, Spam) the model of the active version,
// instead of a file: the ml-models folder is read-only in the container and its disk is wiped on every deploy.
// When the registry swaps the version, the reload token fires and the pool asks GetModel again.
public sealed class VersionedModelLoader(ActiveModelRegistry registry, MlModel model) : ModelLoader
{
    public override ITransformer GetModel() => registry.GetTransformer(model);

    public override IChangeToken GetReloadToken() => registry.GetReloadToken(model);
}
