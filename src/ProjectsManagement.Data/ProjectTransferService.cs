using System.Text.Json;
using System.Text.Json.Serialization;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Shells;

namespace ProjectsManagement.Data;

public sealed record ImportResult(int Added, int Skipped);

/// <summary>The export file was written by a newer version of the app and may contain data this version does not understand.</summary>
public sealed class UnsupportedExportFormatException(int formatVersion)
    : Exception($"Export format {formatVersion} is newer than this version of the app supports.")
{
    public int FormatVersion => formatVersion;
}

/// <summary>
/// Exports projects to a JSON file and imports them back, so another computer can reuse the same list.
/// </summary>
/// <remarks>
/// The JSON shape is a public contract (people may edit these files by hand),
/// so it uses dedicated DTOs instead of serializing the entities directly.
/// </remarks>
public sealed class ProjectTransferService(ProjectRepository repository)
{
    public const int CurrentFormatVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    public async Task ExportAsync(Stream destination)
    {
        var projects = await repository.GetAllAsync();
        await JsonSerializer.SerializeAsync(destination, ToExportFile(projects), JsonOptions);
    }

    /// <summary>
    /// Adds projects from the file. A project whose folder is already on the list is skipped,
    /// so importing the same file twice is harmless.
    /// </summary>
    public async Task<ImportResult> ImportAsync(Stream source)
    {
        var file = await JsonSerializer.DeserializeAsync<ExportFile>(source, JsonOptions)
            ?? throw new InvalidDataException("The file is empty.");

        if (file.FormatVersion > CurrentFormatVersion)
        {
            throw new UnsupportedExportFormatException(file.FormatVersion);
        }

        var existingPaths = await repository.GetAllPathsAsync();
        var toAdd = new List<Project>();
        var skipped = 0;

        foreach (var exported in file.Projects)
        {
            if (string.IsNullOrWhiteSpace(exported.Name) || string.IsNullOrWhiteSpace(exported.Path))
            {
                skipped++;
                continue;
            }

            var path = ProjectRepository.NormalizePath(exported.Path);
            if (!existingPaths.Add(path))
            {
                skipped++;
                continue;
            }

            toAdd.Add(FromExport(exported, path));
        }

        await repository.AddRangeAsync(toAdd);
        return new ImportResult(toAdd.Count, skipped);
    }

    public static ExportFile ToExportFile(IEnumerable<Project> projects) => new()
    {
        FormatVersion = CurrentFormatVersion,
        ExportedAtUtc = DateTime.UtcNow,
        Projects = projects.Select(project => new ExportedProject
        {
            Name = project.Name,
            Path = project.Path,
            Tags = project.Tags,
            Notes = project.Notes,
            IsFavorite = project.IsFavorite,
            DefaultShell = project.DefaultShell,
            Code = project.Code,
            ColorIndex = project.ColorIndex,
            Port = project.Port,
            MemoryLimitMegabytes = project.MemoryLimitMegabytes,
            CpuLimitPercent = project.CpuLimitPercent,
            Commands = project.Commands.Select(command => new ExportedCommand
            {
                Name = command.Name,
                CommandText = command.CommandText,
                Shell = command.Shell,
                WorkingDirectory = command.WorkingDirectory,
            }).ToList(),
        }).ToList(),
    };

    private static Project FromExport(ExportedProject exported, string path) => new()
    {
        Name = exported.Name.Trim(),
        Path = path,
        Tags = exported.Tags ?? [],
        Notes = exported.Notes,
        IsFavorite = exported.IsFavorite,
        DefaultShell = exported.DefaultShell,
        Code = exported.Code,
        ColorIndex = exported.ColorIndex,
        Port = exported.Port,
        MemoryLimitMegabytes = exported.MemoryLimitMegabytes,
        CpuLimitPercent = exported.CpuLimitPercent,
        Commands = (exported.Commands ?? [])
            .Where(command => !string.IsNullOrWhiteSpace(command.Name) && !string.IsNullOrWhiteSpace(command.CommandText))
            .Select((command, index) => new ProjectCommand
            {
                Name = command.Name.Trim(),
                CommandText = command.CommandText,
                Shell = command.Shell,
                WorkingDirectory = command.WorkingDirectory,
                SortOrder = index,
            })
            .ToList(),
    };

    public sealed class ExportFile
    {
        public int FormatVersion { get; init; }

        public DateTime ExportedAtUtc { get; init; }

        public List<ExportedProject> Projects { get; init; } = [];
    }

    public sealed class ExportedProject
    {
        public string Name { get; init; } = "";

        public string Path { get; init; } = "";

        public List<string>? Tags { get; init; }

        public string? Notes { get; init; }

        public bool IsFavorite { get; init; }

        public ShellKind DefaultShell { get; init; } = ShellKind.WindowsTerminal;

        public string? Code { get; init; }

        public int? ColorIndex { get; init; }

        public int? Port { get; init; }

        public int? MemoryLimitMegabytes { get; init; }

        public int? CpuLimitPercent { get; init; }

        public List<ExportedCommand>? Commands { get; init; }
    }

    public sealed class ExportedCommand
    {
        public string Name { get; init; } = "";

        public string CommandText { get; init; } = "";

        public ShellKind Shell { get; init; } = ShellKind.PowerShell;

        public string? WorkingDirectory { get; init; }
    }
}
