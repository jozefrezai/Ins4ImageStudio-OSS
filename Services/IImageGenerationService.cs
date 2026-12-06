namespace Ins4ImageStudio.Services;

public interface IImageGenerationService
{
    Task<GeneratedImageData> GenerateAsync(
        string prompt,
        int width,
        int height,
        IReadOnlyList<GeneratedImageData> referenceImages,
        CancellationToken cancellationToken);
}
