using System.ComponentModel.DataAnnotations;
using Ins4ImageStudio.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Ins4ImageStudio.Pages.Account;

[AllowAnonymous]
public sealed class ResetPasswordModel(UserManager<ApplicationUser> users) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public string? Status { get; private set; }

    public void OnGet(string? email, string? token)
    {
        Input.Email = email ?? string.Empty;
        Input.Token = token ?? string.Empty;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        var user = await users.FindByEmailAsync(Input.Email.Trim());
        if (user is null || !user.IsActive)
        {
            Status = "درخواست بازیابی معتبر نیست یا منقضی شده است.";
            return Page();
        }
        var result = await users.ResetPasswordAsync(user, Input.Token, Input.Password);
        if (!result.Succeeded)
        {
            Status = "لینک بازیابی معتبر نیست یا منقضی شده است. دوباره درخواست لینک کنید.";
            return Page();
        }
        Status = "رمز عبور تغییر کرد. اکنون وارد حساب شوید.";
        return Page();
    }

    public sealed class InputModel
    {
        [Required, EmailAddress] public string Email { get; set; } = string.Empty;
        [Required] public string Token { get; set; } = string.Empty;
        [Required, DataType(DataType.Password), StringLength(128, MinimumLength = 12)] public string Password { get; set; } = string.Empty;
        [Required, DataType(DataType.Password), Compare(nameof(Password))] public string ConfirmPassword { get; set; } = string.Empty;
    }
}
