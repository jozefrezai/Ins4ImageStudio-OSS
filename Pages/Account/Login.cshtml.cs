using System.ComponentModel.DataAnnotations;
using Ins4ImageStudio.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace Ins4ImageStudio.Pages.Account;

[AllowAnonymous]
[EnableRateLimiting("account")]
public sealed class LoginModel(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signInManager) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    [FromQuery] public string? ReturnUrl { get; set; }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return Page();
        var lookup = Input.Login.Trim();
        var user = lookup.Contains('@')
            ? await users.FindByEmailAsync(lookup)
            : await users.FindByNameAsync(lookup);
        if (user is null || !user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "نام کاربری/ایمیل یا رمز عبور نادرست است.");
            return Page();
        }
        var result = await signInManager.PasswordSignInAsync(user, Input.Password, Input.RememberMe,
            lockoutOnFailure: true);
        if (result.Succeeded) return Url.IsLocalUrl(ReturnUrl) ? LocalRedirect(ReturnUrl!) : RedirectToPage("/Index");
        if (result.IsLockedOut)
            ModelState.AddModelError(string.Empty, "به‌دلیل تلاش‌های ناموفق، ورود موقتاً قفل شده است. چند دقیقه بعد دوباره تلاش کنید.");
        else ModelState.AddModelError(string.Empty, "نام کاربری/ایمیل یا رمز عبور نادرست است.");
        return Page();
    }

    public sealed class InputModel
    {
        [Required, StringLength(256)] public string Login { get; set; } = string.Empty;
        [Required, DataType(DataType.Password)] public string Password { get; set; } = string.Empty;
        public bool RememberMe { get; set; }
    }
}
