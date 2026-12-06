using System.ComponentModel.DataAnnotations;

namespace Ins4ImageStudio.Models;

public sealed class GenerateImageRequest
{
    [StringLength(120)]
    public string? Name { get; init; }

    [StringLength(80)]
    public string? Category { get; init; }

    [Required, StringLength(2000, MinimumLength = 3)]
    public string Prompt { get; init; } = string.Empty;

    [Range(1080, 2048)]
    public int Width { get; init; } = 1088;

    [Range(1080, 2048)]
    public int Height { get; init; } = 1360;

    public bool ConfirmPaidGeneration { get; init; }
}
