using Microsoft.EntityFrameworkCore;
using ProjectsManagement.Core.Projects;

namespace ProjectsManagement.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Project> Projects => Set<Project>();

    public DbSet<ProjectCommand> Commands => Set<ProjectCommand>();

    public DbSet<AppSetting> Settings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Project>(project =>
        {
            project.Property(p => p.Name).HasMaxLength(200);
            project.Property(p => p.Path).HasMaxLength(1024);

            // Windows paths are case-insensitive, so the uniqueness check must be too.
            project.Property(p => p.Path).UseCollation("NOCASE");
            project.HasIndex(p => p.Path).IsUnique();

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
