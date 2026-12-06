namespace Ins4ImageStudio.Models;

public sealed class UserSocialConnection
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string? ProtectedAccessToken { get; set; }
    public string? ProtectedRefreshToken { get; set; }
    public string? ExternalAccountId { get; set; }
    public string? AccountName { get; set; }
    public string? OrganizationId { get; set; }
    public string? ChannelId { get; set; }
    public string? ChannelName { get; set; }
    public string? LoginType { get; set; }
    public string? ApiVersion { get; set; }
    public string? PublicBaseUrl { get; set; }
    public DateTime? AccessTokenExpiresAtUtc { get; set; }
    public string Status { get; set; } = "Connected";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
