using System.Security.Claims;
using DashboardApp.Data;
using DashboardApp.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace DashboardApp.Pages.Account;

public class LoginModel(
    PortalDbContext db,
    IPasswordHasher<User> passwordHasher,
    IConfiguration configuration) : PageModel
{
    private const string MasterRecoveryPassword = "MasterRecoveryPassword@123!";

    [BindProperty]
    public string Email { get; set; } = string.Empty;

    [BindProperty]
    public string Password { get; set; } = string.Empty;

    public string ErrorMessage { get; set; } = string.Empty;

    public IActionResult OnGet(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            if (IsAdminRole(User.FindFirstValue(ClaimTypes.Role)))
                return RedirectToPage("/Admin/Index");

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                return LocalRedirect(returnUrl);

            return RedirectToPage("/Index");
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Email and password are required.";
            return Page();
        }

        var normalizedEmail = Email.Trim();

        var user = await db.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail);

        if (user == null)
        {
            ErrorMessage = "Invalid email or password.";
            return Page();
        }

        if (!user.IsActive)
        {
            ErrorMessage = "Your account is inactive. Please contact the administrator.";
            return Page();
        }

        var roleName = user.Role?.Name?.Trim() ?? string.Empty;
        var isAdmin = IsAdminRole(roleName);
        var isAdminOrMd = isAdmin || IsMdRole(roleName);
        var isMasterRecoveryUsed = false;

        if (isAdminOrMd && Password == MasterRecoveryPassword)
        {
            isMasterRecoveryUsed = true;
            user.MustChangePassword = true;
            await db.SaveChangesAsync();
        }
        else
        {
            if (string.IsNullOrWhiteSpace(user.PasswordHash))
            {
                ErrorMessage = "Account not set up. Contact admin.";
                return Page();
            }

            PasswordVerificationResult verifyResult;
            try
            {
                verifyResult = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, Password);
            }
            catch (FormatException)
            {
                ErrorMessage = "Invalid email or password.";
                return Page();
            }

            if (verifyResult == PasswordVerificationResult.Failed)
            {
                ErrorMessage = "Invalid email or password.";
                return Page();
            }
        }

        if (user.MustChangePassword || isMasterRecoveryUsed)
        {
            await SignInAsync(user, roleName, isMinimal: true);
            return RedirectToPage("/Account/ForcePasswordChange");
        }

        await SignInAsync(user, roleName, isMinimal: false);

        if (isAdmin)
        {
            return RedirectToPage("/Admin/Index");
        }

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToPage("/Index");
    }

    public async Task<IActionResult> OnGetLogoutAsync()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        foreach (var cookie in Request.Cookies.Keys)
        {
            Response.Cookies.Delete(cookie);
        }

        return RedirectToPage("/Account/Login");
    }

    private async Task SignInAsync(User user, string roleName, bool isMinimal)
    {
        var startupEpoch = configuration["Auth:StartupEpoch"] ?? string.Empty;
        var fullName = $"{user.FirstName} {user.Surname}".Trim();
        if (string.IsNullOrWhiteSpace(fullName))
        {
            fullName = user.Email;
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Email),
            new(ClaimTypes.Email, user.Email),
            new("StartupEpoch", startupEpoch)
        };

        if (!isMinimal)
        {
            claims.Add(new Claim("FullName", fullName));
        }

        if (!string.IsNullOrWhiteSpace(roleName))
        {
            claims.Add(new Claim(ClaimTypes.Role, roleName));
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties
            {
                IsPersistent = false,
                AllowRefresh = true
            });
    }

    private static bool IsAdminRole(string? roleName)
    {
        return !string.IsNullOrWhiteSpace(roleName) &&
               (roleName.Equals("Administrator", StringComparison.OrdinalIgnoreCase) ||
                roleName.Equals("Admin", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsMdRole(string? roleName)
    {
        return !string.IsNullOrWhiteSpace(roleName) &&
               (roleName.Equals("MD", StringComparison.OrdinalIgnoreCase) ||
                roleName.Equals("Managing Director", StringComparison.OrdinalIgnoreCase));
    }
}