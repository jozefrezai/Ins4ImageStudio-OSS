using Ins4ImageStudio.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Ins4ImageStudio.Pages.Admin;

[Authorize(Roles = "Admin")]
public sealed class UsageModel(ImageStudioDbContext db) : PageModel
{
    public IReadOnlyList<UsageRow> Rows { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        Rows = await db.UserUsageReservations.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.Status == "Completed" && x.UsageDateUtc >= DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)))
            .GroupBy(x => new { x.UserId, x.Operation })
            .Select(group => new UsageRow(group.Key.UserId, group.Key.Operation, group.Sum(x => x.Units), group.Max(x => x.UsageDateUtc)))
            .OrderByDescending(x => x.LastUsedUtc).ToListAsync(ct);
    }

    public sealed record UsageRow(string UserId, string Operation, int UnitsLast30Days, DateOnly LastUsedUtc);
}
