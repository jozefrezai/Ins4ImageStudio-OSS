using System.ComponentModel.DataAnnotations;

namespace Ins4ImageStudio.Models;

public sealed class GenerateVideoRequest
{
    [StringLength(120)]
    public string? Name { get; init; }

    [StringLength(80)]
    public string? Category { get; init; }

    public Guid? MannequinId { get; init; }

    [Required, StringLength(2000, MinimumLength = 3)]
    public string Prompt { get; init; } = string.Empty;

    [Range(5, 10)]
    public int DurationSeconds { get; init; } = 5;

    [RegularExpression("^(360p|480p|720p|1080p|4k)$")]
    public string Resolution { get; init; } = "720p";

    [RegularExpression("^(16:9|9:16)$")]
    public string AspectRatio { get; init; } = "9:16";

    public bool ConfirmPaidGeneration { get; init; }
}
