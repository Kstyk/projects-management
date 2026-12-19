using Microsoft.EntityFrameworkCore;
using ProjectsManagement.Core.Projects;

namespace ProjectsManagement.Data;

/// <summary>
/// All reads and writes of projects and their commands.
/// Each method uses its own short-lived <see cref="AppDbContext"/>, which is the recommended
/// pattern for desktop apps (no stale tracked entities lingering between screens).
/// </summary>
public sealed class ProjectRepository(IDbContextFactory<AppDbContext> contextFactory) : IProjectSource
{
    public async Task<List<Project>> GetAllAsync()
    {
        await using var db = await contextFactory.CreateDbContextAsync();

        var projects = await db.Projects
            .AsNoTracking()
            .Include(project => project.Commands)
            .ToListAsync();

        foreach (var project in projects)
        {
            project.Commands = [.. project.Commands.OrderBy(command => command.SortOrder).ThenBy(command => command.Id)];
            project.FolderExists = Directory.Exists(project.Path);
        }

        return projects
            .OrderByDescending(project => project.IsFavorite)
            .ThenBy(project => project.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<bool> PathExistsAsync(string path, int? exceptProjectId = null)
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        var normalized = NormalizePath(path);

        return await db.Projects.AnyAsync(project => project.Path == normalized && project.Id != exceptProjectId);
    }

    public async Task<HashSet<string>> GetAllPathsAsync()
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        var paths = await db.Projects.Select(project => project.Path).ToListAsync();

        return new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<Project> AddAsync(Project project)
    {
        await using var db = await contextFactory.CreateDbContextAsync();

        project.Path = NormalizePath(project.Path);
        db.Projects.Add(project);
        await db.SaveChangesAsync();

        return project;
    }

    public async Task AddRangeAsync(IEnumerable<Project> projects)
    {
        await using var db = await contextFactory.CreateDbContextAsync();

        foreach (var project in projects)
        {
            project.Path = NormalizePath(project.Path);
            db.Projects.Add(project);
        }

        await db.SaveChangesAsync();
    }

    /// <summary>Updates the project's own fields. Commands are saved separately.</summary>
    public async Task UpdateAsync(Project project)
    {
        await using var db = await contextFactory.CreateDbContextAsync();

        var stored = await db.Projects.SingleAsync(p => p.Id == project.Id);
        stored.Name = project.Name;
        stored.Path = NormalizePath(project.Path);
        stored.Tags = [.. project.Tags];
        stored.Notes = project.Notes;
        stored.IsFavorite = project.IsFavorite;
        stored.DefaultShell = project.DefaultShell;
        stored.Code = string.IsNullOrWhiteSpace(project.Code) ? null : project.Code.Trim().ToUpperInvariant();
        stored.ColorIndex = project.ColorIndex;
        stored.Port = project.Port;
        stored.MemoryLimitMegabytes = project.MemoryLimitMegabytes;
        stored.CpuLimitPercent = project.CpuLimitPercent;

        await db.SaveChangesAsync();
    }

    public async Task MarkOpenedAsync(int projectId)
    {
        await using var db = await contextFactory.CreateDbContextAsync();

        await db.Projects
            .Where(project => project.Id == projectId)
            .ExecuteUpdateAsync(update => update.SetProperty(project => project.LastOpenedAtUtc, DateTime.UtcNow));
    }

    public async Task DeleteAsync(int projectId)
    {
        await using var db = await contextFactory.CreateDbContextAsync();

        // Commands go with it thanks to the cascade delete configured in AppDbContext.
        await db.Projects.Where(project => project.Id == projectId).ExecuteDeleteAsync();
    }

    public async Task<ProjectCommand> SaveCommandAsync(ProjectCommand command)
    {
        await using var db = await contextFactory.CreateDbContextAsync();

        if (command.Id == 0)
        {
            var lastOrder = await db.Commands
                .Where(c => c.ProjectId == command.ProjectId)
                .MaxAsync(c => (int?)c.SortOrder) ?? -1;

            command.SortOrder = lastOrder + 1;
            db.Commands.Add(command);
        }
        else
        {
            db.Commands.Update(command);
        }

        await db.SaveChangesAsync();
        return command;
    }

    public async Task DeleteCommandAsync(int commandId)
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        await db.Commands.Where(command => command.Id == commandId).ExecuteDeleteAsync();
    }

    /// <summary>"D:\Code\app\" and "d:\code\app" are the same folder; store one canonical form.</summary>
    public static string NormalizePath(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim()));
}
