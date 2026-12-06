using System.ComponentModel.DataAnnotations;
using Ins4ImageStudio.Models;
using Ins4ImageStudio.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Ins4ImageStudio.Pages.Account;

[AllowAnonymous]
public sealed class ForgotPasswordModel(UserManager<ApplicationUser> users, IAccountEmailSender emailSender) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public string? Status { get; private set; }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        if (!emailSender.IsConfigured)
        {
            Status = "بازیابی رمز عبور در این سرور فعال نیست؛ مدیر باید تنظیمات SMTP را تکمیل کند.";
            return Page();
        }
        var user = await users.FindByEmailAsync(Input.Email.Trim());
        if (user is not null && user.IsActive)
        {
            var token = await users.GeneratePasswordResetTokenAsync(user);
            var url = Url.Page("/Account/ResetPassword", null,
                new { token, email = user.Email }, Request.Scheme);
            if (url is not null) await emailSender.SendPasswordResetAsync(user.Email!, url, HttpContext.RequestAborted);
        }
        Status = "اگر حساب فعالی با این ایمیل وجود داشته باشد و سرویس ایمیل بتواند پیام را تحویل دهد، لینک بازیابی ارسال می‌شود.";
        return Page();
    }

    public sealed class InputModel
    {
        [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = string.Empty;
    }
}
