using System.ComponentModel.DataAnnotations;

namespace Ins4ImageStudio.Models;

public sealed class GenerateImagePromptGroupRequest
{
    [Required, StringLength(80)]
    public string Category { get; init; } = string.Empty;

    [Required, StringLength(120)]
    public string Item { get; init; } = string.Empty;
}
