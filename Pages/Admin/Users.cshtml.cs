using Ins4ImageStudio.Models;
using Ins4ImageStudio.Data;
using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Ins4ImageStudio.Pages.Admin;

[Authorize(Roles = "Admin")]
public sealed class UsersModel(UserManager<ApplicationUser> users, ImageStudioDbContext db) : PageModel
{
    public IReadOnlyList<UserRow> Accounts { get; private set; } = [];
    [TempData] public string? Status { get; set; }

    public async Task OnGetAsync(CancellationToken ct) => await LoadAsync(ct);

    public async Task<IActionResult> OnPostToggleAsync(string id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var target = await users.FindByIdAsync(id);
        if (target is null) return NotFound();
        var currentId = users.GetUserId(User);
        if (target.Id == currentId && target.IsActive)
        {
            Status = "نمی‌توانی حساب مدیر فعلی را غیرفعال کنی.";
            return RedirectToPage();
        }
        if (target.IsActive && await users.IsInRoleAsync(target, "Admin"))
        {
            var activeAdmins = await users.GetUsersInRoleAsync("Admin");
            if (activeAdmins.Count(x => x.IsActive) <= 1)
            {
                Status = "آخرین مدیر فعال را نمی‌توان غیرفعال کرد.";
                return RedirectToPage();
            }
        }
        target.IsActive = !target.IsActive;
        target.SecurityStamp = Guid.NewGuid().ToString("N");
        var result = await users.UpdateAsync(target);
        if (result.Succeeded) await transaction.CommitAsync(ct);
        Status = result.Succeeded
            ? (target.IsActive ? "حساب فعال شد." : "حساب غیرفعال شد و نشست‌هایش در درخواست بعدی رد می‌شوند.")
            : "تغییر وضعیت حساب انجام نشد.";
        return RedirectToPage();
    }

    private async Task LoadAsync(CancellationToken ct)
    {
        var all = await users.Users.AsNoTracking().OrderBy(x => x.UserName).ToListAsync(ct);
        var rows = new List<UserRow>(all.Count);
        foreach (var user in all)
            rows.Add(new UserRow(user.Id, user.UserName ?? "", user.Email ?? "", user.DisplayName, user.IsActive,
                await users.IsInRoleAsync(user, "Admin")));
        Accounts = rows;
    }

    public sealed record UserRow(string Id, string UserName, string Email, string DisplayName, bool IsActive, bool IsAdmin);
}
