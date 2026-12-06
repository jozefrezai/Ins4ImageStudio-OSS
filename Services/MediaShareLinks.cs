using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace Ins4ImageStudio.Services;

public interface IMediaShareLinks
{
    string Create(string userId, string area, string fileName, Uri publicBaseUri);
    MediaShareLinks.SharePayload? Validate(string token);
}

public sealed class MediaShareLinks(IDataProtectionProvider protectionProvider) : IMediaShareLinks
{
    private readonly ITimeLimitedDataProtector _protector = protectionProvider
        .CreateProtector("Ins4ImageStudio.PrivateMediaShare.v1")
        .ToTimeLimitedDataProtector();

    public string Create(string userId, string area, string fileName, Uri publicBaseUri)
    {
        if (!publicBaseUri.IsAbsoluteUri || publicBaseUri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("A public HTTPS origin is required to share media with a provider.");
        var payload = JsonSerializer.Serialize(new SharePayload(userId, area, Path.GetFileName(fileName)));
        var token = _protector.Protect(payload, TimeSpan.FromMinutes(45));
        return new Uri(publicBaseUri, $"api/media/share/{Uri.EscapeDataString(token)}").ToString();
    }

    public SharePayload? Validate(string token)
    {
        try { return JsonSerializer.Deserialize<SharePayload>(_protector.Unprotect(token)); }
        catch (Exception ex) when (ex is CryptographicException or JsonException or ArgumentException) { return null; }
    }

    public sealed record SharePayload(string UserId, string Area, string FileName);
}
