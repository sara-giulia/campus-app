namespace CampusMarket.Api.Infrastructure.ML;

// Added to the services next to the real ONNX service (CLIP photo category, Gemma semantic search), only when
// that real service was registered instead of the do-nothing one. MlModelCatalog reads these markers to say
// "loaded" without resolving the service: resolving it would load a large ONNX model just to answer the question.
public sealed record RegisteredOnnxModel(string Key);
