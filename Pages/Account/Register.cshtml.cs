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
public sealed class RegisterModel(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signInManager,
    RoleManager<IdentityRole> roles) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public string? Error { get; private set; }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return Page();
        var normalized = Input.UserName.Trim();
        var user = new ApplicationUser { UserName = normalized, Email = Input.Email.Trim(), DisplayName = Input.DisplayName.Trim() };
        var result = await users.CreateAsync(user, Input.Password);
        if (!result.Succeeded)
        {
            foreach (var item in result.Errors) ModelState.AddModelError(string.Empty, SafeError(item.Code));
            return Page();
        }
        if (!await roles.RoleExistsAsync("User"))
        {
            var roleResult = await roles.CreateAsync(new IdentityRole("User"));
            if (!roleResult.Succeeded && !await roles.RoleExistsAsync("User"))
            {
                await users.DeleteAsync(user);
                Error = "ساخت نقش کاربر انجام نشد؛ مدیر سامانه باید پایگاه داده را بررسی کند.";
                return Page();
            }
        }
        var added = await users.AddToRoleAsync(user, "User");
        if (!added.Succeeded)
        {
            await users.DeleteAsync(user);
            Error = "ساخت حساب کاربری کامل نشد.";
            return Page();
        }
        await signInManager.SignInAsync(user, isPersistent: false);
        return RedirectToPage("/Index");
    }

    private static string SafeError(string code) => code switch
    {
        "DuplicateUserName" => "این نام کاربری قبلاً ثبت شده است.",
        "DuplicateEmail" => "این ایمیل قبلاً ثبت شده است.",
        "PasswordTooShort" => "رمز عبور باید دست‌کم ۱۲ نویسه باشد.",
        "PasswordRequiresDigit" or "PasswordRequiresNonAlphanumeric" or "PasswordRequiresUpper" or "PasswordRequiresLower" => "رمز عبور باید حرف بزرگ، حرف کوچک، عدد و نشانه داشته باشد.",
        _ => "اطلاعات ثبت‌نام معتبر نیست. مقادیر را بررسی کنید."
    };

    public sealed class InputModel
    {
        [Required, StringLength(64, MinimumLength = 3), RegularExpression("^[A-Za-z0-9_.-]+$")]
        public string UserName { get; set; } = string.Empty;
        [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = string.Empty;
        [Required, StringLength(120, MinimumLength = 2)] public string DisplayName { get; set; } = string.Empty;
        [Required, DataType(DataType.Password), StringLength(128, MinimumLength = 12)] public string Password { get; set; } = string.Empty;
        [Required, DataType(DataType.Password), Compare(nameof(Password))] public string ConfirmPassword { get; set; } = string.Empty;
    }
}
