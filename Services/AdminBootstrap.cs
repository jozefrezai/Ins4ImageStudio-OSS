using Ins4ImageStudio.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Identity;

namespace Ins4ImageStudio.Services;

public static class AdminBootstrap
{
    public static async Task CreateConfiguredFirstAdminAsync(IServiceProvider services, IConfiguration configuration)
    {
        var username = configuration["AdminBootstrap:Username"]?.Trim();
        var email = configuration["AdminBootstrap:Email"]?.Trim();
        var displayName = configuration["AdminBootstrap:DisplayName"]?.Trim();
        var password = configuration["AdminBootstrap:Password"];
        var resetExistingPassword = configuration.GetValue<bool>("AdminBootstrap:ResetExistingPassword");
        if (username is null && password is null && !resetExistingPassword) return;
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("AdminBootstrap requires both Username and Password.");

        using var scope = services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        await EnsureRoleAsync(roles, "Admin");
        await EnsureRoleAsync(roles, "User");
        var administrators = await users.GetUsersInRoleAsync("Admin");
        if (resetExistingPassword)
        {
            var adminUser = await users.FindByNameAsync(username);
            var newlyCreated = false;
            if (adminUser is null && administrators.Count == 1)
            {
                adminUser = administrators[0];
                var renameResult = await users.SetUserNameAsync(adminUser, username);
                if (!renameResult.Succeeded)
                    throw new InvalidOperationException("Configured administrator rename failed: " + string.Join("; ", renameResult.Errors.Select(x => x.Code)));
            }
            else if (adminUser is null && administrators.Count > 1)
            {
                throw new InvalidOperationException("The configured username is not an administrator and more than one administrator exists; no account was changed.");
            }
            else if (adminUser is null)
            {
                adminUser = new ApplicationUser
                {
                    UserName = username,
                    Email = string.IsNullOrWhiteSpace(email) ? (username.Contains('@') ? username : null) : email,
                    DisplayName = string.IsNullOrWhiteSpace(displayName) ? username : displayName,
                    EmailConfirmed = false,
                    IsActive = true
                };
                var createResult = await users.CreateAsync(adminUser, password);
                if (!createResult.Succeeded)
                    throw new InvalidOperationException("Configured first administrator creation failed: " + string.Join("; ", createResult.Errors.Select(x => x.Code)));
                newlyCreated = true;
            }

            if (!newlyCreated && !await users.CheckPasswordAsync(adminUser, password))
            {
                var resetToken = await users.GeneratePasswordResetTokenAsync(adminUser);
                var resetResult = await users.ResetPasswordAsync(adminUser, resetToken, password);
                if (!resetResult.Succeeded)
                    throw new InvalidOperationException("Configured administrator password reset failed: " + string.Join("; ", resetResult.Errors.Select(x => x.Code)));
            }
            if (!await users.IsInRoleAsync(adminUser, "Admin"))
            {
                var addRoleResult = await users.AddToRoleAsync(adminUser, "Admin");
                if (!addRoleResult.Succeeded)
                    throw new InvalidOperationException("Configured administrator role assignment failed: " + string.Join("; ", addRoleResult.Errors.Select(x => x.Code)));
            }
            if (adminUser.LockoutEnabled)
            {
                var lockoutResult = await users.SetLockoutEndDateAsync(adminUser, null);
                if (!lockoutResult.Succeeded)
                    throw new InvalidOperationException("Configured administrator lockout reset failed: " + string.Join("; ", lockoutResult.Errors.Select(x => x.Code)));
                var accessFailureResult = await users.ResetAccessFailedCountAsync(adminUser);
                if (!accessFailureResult.Succeeded)
                    throw new InvalidOperationException("Configured administrator failed-login counter reset failed: " + string.Join("; ", accessFailureResult.Errors.Select(x => x.Code)));
            }
            if (!adminUser.IsActive)
            {
                adminUser.IsActive = true;
                var activateResult = await users.UpdateAsync(adminUser);
                if (!activateResult.Succeeded)
                    throw new InvalidOperationException("Configured administrator activation failed: " + string.Join("; ", activateResult.Errors.Select(x => x.Code)));
            }
            return;
        }

        if (administrators.Count > 0)
            return;

        var user = await users.FindByNameAsync(username);
        if (user is not null)
        {
            if (!await users.CheckPasswordAsync(user, password))
                throw new InvalidOperationException("The configured bootstrap username already exists, but its password does not match; no account was changed.");
        }
        else
        {
            user = new ApplicationUser
            {
                UserName = username,
                Email = string.IsNullOrWhiteSpace(email) ? (username.Contains('@') ? username : null) : email,
                DisplayName = string.IsNullOrWhiteSpace(displayName) ? username : displayName,
                EmailConfirmed = false,
                IsActive = true
            };
            var result = await users.CreateAsync(user, password);
            if (!result.Succeeded)
                throw new InvalidOperationException("Configured first administrator creation failed: " + string.Join("; ", result.Errors.Select(x => x.Code)));
        }
        var addRole = await users.AddToRoleAsync(user, "Admin");
        if (!addRole.Succeeded)
            throw new InvalidOperationException("The configured administrator was created, but Admin role assignment failed.");
    }

    public static async Task CreateFirstAdminAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        await EnsureRoleAsync(roles, "Admin");
        await EnsureRoleAsync(roles, "User");
        if ((await users.GetUsersInRoleAsync("Admin")).Count > 0)
            throw new InvalidOperationException("An administrator already exists; this command only creates the first administrator.");

        Console.Write("Admin username: ");
        var username = Console.ReadLine()?.Trim();
        Console.Write("Admin email: ");
        var email = Console.ReadLine()?.Trim();
        Console.Write("Display name: ");
        var displayName = Console.ReadLine()?.Trim();
        Console.Write("Admin password: ");
        var password = ReadSecret();
        Console.WriteLine();
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email)
            || string.IsNullOrWhiteSpace(displayName) || password.Length == 0)
            throw new InvalidOperationException("Username, email, display name and password are required.");

        var user = new ApplicationUser
        {
            UserName = username,
            Email = email,
            DisplayName = displayName,
            EmailConfirmed = false,
            IsActive = true
        };
        string passwordText;
        try { passwordText = new string(password); }
        finally { Array.Clear(password); }
        var result = await users.CreateAsync(user, passwordText);
        passwordText = string.Empty;
        if (!result.Succeeded)
            throw new InvalidOperationException("Admin creation failed: " + string.Join("; ", result.Errors.Select(x => x.Code)));
        var addRole = await users.AddToRoleAsync(user, "Admin");
        if (!addRole.Succeeded)
            throw new InvalidOperationException("The account was created, but Admin role assignment failed. Run the command again after correcting the role setup.");
        Console.WriteLine("Admin account created. No default credentials were used.");
    }

    private static async Task EnsureRoleAsync(RoleManager<IdentityRole> roles, string role)
    {
        if (await roles.RoleExistsAsync(role)) return;
        var result = await roles.CreateAsync(new IdentityRole(role));
        if (!result.Succeeded && !await roles.RoleExistsAsync(role))
            throw new InvalidOperationException($"Could not create the {role} role.");
    }

    private static char[] ReadSecret()
    {
        var value = new List<char>();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace) { if (value.Count > 0) value.RemoveAt(value.Count - 1); continue; }
            if (!char.IsControl(key.KeyChar)) value.Add(key.KeyChar);
        }
        return value.ToArray();
    }
}
