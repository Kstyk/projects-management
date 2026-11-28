using System.Globalization;
using System.Windows;
using System.Windows.Data;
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
