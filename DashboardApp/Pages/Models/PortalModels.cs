namespace DashboardApp.Models;

public class Role
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public List<User> Users { get; set; } = [];
}

public class User
{
    public int Id { get; set; }

    public string FirstName { get; set; } = string.Empty;

    public string Surname { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public int RoleId { get; set; }

    public bool IsActive { get; set; } = true;

    public bool MustChangePassword { get; set; }

    public DateTime? PasswordChangedAt { get; set; }

    public Role Role { get; set; } = null!;

    public List<UserSystemAccess> SystemAccess { get; set; } = [];
}

public class SystemApp
{
    public int Id { get; set; }

    public string Slug { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Department { get; set; } = string.Empty;

    public string AppUrl { get; set; } = string.Empty;

    public string? Description { get; set; }

    public List<UserSystemAccess> UserAccess { get; set; } = [];
}

public class UserSystemAccess
{
    public int UserId { get; set; }

    public User User { get; set; } = null!;

    public int SystemId { get; set; }

    public SystemApp System { get; set; } = null!;
}