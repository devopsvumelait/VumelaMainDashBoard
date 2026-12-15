
using DashboardApp.Data;
using DashboardApp.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Generate a new session epoch on every app start so prior cookies are rejected
var startupEpoch = Guid.NewGuid().ToString("N");
builder.Configuration["Auth:StartupEpoch"] = startupEpoch;

// ==========================================
// SERVICES
// ==========================================

builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/");
    options.Conventions.AllowAnonymousToFolder("/Account");
});

builder.Services.AddDbContext<PortalDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

// Authentication: 30-minute idle timeout + invalidation on app restart
builder.Services.AddAuthentication(
    CookieAuthenticationDefaults.AuthenticationScheme
)
.AddCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    options.SlidingExpiration = true;

    options.Events.OnValidatePrincipal = context =>
    {
        var currentEpoch = context.HttpContext.RequestServices
            .GetRequiredService<IConfiguration>()["Auth:StartupEpoch"];

        var cookieEpoch = context.Principal?.FindFirst("StartupEpoch")?.Value;

        if (string.IsNullOrEmpty(currentEpoch) || cookieEpoch != currentEpoch)
        {
            context.RejectPrincipal();
            return context.HttpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme);
        }

        return Task.CompletedTask;
    };
});

builder.Services.AddAuthorization();

var app = builder.Build();

// ==========================================
// DATABASE MIGRATION AND SEEDING
// ==========================================

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<PortalDbContext>();

    db.Database.Migrate();

    var passwordHasher = scope.ServiceProvider
        .GetRequiredService<IPasswordHasher<User>>();

    // 1. CREATE ROLES
    string[] defaultRoles = ["Admin", "User", "Finance", "Network Manager"];

    foreach (var roleName in defaultRoles)
    {
        if (!db.Roles.Any(r => r.Name == roleName))
        {
            db.Roles.Add(new Role { Name = roleName });
        }
    }

    db.SaveChanges();

    var adminRole = db.Roles.First(r => r.Name == "Admin");

    // 2. REMOVE STALE NETWORK SYSTEM & REGISTER SYSTEMS
    var staleNetworkSystem = db.Systems
        .FirstOrDefault(s => s.Slug == "network-operations");

    if (staleNetworkSystem != null)
    {
        var staleAccess = db.UserSystemAccess
            .Where(a => a.SystemId == staleNetworkSystem.Id);

        db.UserSystemAccess.RemoveRange(staleAccess);
        db.Systems.Remove(staleNetworkSystem);
        db.SaveChanges();
    }

    // 3. REGISTER PROCUREMENT SYSTEM
    var procurement = db.Systems.FirstOrDefault(s => s.Slug == "procurement");

    if (procurement == null)
    {
        procurement = new SystemApp
        {
            Slug = "procurement",
            Name = "Procurement",
            Department = "Finance",
            Description = "Purchase orders, supplier quotes, and approvals.",
            AppUrl = "https://procurement.example.com"
        };

        db.Systems.Add(procurement);
        db.SaveChanges();
    }

    // 4. REGISTER ON-SITE CALL TRACKER
    var callTracker = db.Systems.FirstOrDefault(s => s.Slug == "onsite-call-tracker");

    if (callTracker == null)
    {
        callTracker = new SystemApp
        {
            Slug = "onsite-call-tracker",
            Name = "On-Site Call Tracker",
            Department = "Operations",
            Description = "Field technician dispatches, call logs, and SLA status.",
            AppUrl = "https://calls.example.com"
        };

        db.Systems.Add(callTracker);
        db.SaveChanges();
    }

    // 5. CREATE ADMINISTRATOR
    var demoUser = db.Users.FirstOrDefault(
        u => u.Email == "admin@dashboardapp.local");

    if (demoUser == null)
    {
        demoUser = new User
        {
            Email = "admin@dashboardapp.local",
            FullName = "Admin User",
            RoleId = adminRole.Id,
            IsActive = true
        };

        demoUser.PasswordHash = passwordHasher.HashPassword(
            demoUser, "Temp@123");

        db.Users.Add(demoUser);
        db.SaveChanges();
    }
    else
    {
        var updated = false;

        if (!demoUser.IsActive)
        {
            demoUser.IsActive = true;
            updated = true;
        }

        if (string.IsNullOrWhiteSpace(demoUser.PasswordHash) ||
            !demoUser.PasswordHash.StartsWith("AQAAAA"))
        {
            demoUser.PasswordHash = passwordHasher.HashPassword(
                demoUser, "Temp@123");

            updated = true;
        }

        if (updated)
        {
            db.SaveChanges();
        }
    }

    // 6. REPAIR ANY INVALID HASHES
    var repairedAnyUser = false;

    foreach (var existingUser in db.Users.ToList())
    {
        if (string.IsNullOrWhiteSpace(existingUser.PasswordHash) ||
            !existingUser.PasswordHash.StartsWith("AQAAAA"))
        {
            existingUser.PasswordHash = passwordHasher.HashPassword(
                existingUser, "Temp@123");

            repairedAnyUser = true;
        }
    }

    if (repairedAnyUser)
    {
        db.SaveChanges();
    }

    // 7. ASSIGN SYSTEMS BY ROLE
    SystemApp[] allSeededSystems = [procurement, callTracker];

    foreach (var sys in allSeededSystems)
    {
        if (!db.UserSystemAccess.Any(
            x => x.UserId == demoUser.Id && x.SystemId == sys.Id))
        {
            db.UserSystemAccess.Add(new UserSystemAccess
            {
                UserId = demoUser.Id,
                SystemId = sys.Id
            });
        }
    }

    var networkRoleUsers = db.Users
        .Include(u => u.Role)
        .Where(u => u.Role != null &&
                    (u.Role.Name == "Network Manager" ||
                     u.Role.Name.Contains("Network")))
        .ToList();

    foreach (var netUser in networkRoleUsers)
    {
        if (!db.UserSystemAccess.Any(
            x => x.UserId == netUser.Id && x.SystemId == callTracker.Id))
        {
            db.UserSystemAccess.Add(new UserSystemAccess
            {
                UserId = netUser.Id,
                SystemId = callTracker.Id
            });
        }
    }

    var financeRoleUsers = db.Users
        .Include(u => u.Role)
        .Where(u => u.Role != null &&
                    (u.Role.Name == "Finance" ||
                     u.Role.Name.Contains("Finance")))
        .ToList();

    foreach (var finUser in financeRoleUsers)
    {
        if (!db.UserSystemAccess.Any(
            x => x.UserId == finUser.Id && x.SystemId == procurement.Id))
        {
            db.UserSystemAccess.Add(new UserSystemAccess
            {
                UserId = finUser.Id,
                SystemId = procurement.Id
            });
        }
    }

    db.SaveChanges();
}

// ==========================================
// HTTP REQUEST PIPELINE
// ==========================================

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();

app.Run();
