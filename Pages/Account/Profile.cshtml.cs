using System.ComponentModel.DataAnnotations;
using Ins4ImageStudio.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Ins4ImageStudio.Pages.Account;

[Authorize]
public sealed class ProfileModel(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signInManager) : PageModel
{
    [BindProperty] public ProfileInput Profile { get; set; } = new();
    [BindProperty] public PasswordInput Password { get; set; } = new();
    public string? Status { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Challenge();
        Profile = new ProfileInput { DisplayName = user.DisplayName, Email = user.Email ?? string.Empty };
        return Page();
    }

    public async Task<IActionResult> OnPostProfileAsync()
    {
        ModelState.Remove(nameof(Password.CurrentPassword));
        ModelState.Remove(nameof(Password.NewPassword));
        ModelState.Remove(nameof(Password.ConfirmPassword));
        if (!TryValidateModel(Profile, nameof(Profile))) return await OnGetAsync();
        var user = await users.GetUserAsync(User);
        if (user is null || !user.IsActive) return Challenge();
        user.DisplayName = Profile.DisplayName.Trim();
        if (!string.Equals(user.Email, Profile.Email.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            var setEmail = await users.SetEmailAsync(user, Profile.Email.Trim());
            if (!setEmail.Succeeded) { AddErrors(setEmail); return await OnGetAsync(); }
            user.EmailConfirmed = false;
        }
        await users.UpdateAsync(user);
        await signInManager.RefreshSignInAsync(user);
        Status = "مشخصات ذخیره شد.";
        return await OnGetAsyncWithStatus();
    }

    public async Task<IActionResult> OnPostPasswordAsync()
    {
        ModelState.Remove(nameof(Profile.DisplayName));
        ModelState.Remove(nameof(Profile.Email));
        if (!TryValidateModel(Password, nameof(Password))) return await OnGetAsync();
        var user = await users.GetUserAsync(User);
        if (user is null || !user.IsActive) return Challenge();
        var result = await users.ChangePasswordAsync(user, Password.CurrentPassword, Password.NewPassword);
        if (!result.Succeeded) { AddErrors(result); return await OnGetAsync(); }
        await signInManager.RefreshSignInAsync(user);
        Status = "رمز عبور تغییر کرد.";
        return await OnGetAsyncWithStatus();
    }

    private async Task<IActionResult> OnGetAsyncWithStatus()
    {
        var status = Status;
        await OnGetAsync();
        Status = status;
        return Page();
    }

    private void AddErrors(IdentityResult result)
    {
        foreach (var error in result.Errors) ModelState.AddModelError(string.Empty,
            error.Code.StartsWith("Password", StringComparison.Ordinal) ? "رمز عبور شرایط امنیتی لازم را ندارد." : "اطلاعات واردشده معتبر نیست.");
    }

    public sealed class ProfileInput
    {
        [Required, StringLength(120, MinimumLength = 2)] public string DisplayName { get; set; } = string.Empty;
        [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = string.Empty;
    }

    public sealed class PasswordInput
    {
        [Required, DataType(DataType.Password)] public string CurrentPassword { get; set; } = string.Empty;
        [Required, DataType(DataType.Password), StringLength(128, MinimumLength = 12)] public string NewPassword { get; set; } = string.Empty;
        [Required, DataType(DataType.Password), Compare(nameof(NewPassword))] public string ConfirmPassword { get; set; } = string.Empty;
    }
}
