namespace ProjectsManagement.Core.Projects;

/// <summary>
/// Every project gets a "line", like a metro line: a short code (SHP, API) and a colour,
/// shown wherever the project appears (projects, ports, windows). Both are generated
/// from the project and can be changed by the user.
/// </summary>
public static class ProjectLine
{
    /// <summary>
    /// Line colours, chosen to read with white text in light and dark themes and to stay
    /// apart from typical Windows accent colours. Order matters: indexes are stored.
    /// </summary>
    public static IReadOnlyList<string> Palette { get; } =
    [
        "#1F8A70", // green
        "#2E6FD8", // blue
        "#B8327A", // magenta
        "#8A6A12", // ochre
        "#6E4FD0", // violet
        "#0E7C86", // teal
        "#A23B3B", // brick
        "#4D7C0F", // olive
    ];

    public const int MaxCodeLength = 4;

    /// <summary>
    /// A 3-letter code from the name: an acronym already in it ("Payments API" → API),
    /// otherwise the first letter and the next two consonants ("Shop frontend" → SHP).
    /// </summary>
    public static string CodeFor(string name)
    {
        var words = name.Split([' ', '-', '_', '.'], StringSplitOptions.RemoveEmptyEntries);

        var acronym = words.FirstOrDefault(word => word.Length is >= 2 and <= MaxCodeLength && word.All(char.IsUpper));
        if (acronym is not null)
        {
            return acronym;
        }

        var letters = new string(name.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        if (letters.Length <= 3)
        {
            return letters.Length == 0 ? "?" : letters;
        }

        var consonants = letters.Skip(1).Where(letter => !"AEIOUY".Contains(letter)).Take(2);
        var code = letters[0] + new string(consonants.ToArray());

        return code.Length == 3 ? code : letters[..3];
    }

    /// <summary>Spreads projects over the palette in the order they were added.</summary>
    public static int DefaultColorIndex(int projectId) => Math.Abs(projectId - 1) % Palette.Count;
}
