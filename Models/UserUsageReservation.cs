namespace Ins4ImageStudio.Models;

public sealed class UserUsageReservation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = string.Empty;
    public string Operation { get; set; } = string.Empty;
    public int Units { get; set; }
    public DateOnly UsageDateUtc { get; set; }
    public DateTime ReservedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime LeaseExpiresAtUtc { get; set; } = DateTime.UtcNow.AddMinutes(30);
    public DateTime? CompletedAtUtc { get; set; }
    public string Status { get; set; } = "Reserved";
}
