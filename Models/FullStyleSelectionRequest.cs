using System.ComponentModel.DataAnnotations;

namespace Ins4ImageStudio.Models;

public sealed class FullStyleSelectionRequest
{
    [Required, StringLength(120)]
    public string Category { get; init; } = string.Empty;

    [Required, StringLength(120)]
    public string Type { get; init; } = string.Empty;

    [StringLength(500)]
    public string? Details { get; init; }
}
