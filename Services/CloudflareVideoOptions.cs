namespace Ins4ImageStudio.Services;

public sealed class CloudflareVideoOptions
{
    public string AccountId { get; set; } = string.Empty;
    public string ApiToken { get; set; } = string.Empty;
    public string VideoModel { get; set; } = "xai/grok-imagine-video";
    public int TimeoutSeconds { get; set; } = 300;
    public int MaxVideoMegabytes { get; set; } = 150;
}
