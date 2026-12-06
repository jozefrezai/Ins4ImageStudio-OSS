using System.ComponentModel.DataAnnotations;

namespace Ins4ImageStudio.Models;

public sealed class GenerateImagePromptPlanRequest
{
    [Required, StringLength(2000, MinimumLength = 3)]
    public string Description { get; init; } = string.Empty;

    [StringLength(80)]
    public string? ReferenceCategory { get; init; }

    [StringLength(120)]
    public string? ReferenceProduct { get; init; }

    public bool FullStyleEnabled { get; init; }

    [MaxLength(26)]
    public List<FullStyleSelectionRequest> FullStyleSelections { get; init; } = [];

    [MaxLength(15)]
    public List<FullStyleReferenceImageRequest> FullStyleReferenceImages { get; init; } = [];

    public ImageSceneReferenceRequest? LocationReference { get; init; }

    public ImageSceneReferenceRequest? HumanModelReference { get; init; }

    public Guid? MannequinId { get; init; }

    [StringLength(5_592_408)]
    public string? InspirationImageBase64 { get; init; }

    [StringLength(32)]
    public string? InspirationImageContentType { get; init; }

    public bool ConfirmPaidGeneration { get; init; }
}
