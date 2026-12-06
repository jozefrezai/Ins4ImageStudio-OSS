using System.ComponentModel.DataAnnotations;

namespace Ins4ImageStudio.Models;

public sealed class ImageSceneReferenceRequest
{
    [StringLength(800)]
    public string? Description { get; init; }

    [StringLength(5_592_408)]
    public string? Base64 { get; init; }

    [StringLength(32)]
    public string? ContentType { get; init; }
}
