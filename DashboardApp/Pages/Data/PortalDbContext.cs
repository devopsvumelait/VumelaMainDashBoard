using DashboardApp.Models;
using Microsoft.EntityFrameworkCore;

namespace DashboardApp.Data;

public class PortalDbContext(DbContextOptions<PortalDbContext> options)
    : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<SystemApp> Systems => Set<SystemApp>();

    public DbSet<UserSystemAccess> UserSystemAccess =>
        Set<UserSystemAccess>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>()
            .HasOne(u => u.Role)
            .WithMany(r => r.Users)
            .HasForeignKey(u => u.RoleId);

        modelBuilder.Entity<UserSystemAccess>()
            .HasKey(x => new { x.UserId, x.SystemId });

        modelBuilder.Entity<UserSystemAccess>()
            .HasOne(x => x.User)
            .WithMany(u => u.SystemAccess)
            .HasForeignKey(x => x.UserId);

        modelBuilder.Entity<UserSystemAccess>()
            .HasOne(x => x.System)
            .WithMany(s => s.UserAccess)
            .HasForeignKey(x => x.SystemId);

        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.Entity<SystemApp>()
            .HasIndex(s => s.Slug)
            .IsUnique();
    }
}