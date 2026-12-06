namespace Ins4ImageStudio.Models;

public sealed class GeneratedVideo
{
    public Guid Id { get; set; }
    public string? UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Prompt { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "video/mp4";
    public string Model { get; set; } = string.Empty;
    public int DurationSeconds { get; set; }
    public string Resolution { get; set; } = string.Empty;
    public string AspectRatio { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
