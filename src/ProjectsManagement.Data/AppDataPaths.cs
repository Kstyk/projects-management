namespace ProjectsManagement.Data;

/// <summary>
/// Where the app keeps its data. Lives in the roaming AppData folder, outside the install folder,
/// so updates and reinstalls never touch the database.
/// </summary>
public static class AppDataPaths
{
    /// <summary>Set this environment variable to use a different folder, e.g. a scratch database while developing.</summary>
    public const string OverrideVariable = "PROJECTS_MANAGEMENT_DATA";

    public static string DataFolder { get; } =
        Environment.GetEnvironmentVariable(OverrideVariable) is { Length: > 0 } custom
            ? Path.GetFullPath(custom)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ProjectsManagement");

    public static string DatabaseFile => Path.Combine(DataFolder, "projects.db");

    public static string ConnectionString => $"Data Source={DatabaseFile}";

    public static void EnsureDataFolderExists() => Directory.CreateDirectory(DataFolder);
}
