namespace CampusMarket.Api.Common.Images;

// The picture that always works (SvgImageGenerator): used when the daily limit of the image model is
// reached, when the model's image cannot be processed, and by the model generators when they fail.
public interface IFallbackImageGenerator : IImageGenerator;
