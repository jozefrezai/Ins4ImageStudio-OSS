namespace Ins4ImageStudio.Models;

public sealed class OAuthFlowState
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string StateHash { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string? ProtectedCodeVerifier { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}
