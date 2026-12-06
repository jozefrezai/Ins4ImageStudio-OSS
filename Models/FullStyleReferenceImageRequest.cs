using System.ComponentModel.DataAnnotations;

namespace Ins4ImageStudio.Models;

public sealed class FullStyleReferenceImageRequest
{
    [Required, StringLength(120)]
    public string Category { get; init; } = string.Empty;

    [Required, StringLength(5_592_408)]
    public string Base64 { get; init; } = string.Empty;

    [Required, StringLength(32)]
    public string ContentType { get; init; } = string.Empty;
}
