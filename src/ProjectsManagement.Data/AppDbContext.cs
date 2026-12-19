using Microsoft.EntityFrameworkCore;
using ProjectsManagement.Core.OpenWindows;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Resources;
using ProjectsManagement.Data.Remote;

namespace ProjectsManagement.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Project> Projects => Set<Project>();

    public DbSet<ProjectCommand> Commands => Set<ProjectCommand>();

    public DbSet<AppSetting> Settings => Set<AppSetting>();

    /// <summary>Devices allowed to control this computer (agent side).</summary>
    public DbSet<PairedDevice> PairedDevices => Set<PairedDevice>();

    /// <summary>Other computers this app controls (client side).</summary>
    public DbSet<RemoteMachine> RemoteMachines => Set<RemoteMachine>();

    /// <summary>Servers managed without an agent (client side).</summary>
    public DbSet<ServerConnection> Servers => Set<ServerConnection>();

    /// <summary>Names the user gave to windows.</summary>
    public DbSet<WindowName> WindowNames => Set<WindowName>();

    /// <summary>Rules that name windows by program and title.</summary>
    public DbSet<WindowNameRule> WindowNameRules => Set<WindowNameRule>();

    /// <summary>Priority and memory settings applied to programs when they start.</summary>
    public DbSet<ResourceRule> ResourceRules => Set<ResourceRule>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PairedDevice>(device =>
        {
            device.Property(d => d.Name).HasMaxLength(200);
            device.Property(d => d.TokenHash).HasMaxLength(64);
            device.HasIndex(d => d.TokenHash).IsUnique();
        });

        modelBuilder.Entity<RemoteMachine>(machine =>
        {
            machine.Property(m => m.Name).HasMaxLength(200);
            machine.Property(m => m.BaseUrl).HasMaxLength(500);
            machine.Property(m => m.CertificateThumbprint).HasMaxLength(64);
        });

        modelBuilder.Entity<ServerConnection>(server =>
        {
            server.ToTable("Servers");
            server.Property(s => s.Name).HasMaxLength(200);
            server.Property(s => s.HostName).HasMaxLength(255);
            server.Property(s => s.UserName).HasMaxLength(200);
            server.Property(s => s.Protocol).HasConversion<string>().HasMaxLength(20);
        });

        modelBuilder.Entity<Project>(project =>
        {
            project.Property(p => p.Name).HasMaxLength(200);
            project.Property(p => p.Code).HasMaxLength(ProjectLine.MaxCodeLength);
            project.Property(p => p.Path).HasMaxLength(1024);

            // Windows paths are case-insensitive, so the uniqueness check must be too.
            project.Property(p => p.Path).UseCollation("NOCASE");
            project.HasIndex(p => p.Path).IsUnique();

            // Computed when loading, never stored.
            project.Ignore(p => p.FolderExists);
            project.Ignore(p => p.Technologies);
            project.Ignore(p => p.Stack);

            // Stored as text so the database stays readable in any SQLite browser.
            project.Property(p => p.DefaultShell).HasConversion<string>().HasMaxLength(50);

            project.HasMany(p => p.Commands)
                .WithOne()
                .HasForeignKey(command => command.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProjectCommand>(command =>
        {
            command.ToTable("Commands");
            command.Property(c => c.Name).HasMaxLength(200);
            command.Property(c => c.Shell).HasConversion<string>().HasMaxLength(50);
        });

        modelBuilder.Entity<WindowName>(window =>
        {
            window.Property(w => w.MachineKey).HasMaxLength(100);
            window.Property(w => w.Name).HasMaxLength(200);
            window.HasIndex(w => new { w.MachineKey, w.Handle, w.ProcessId }).IsUnique();
        });

        modelBuilder.Entity<WindowNameRule>(rule =>
        {
            rule.Property(r => r.ProcessName).HasMaxLength(260);
            rule.Property(r => r.TitleContains).HasMaxLength(500);
            rule.Property(r => r.Name).HasMaxLength(200);
        });

        modelBuilder.Entity<ResourceRule>(rule =>
        {
            // Program names are case-insensitive on Windows, so one rule per program regardless of case.
            rule.Property(r => r.ProcessName).HasMaxLength(260).UseCollation("NOCASE");
            rule.HasIndex(r => r.ProcessName).IsUnique();

            // Stored as text so the database stays readable in any SQLite browser.
            rule.Property(r => r.Priority).HasConversion<string>().HasMaxLength(20);
            rule.Property(r => r.MemoryPriority).HasConversion<string>().HasMaxLength(20);
        });

        modelBuilder.Entity<AppSetting>(setting =>
        {
            setting.HasKey(s => s.Key);
            setting.Property(s => s.Key).HasMaxLength(100);
        });
    }
}

/// <summary>A single key/value pair in the Settings table.</summary>
public class AppSetting
{
    public required string Key { get; set; }

    public string? Value { get; set; }
}
