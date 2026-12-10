namespace CampusMarket.Api.Common.Search;

// Turns a short piece of text (a listing title) into the same 512-d CLIP space as IImageEmbedder: a photo and a
// title that describe the same object get vectors close to each other, so the search by photo can also return
// listings whose title names what is in the uploaded image, not only listings whose photos look alike.
// The implementation runs the text part of CLIP ViT-B/32 locally (Infrastructure/ML/ClipTextEmbedder, pinned to
// the same model revision as the image side, so the two vectors live in the same space). When the model files
// are missing nothing is registered: IClipTitleSearch falls back to NoClipTitleSearch and the title lane is off.
public interface IClipTextEmbedder
{
    // Saved next to every vector: when the model changes, the titles are indexed again.
    string ModelName { get; }

    // No failure path: the text is always tokenisable (empty text is caller's responsibility).
    float[] Embed(string text);
}
