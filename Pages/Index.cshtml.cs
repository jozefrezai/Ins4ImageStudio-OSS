using Ins4ImageStudio.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Ins4ImageStudio.Pages;

public class IndexModel(IRuntimeAiSettingsService runtimeSettings, IUserSocialConnectionsService socialConnections) : PageModel
{
    public string ImageProvider { get; private set; } = "Cloudflare";
    public string ImageModel { get; private set; } = "@cf/black-forest-labs/flux-2-klein-4b";
    public string VideoProvider { get; private set; } = "Cloudflare";
    public string VideoModel { get; private set; } = "xai/grok-imagine-video";
    public string PromptProvider { get; private set; } = "Cloudflare";
    public string PromptModel { get; private set; } = "@cf/meta/llama-3.3-70b-instruct-fp8-fast";
    public bool InstagramConfigured { get; private set; }
    public string InstagramProvider { get; private set; } = "Meta";
    public string InstagramConfigurationMessage { get; private set; } = "";

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var settings = await runtimeSettings.GetAsync(cancellationToken);
        ImageProvider = settings.ImageProvider;
        ImageModel = settings.ImageModel;
        VideoProvider = settings.VideoProvider;
        VideoModel = settings.VideoModel;
        PromptProvider = settings.PromptProvider;
        PromptModel = settings.PromptModel;
        InstagramProvider = await socialConnections.GetPreferredProviderAsync(cancellationToken);
        var missing = new List<string>();
        var connection = await socialConnections.GetMineAsync(InstagramProvider, cancellationToken);
        if (connection?.Status != "Connected") missing.Add($"{InstagramProvider} connection");
        if (InstagramProvider == "Buffer")
        {
            if (string.IsNullOrWhiteSpace(connection?.OrganizationId)) missing.Add("Buffer Organization ID");
            if (string.IsNullOrWhiteSpace(connection?.ChannelId)) missing.Add("Instagram Channel ID");
            if (string.IsNullOrWhiteSpace(settings.InstagramPublicBaseUrl)) missing.Add("نشانی عمومی HTTPS برنامه");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(connection?.ExternalAccountId)) missing.Add("Instagram Professional Account ID");
            if (string.IsNullOrWhiteSpace(settings.InstagramPublicBaseUrl)) missing.Add("نشانی عمومی HTTPS برنامه");
        }
        InstagramConfigured = missing.Count == 0;
        InstagramConfigurationMessage = missing.Count == 0
            ? "تنظیمات انتشار کامل است."
            : "موارد لازم برای انتشار که هنوز در تنظیمات ذخیره نشده‌اند: " + string.Join("، ", missing) + ".";
    }
}
