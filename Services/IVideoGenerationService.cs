namespace Ins4ImageStudio.Services;

public interface IVideoGenerationService
{
    Task<GeneratedVideoData> GenerateAsync(
        string prompt,
        int durationSeconds,
        string resolution,
        string aspectRatio,
        GeneratedImageData? referenceImage,
        CancellationToken cancellationToken);
}
