using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Desktop.Localization;

namespace ProjectsManagement.Desktop.Converters;

/// <summary>
/// <c>true</c> → Visible, <c>false</c> → Collapsed (or the other way round with <see cref="Invert"/>).
/// With <see cref="KeepSpace"/> the element is Hidden instead, so neighbours do not shift.
/// </summary>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public bool KeepSpace { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        (value is true) != Invert ? Visibility.Visible : KeepSpace ? Visibility.Hidden : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Non-null → Visible, null → Collapsed (or the other way round with <see cref="Invert"/>).</summary>
public sealed class NullToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        (value is not null) != Invert ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Shows a <see cref="ShellKind"/> as a friendly, translated name, e.g. "Git Bash".</summary>
public sealed class ShellNameConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is ShellKind shell ? Describe.Shell(shell) : "";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Shows a machine in the switcher: "This computer (NAME)" for the local one, the name otherwise.</summary>
public sealed class MachineNameConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        LocalMachine local => Strings.FormatMachines_ThisComputer(local.DisplayName),
        IMachine machine => machine.DisplayName,
        _ => "",
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Bytes as a short size: "512 KB", "37.4 MB", "1.2 GB".</summary>
public sealed class FileSizeConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var bytes = System.Convert.ToDouble(value, CultureInfo.InvariantCulture);
        string[] units = ["B", "KB", "MB", "GB", "TB"];

        var unit = 0;
        while (bytes >= 1024 && unit < units.Length - 1)
        {
            bytes /= 1024;
            unit++;
        }

        return unit == 0 ? $"{bytes:0} {units[unit]}" : string.Format(culture, "{0:0.#} {1}", bytes, units[unit]);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>"#1F8A70" → a brush. Brushes are cached and frozen, there are only a few colours.</summary>
public sealed class HexToBrushConverter : IValueConverter
{
    private static readonly Dictionary<string, SolidColorBrush> Cache = [];

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string hex)
        {
            return Brushes.Transparent;
        }

        if (!Cache.TryGetValue(hex, out var brush))
        {
            brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            Cache[hex] = brush;
        }

        return brush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Section labels are written in normal case in the translations and shown in capitals.</summary>
public sealed class UpperCaseConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value?.ToString()?.ToUpper(culture) ?? "";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>
/// Looks up the listening ports of a project: values are the project id and
/// <c>ProjectsViewModel.ListeningPorts</c>; the result is e.g. "3000 · 5173", or "" when nothing runs.
/// With <c>ConverterParameter=Visibility</c> it answers whether anything runs instead.
/// </summary>
public sealed class ProjectPortsConverter : IMultiValueConverter
{
    public object Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        var text = values is [int projectId, IReadOnlyDictionary<int, string> ports] && ports.TryGetValue(projectId, out var found) ? found : "";

        return parameter is "Visibility"
            ? text.Length > 0 ? Visibility.Visible : Visibility.Collapsed
            : text;
    }

    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Turns a technology slug (e.g. "react") into its logo from <c>Themes/TechIcons.xaml</c>.</summary>
public sealed class TechnologyIconConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string slug ? Application.Current.TryFindResource("Tech." + slug) as Geometry : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
