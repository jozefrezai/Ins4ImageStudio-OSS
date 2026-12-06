using System.ComponentModel.DataAnnotations;

namespace Ins4ImageStudio.Models;

public sealed class RefineGeneratedImageRequest
{
    [Required, StringLength(4000, MinimumLength = 3)]
    public string PersianPrompt { get; init; } = string.Empty;

    public bool ConfirmPaidGeneration { get; init; }
}
