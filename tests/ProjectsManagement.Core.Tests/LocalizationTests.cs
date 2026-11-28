using System.Xml.Linq;

namespace ProjectsManagement.Core.Tests;

/// <summary>Catches a forgotten translation before a user sees an English text in a Polish UI.</summary>
public class LocalizationTests
{
    private static readonly string LocalizationFolder = Path.Combine(
        FindRepositoryRoot(), "src", "ProjectsManagement.Desktop", "Localization");

    public static TheoryData<string> TranslationFiles() =>
        [.. Directory.GetFiles(LocalizationFolder, "Strings.*.resx").Select(path => Path.GetFileName(path))];

    [Theory]
    [MemberData(nameof(TranslationFiles))]
    public void Translation_has_exactly_the_same_keys_as_English(string fileName)
    {
        var english = ReadKeys("Strings.resx");
        var translated = ReadKeys(fileName);

        Assert.Empty(english.Except(translated)); // missing translations
        Assert.Empty(translated.Except(english)); // leftovers of removed texts
    }

    [Theory]
    [MemberData(nameof(TranslationFiles))]
    public void Translation_keeps_the_same_placeholders(string fileName)
    {
        var english = ReadValues("Strings.resx");
        var translated = ReadValues(fileName);

        foreach (var (key, englishText) in english)
        {
            Assert.True(
                Placeholders(englishText).SetEquals(Placeholders(translated[key])),
                $"{fileName}: '{key}' must use the same {{0}}, {{1}}... placeholders as English.");
        }
    }

    private static HashSet<string> ReadKeys(string fileName) => [.. ReadValues(fileName).Keys];

    private static Dictionary<string, string> ReadValues(string fileName) =>
        XDocument.Load(Path.Combine(LocalizationFolder, fileName))
            .Root!
            .Elements("data")
            .ToDictionary(data => (string)data.Attribute("name")!, data => (string)data.Element("value")!);

    private static HashSet<string> Placeholders(string text) =>
        [.. System.Text.RegularExpressions.Regex.Matches(text, @"\{\d+\}").Select(match => match.Value)];

    private static string FindRepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "ProjectsManagement.slnx")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
