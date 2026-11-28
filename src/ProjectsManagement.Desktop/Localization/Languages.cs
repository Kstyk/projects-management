using System.Globalization;
using System.Windows;
using System.Windows.Markup;

namespace ProjectsManagement.Desktop.Localization;

/// <summary>A language the user can pick in Settings.</summary>
/// <param name="CultureName">"en", "pl", ... or <c>null</c> for "same as Windows".</param>
/// <param name="DisplayName">Shown in the language picker, written in that language.</param>
public sealed record LanguageOption(string? CultureName, string DisplayName);

public static class Languages
{
    /// <summary>
    /// Languages with a translation in Localization/Strings.*.resx.
    /// Add a new entry here after adding a new resx file.
    /// </summary>
    public static IReadOnlyList<LanguageOption> All { get; } =
    [
        new(null, Strings.Language_System),
        new("en", "English"),
        new("pl", "Polski"),
    ];

    /// <summary>
    /// Switches the UI language for the whole app. Must run before any window is created,
    /// because XAML reads the texts once, when a view is built.
    /// </summary>
    public static void Apply(string? cultureName)
    {
        if (string.IsNullOrWhiteSpace(cultureName))
        {
            return; // keep the Windows language
        }

        var culture = CultureInfo.GetCultureInfo(cultureName);

        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;

        // WPF formats bound numbers and dates using this, not CurrentCulture.
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(culture.IetfLanguageTag)));
    }
}
