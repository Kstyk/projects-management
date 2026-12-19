using System.Windows;
using System.Windows.Media;
using ProjectsManagement.Data;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace ProjectsManagement.Desktop.Services;

/// <summary>
/// Light or dark look. Applies the WPF-UI theme with the app's green accent (instead of the Windows
/// accent) and swaps the app's own palette (Themes/ThemeLight.xaml, ThemeDark.xaml) to match.
/// </summary>
public sealed class AppThemeService
{
    /// <summary>The action colour of both palettes (Theme.Go), handed to WPF-UI so its controls match.</summary>
    private static readonly Color LightAccent = Color.FromRgb(0x3B, 0xA5, 0x5C);
    private static readonly Color DarkAccent = Color.FromRgb(0x4C, 0xB8, 0x6A);

    private static readonly Uri DarkPalette = new("pack://application:,,,/Themes/ThemeDark.xaml");
    private static readonly Uri LightPalette = new("pack://application:,,,/Themes/ThemeLight.xaml");

    private ResourceDictionary? _palette;
    private Window? _window;

    public AppThemeService()
    {
        // Fires for our own changes and for Windows switching light/dark while following the system.
        ApplicationThemeManager.Changed += (theme, _) =>
        {
            ApplyAccent(theme);
            UsePalette(theme == ApplicationTheme.Light ? LightPalette : DarkPalette);
        };
    }

    public ThemePreference Preference { get; private set; } = ThemePreference.System;

    /// <summary>The light/dark palette was swapped; things not drawn by WPF (the terminal) repaint themselves.</summary>
    public static event Action? PaletteChanged;

    /// <summary>Whether the light palette is in use right now.</summary>
    public static bool IsLight { get; private set; }

    /// <summary>Applies a preference. Call once before the main window exists, then again on every change.</summary>
    public void Apply(ThemePreference preference)
    {
        Preference = preference;

        var theme = preference switch
        {
            ThemePreference.Dark => ApplicationTheme.Dark,
            ThemePreference.Light => ApplicationTheme.Light,
            _ => ApplicationThemeManager.GetSystemTheme() == SystemTheme.Light ? ApplicationTheme.Light : ApplicationTheme.Dark,
        };

        ApplicationThemeManager.Apply(theme, WindowBackdropType.None, updateAccent: false);
        ApplyAccent(theme);
        UsePalette(theme == ApplicationTheme.Light ? LightPalette : DarkPalette);
        UpdateSystemWatch();
    }

    /// <summary>Lets the main window follow Windows light/dark changes when the preference is "System".</summary>
    public void Attach(Window window)
    {
        _window = window;
        UpdateSystemWatch();
    }

    private void UpdateSystemWatch()
    {
        if (_window is null)
        {
            return;
        }

        if (Preference == ThemePreference.System)
        {
            SystemThemeWatcher.Watch(_window, WindowBackdropType.None, updateAccents: true);
        }
        else
        {
            SystemThemeWatcher.UnWatch(_window);
        }
    }

    private static void ApplyAccent(ApplicationTheme theme) =>
        ApplicationAccentColorManager.Apply(theme == ApplicationTheme.Light ? LightAccent : DarkAccent, theme);

    private void UsePalette(Uri source)
    {
        var resources = Application.Current.Resources.MergedDictionaries;
        if (_palette?.Source == source)
        {
            return;
        }

        IsLight = source == LightPalette;

        if (_palette is not null)
        {
            resources.Remove(_palette);
        }

        // Added last so it wins over the dictionaries before it.
        _palette = new ResourceDictionary { Source = source };
        resources.Add(_palette);
        PaletteChanged?.Invoke();
    }
}
