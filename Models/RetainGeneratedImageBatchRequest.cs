using System.ComponentModel.DataAnnotations;

namespace Ins4ImageStudio.Models;

public sealed class RetainGeneratedImageBatchRequest
{
    [Required, MinLength(1), MaxLength(60)]
    public Guid[] ImageIds { get; init; } = [];

    [MaxLength(20)]
    public Guid[] KeepImageIds { get; init; } = [];

    public bool ConfirmDeleteUnchecked { get; init; }
}
