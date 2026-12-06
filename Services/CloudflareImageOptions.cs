namespace Ins4ImageStudio.Services;

public sealed class CloudflareImageOptions
{
    public string AccountId { get; set; } = string.Empty;
    public string ApiToken { get; set; } = string.Empty;
    public string Model { get; set; } = "@cf/black-forest-labs/flux-2-klein-4b";
    public int TimeoutSeconds { get; set; } = 180;
}
