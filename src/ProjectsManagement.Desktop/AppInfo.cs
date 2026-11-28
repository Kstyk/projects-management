using System.Reflection;

namespace ProjectsManagement.Desktop;

public static class AppInfo
{
    public const string Name = "Projects Management";

    /// <summary>
    /// GitHub repository that hosts the releases. Velopack downloads updates from its Releases page.
    /// Change this when you fork the project.
    /// </summary>
    public const string RepositoryUrl = "https://github.com/your-account/projects-management";

    public static string Version { get; } =
        Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            .Split('+')[0] // drop the "+commit-hash" suffix the SDK appends
        ?? "0.0.0";
}
