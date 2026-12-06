using Microsoft.AspNetCore.Identity;

namespace Ins4ImageStudio.Models;

public sealed class ApplicationUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;
    public string PreferredPublishingProvider { get; set; } = "Buffer";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
