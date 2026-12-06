namespace Ins4ImageStudio.Models;

public sealed class InstagramPostDraft
{
    public Guid Id { get; set; }
    public string? UserId { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string CaptionPackageJson { get; set; } = string.Empty;
    public string ImageFileNamesJson { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public string? InstagramMediaId { get; set; }
    public DateTime? PublishingStartedAtUtc { get; set; }
    public DateTime? ScheduledForUtc { get; set; }
}
