namespace ProjectsManagement.Core.Projects;

/// <summary>A framework or language a project is built with, shown as a small logo.</summary>
/// <param name="Slug">Simple Icons name of the logo, e.g. <c>react</c>; also the id stored on the project.</param>
/// <param name="Color">
/// Brand colour (a lighter shade from the same logo where the main one is too dark for the dark theme),
/// or <c>null</c> for black logos, which take the text colour instead.
/// </param>
public sealed record ProjectTechnology(string Slug, string Name, string? Color)
{
    /// <summary>Every known technology, most specific first: frameworks before the languages under them.</summary>
    public static readonly IReadOnlyList<ProjectTechnology> All =
    [
        new("nextdotjs", "Next.js", null),
        new("nuxt", "Nuxt", "#00DC82"),
        new("react", "React", "#61DAFB"),
        new("vuedotjs", "Vue.js", "#4FC08D"),
        new("angular", "Angular", "#DD0031"),
        new("svelte", "Svelte", "#FF3E00"),
        new("electron", "Electron", "#47848F"),
        new("nestjs", "NestJS", "#E0234E"),
        new("express", "Express", null),
        new("django", "Django", "#44B78B"),
        new("flask", "Flask", "#3BABC3"),
        new("fastapi", "FastAPI", "#009688"),
        new("laravel", "Laravel", "#FF2D20"),
        new("rubyonrails", "Ruby on Rails", "#D30001"),
        new("spring", "Spring", "#6DB33F"),
        new("flutter", "Flutter", "#54C5F8"),
        new("dotnet", ".NET", "#9B80F0"),
        new("typescript", "TypeScript", "#3178C6"),
        new("nodedotjs", "Node.js", "#5FA04E"),
        new("python", "Python", "#4B8BBE"),
        new("rust", "Rust", null),
        new("go", "Go", "#00ADD8"),
        new("php", "PHP", "#777BB4"),
        new("ruby", "Ruby", "#CC342D"),
        new("dart", "Dart", "#0175C2"),
        new("kotlin", "Kotlin", "#7F52FF"),
        new("openjdk", "Java", null),
        new("docker", "Docker", "#2496ED"),
    ];

    private static readonly Dictionary<string, ProjectTechnology> BySlug = All.ToDictionary(technology => technology.Slug);

    /// <summary>Known technologies for the stored slugs, in the order of <see cref="All"/>; unknown slugs are skipped.</summary>
    public static IReadOnlyList<ProjectTechnology> FromSlugs(IEnumerable<string> slugs) =>
        slugs.Select(slug => BySlug.GetValueOrDefault(slug)).OfType<ProjectTechnology>().ToList();
}
