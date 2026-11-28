using System.Windows;
using ProjectsManagement.Data;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace ProjectsManagement.Desktop.Services;

/// <summary>
/// Light or dark look. Applies the WPF-UI theme (controls, system accent) and swaps the app's own
/// "Linie" palette to match, so both always agree.
/// </summary>
public sealed class AppThemeService
{
    private static readonly Uri DarkPalette = new("pack://application:,,,/Themes/LinieDark.xaml");
    private static readonly Uri LightPalette = new("pack://application:,,,/Themes/LinieLight.xaml");

    private ResourceDictionary? _palette;
    private Window? _window;

    public AppThemeService()
    {
        // Fires for our own changes and for Windows switching light/dark while following the system.
        ApplicationThemeManager.Changed += (theme, _) => UsePalette(theme == ApplicationTheme.Light ? LightPalette : DarkPalette);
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

        ApplicationThemeManager.Apply(theme, WindowBackdropType.None, updateAccent: true);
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
