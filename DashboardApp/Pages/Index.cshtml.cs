using DashboardApp.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace DashboardApp.Pages;

public class IndexModel(PortalDbContext db) : PageModel
{
    // ================= USER INFORMATION =================

    public string CurrentUserName { get; set; } = "Guest";

    public string CurrentUserRole { get; set; } = "User";

    // ================= DASHBOARD DATA =================

    public List<DashboardSystemItem> AccessibleSystems { get; set; } = [];

    public List<string> Departments { get; set; } = [];

    public string AccessMessage { get; set; } = "";


    // ================= LOAD DASHBOARD =================

    public async Task OnGetAsync()
    {
        var email =
            User.FindFirst(ClaimTypes.Email)?.Value
            ?? User.Identity?.Name;

        var userIdClaim =
            User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(userIdClaim))
        {
            AccessMessage = "Unable to identify the current user.";
            return;
        }

        var normalizedEmail = email?.Trim();
        var hasUserId = int.TryParse(userIdClaim, out var parsedUserId);

        var user = await db.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .Include(u => u.SystemAccess)
                .ThenInclude(sa => sa.System)
            .FirstOrDefaultAsync(u =>
                (hasUserId && u.Id == parsedUserId) ||
                (!string.IsNullOrWhiteSpace(normalizedEmail) && u.Email == normalizedEmail));

        if (user == null)
        {
            AccessMessage = "User account not found.";
            return;
        }

        if (!user.IsActive)
        {
            AccessMessage = "Your account is inactive. Contact your administrator.";
            return;
        }

        CurrentUserName = user.FullName;
        CurrentUserRole = user.Role?.Name ?? "User";

        // Admin sees all registered systems; all other users see only explicitly assigned systems.
        if (IsAdminRole(CurrentUserRole))
        {
            AccessibleSystems = await db.Systems
                .AsNoTracking()
                .Select(s => new DashboardSystemItem
                {
                    Name = s.Name,
                    Department = s.Department,
                    Description = s.Description ?? "",
                    AppUrl = s.AppUrl,
                })
                .OrderBy(s => s.Department)
                .ThenBy(s => s.Name)
                .ToListAsync();
        }
        else
        {
            AccessibleSystems = user.SystemAccess
                .Where(sa => sa.System != null)
                .Select(sa => new DashboardSystemItem
                {
                    Name = sa.System!.Name,
                    Department = sa.System.Department,
                    Description = sa.System.Description ?? "",
                    AppUrl = sa.System.AppUrl,
                })
                .OrderBy(s => s.Department)
                .ThenBy(s => s.Name)
                .ToList();
        }

        Departments = AccessibleSystems
            .Select(s => s.Department)
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Distinct()
            .OrderBy(d => d)
            .ToList();

        if (!AccessibleSystems.Any())
        {
            AccessMessage =
                "You currently have no systems assigned. Please contact your administrator.";
        }
    }

    private static bool IsAdminRole(string? roleName)
    {
        return !string.IsNullOrWhiteSpace(roleName) &&
               roleName.Equals("Admin", StringComparison.OrdinalIgnoreCase);
    }
}


// ================= DASHBOARD SYSTEM MODEL =================

public class DashboardSystemItem
{
    public string Name { get; set; } = "";

    public string Department { get; set; } = "";

    public string Description { get; set; } = "";

    public string AppUrl { get; set; } = "";
}