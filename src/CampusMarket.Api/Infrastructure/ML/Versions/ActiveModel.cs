using CampusMarket.Api.Domain.ModelVersions;
using Microsoft.ML;

namespace CampusMarket.Api.Infrastructure.ML.Versions;

// The loaded model and settings of a version. Immutable: a new version replaces the whole record.
public sealed record ActiveModel(Guid VersionId, int Version, ITransformer Transformer, ModelSettings Settings);
