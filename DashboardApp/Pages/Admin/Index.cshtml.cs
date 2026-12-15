using System.Security.Claims;
using DashboardApp.Data;
using DashboardApp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace DashboardApp.Pages.Admin;

[Authorize(Roles = "Admin,Administrator")]
public class IndexModel(
    PortalDbContext db,
    IPasswordHasher<User> passwordHasher) : PageModel
{
    public const string DefaultTemporaryPassword = "Temp@123!";

    public string AdminName { get; set; } = "Administrator";

    public List<User> Users { get; set; } = [];
    public List<Role> Roles { get; set; } = [];
    public List<SystemApp> Systems { get; set; } = [];

    [BindProperty(SupportsGet = true)]
    public string? SearchTerm { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? RoleFilter { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? StatusFilter { get; set; }

    [BindProperty]
    public string NewFirstName { get; set; } = string.Empty;

    [BindProperty]
    public string NewSurname { get; set; } = string.Empty;

    [BindProperty]
    public string NewEmail { get; set; } = string.Empty;

    [BindProperty]
    public int NewRoleId { get; set; }

    [BindProperty]
    public List<int> SelectedSystemIds { get; set; } = [];

    [BindProperty]
    public int ResetUserId { get; set; }

    [BindProperty]
    public string? TempPassword { get; set; }

    [BindProperty]
    public string NewRoleName { get; set; } = string.Empty;

    [BindProperty]
    public string NewSystemName { get; set; } = string.Empty;

    [BindProperty]
    public string NewSystemSlug { get; set; } = string.Empty;

    [BindProperty]
    public string NewSystemDepartment { get; set; } = string.Empty;

    [BindProperty]
    public string NewSystemAppUrl { get; set; } = string.Empty;

    [BindProperty]
    public string? NewSystemDescription { get; set; }

    [TempData]
    public string? Success { get; set; }

    [TempData]
    public string? Error { get; set; }

    public async Task OnGetAsync()
    {
        await LoadAdminDataAsync();
    }

    // CREATE USER
    public async Task<IActionResult> OnPostCreateUserAsync()
    {
        var firstName = NewFirstName.Trim();
        var surname = NewSurname.Trim();
        var email = NewEmail.Trim();

        if (string.IsNullOrWhiteSpace(firstName) ||
            string.IsNullOrWhiteSpace(surname) ||
            string.IsNullOrWhiteSpace(email))
        {
            Error = "First name, surname, and email are required.";
            return RedirectToPage();
        }

        if (await db.Users.AnyAsync(u => u.Email == email))
        {
            Error = $"A user with email '{email}' already exists.";
            return RedirectToPage();
        }

        var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == NewRoleId);

        if (role == null)
        {
            Error = "Please select a valid role.";
            return RedirectToPage();
        }

        var user = new User
        {
            FirstName = firstName,
            Surname = surname,
            FullName = $"{firstName} {surname}".Trim(),
            Email = email,
            RoleId = role.Id,
            IsActive = true,
            MustChangePassword = true
        };

        user.PasswordHash = passwordHasher.HashPassword(
            user,
            DefaultTemporaryPassword);

        db.Users.Add(user);
        await db.SaveChangesAsync();

        await SyncUserSystemAccessAsync(user.Id, SelectedSystemIds);

        Success = $"Created user '{user.FullName}' with temporary password '{DefaultTemporaryPassword}'. They must create a new password on first sign-in.";

        return RedirectToPage();
    }

    // UPDATE USER
    public async Task<IActionResult> OnPostUpdateUserAsync(
        int id,
        string firstName,
        string surname,
        string email,
        bool isActive,
        int roleId,
        List<int> systemIds)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id);

        if (user == null)
        {
            Error = "User not found.";
            return RedirectToPage();
        }

        var trimmedFirst = firstName.Trim();
        var trimmedSurname = surname.Trim();
        var trimmedEmail = email.Trim();

        if (string.IsNullOrWhiteSpace(trimmedFirst) ||
            string.IsNullOrWhiteSpace(trimmedSurname) ||
            string.IsNullOrWhiteSpace(trimmedEmail))
        {
            Error = "First name, surname, and email are required.";
            return RedirectToPage();
        }

        if (await db.Users.AnyAsync(u => u.Email == trimmedEmail && u.Id != id))
        {
            Error = $"Another user already uses email '{trimmedEmail}'.";
            return RedirectToPage();
        }

        if (!await db.Roles.AnyAsync(r => r.Id == roleId))
        {
            Error = "Please select a valid role.";
            return RedirectToPage();
        }

        user.FirstName = trimmedFirst;
        user.Surname = trimmedSurname;
        user.FullName = $"{trimmedFirst} {trimmedSurname}".Trim();
        user.Email = trimmedEmail;
        user.IsActive = isActive;
        user.RoleId = roleId;

        await SyncUserSystemAccessAsync(id, systemIds);

        await db.SaveChangesAsync();

        Success = $"Updated user '{user.FullName}'.";

        return RedirectToPage();
    }

    // RESET PASSWORD
    public async Task<IActionResult> OnPostResetPasswordAsync()
    {
        var user = await db.Users.FirstOrDefaultAsync(
            u => u.Id == ResetUserId);

        if (user == null)
        {
            Error = "User not found.";
            return RedirectToPage();
        }

        var tempPassword = string.IsNullOrWhiteSpace(TempPassword)
            ? DefaultTemporaryPassword
            : TempPassword.Trim();

        user.PasswordHash = passwordHasher.HashPassword(
            user,
            tempPassword);

        user.MustChangePassword = true;

        await db.SaveChangesAsync();

        Success = $"Password reset for '{user.Email}'. They must create a new password when signing in.";

        return RedirectToPage();
    }

    // CREATE ROLE
    public async Task<IActionResult> OnPostCreateRoleAsync()
    {
        var name = NewRoleName.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            Error = "Role name is required.";
            return RedirectToPage();
        }

        if (await db.Roles.AnyAsync(r => r.Name == name))
        {
            Error = $"Role '{name}' already exists.";
            return RedirectToPage();
        }

        db.Roles.Add(new Role { Name = name });

        await db.SaveChangesAsync();

        Success = $"Created role '{name}'.";

        return RedirectToPage();
    }

    // CREATE SYSTEM
    public async Task<IActionResult> OnPostCreateSystemAsync()
    {
        var name = NewSystemName.Trim();
        var slug = NewSystemSlug.Trim().ToLowerInvariant();
        var department = NewSystemDepartment.Trim();
        var appUrl = NewSystemAppUrl.Trim();

        if (string.IsNullOrWhiteSpace(name) ||
            string.IsNullOrWhiteSpace(slug) ||
            string.IsNullOrWhiteSpace(department) ||
            string.IsNullOrWhiteSpace(appUrl))
        {
            Error = "System name, slug, department, and application URL are required.";
            return RedirectToPage();
        }

        db.Systems.Add(new SystemApp
        {
            Name = name,
            Slug = slug,
            Department = department,
            AppUrl = appUrl,
            Description = string.IsNullOrWhiteSpace(NewSystemDescription)
                ? null
                : NewSystemDescription.Trim()
        });

        await db.SaveChangesAsync();

        Success = $"Registered system '{name}'.";

        return RedirectToPage();
    }

    // SYNCHRONISE USER SYSTEM ACCESS
    private async Task SyncUserSystemAccessAsync(
        int userId,
        List<int> systemIds)
    {
        var existingAccess = await db.UserSystemAccess
            .Where(a => a.UserId == userId)
            .ToListAsync();

        db.UserSystemAccess.RemoveRange(existingAccess);

        var distinctIds = systemIds.Distinct().ToList();

        if (distinctIds.Count > 0)
        {
            var validIds = await db.Systems
                .Where(s => distinctIds.Contains(s.Id))
                .Select(s => s.Id)
                .ToListAsync();

            foreach (var systemId in validIds)
            {
                db.UserSystemAccess.Add(new UserSystemAccess
                {
                    UserId = userId,
                    SystemId = systemId
                });
            }
        }

        await db.SaveChangesAsync();
    }

    // LOAD ADMIN DATA
    private async Task LoadAdminDataAsync()
    {
        AdminName = User.FindFirstValue("FullName")
            ?? User.Identity?.Name
            ?? "Administrator";

        Roles = await db.Roles
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .ToListAsync();

        Systems = await db.Systems
            .AsNoTracking()
            .Include(s => s.UserAccess)
            .OrderBy(s => s.Department)
            .ThenBy(s => s.Name)
            .ToListAsync();

        var query = db.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .Include(u => u.SystemAccess)
                .ThenInclude(sa => sa.System)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(SearchTerm))
        {
            var term = SearchTerm.Trim();

            query = query.Where(u =>
                u.Id.ToString() == term ||
                u.FirstName.Contains(term) ||
                u.Surname.Contains(term) ||
                u.FullName.Contains(term) ||
                u.Email.Contains(term));
        }

        if (RoleFilter.HasValue && RoleFilter.Value > 0)
        {
            query = query.Where(u => u.RoleId == RoleFilter.Value);
        }

        if (!string.IsNullOrWhiteSpace(StatusFilter))
        {
            if (StatusFilter.Equals(
                "Active",
                StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(u => u.IsActive);
            }
            else if (StatusFilter.Equals(
                "Inactive",
                StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(u => !u.IsActive);
            }
        }

        Users = await query
            .OrderBy(u => u.FirstName)
            .ThenBy(u => u.Surname)
            .ToListAsync();
    }
}