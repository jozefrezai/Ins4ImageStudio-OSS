using System.ComponentModel.DataAnnotations;

namespace Ins4ImageStudio.Models;

public sealed class GenerateImageBatchRequest
{
    [StringLength(120)]
    public string? Name { get; init; }

    [StringLength(80)]
    public string? Category { get; init; }

    public Guid? MannequinId { get; init; }

    public ImageSceneReferenceRequest? LocationReference { get; init; }

    public ImageSceneReferenceRequest? HumanModelReference { get; init; }

    [Required, MinLength(6), MaxLength(58)]
    public List<string> Prompts { get; init; } = [];

    [Required, MinLength(1), MaxLength(27)]
    public List<GenerateImagePromptGroupRequest> IndividualProducts { get; init; } = [];

    [Range(1080, 2048)]
    public int Width { get; init; } = 1088;

    [Range(1080, 2048)]
    public int Height { get; init; } = 1360;

    public bool ConfirmPrompts { get; init; }
    public bool ConfirmPaidGeneration { get; init; }
}
