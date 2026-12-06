using System.ComponentModel.DataAnnotations;

namespace Ins4ImageStudio.Models;

public sealed class OrganizeGeneratedImagesRequest
{
    [Required, MinLength(1), MaxLength(6)]
    public List<Guid> ImageIds { get; init; } = [];

    [Required, StringLength(80)]
    public string Category { get; init; } = string.Empty;

    [Required, StringLength(120)]
    public string Name { get; init; } = string.Empty;
}
