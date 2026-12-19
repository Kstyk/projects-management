using Microsoft.Win32;

namespace ProjectsManagement.Core.Resources;

/// <summary>Which graphics card a program uses, as in Windows Settings › Display › Graphics.</summary>
public enum GpuChoice
{
    /// <summary>Windows decides.</summary>
    Default = 0,

    /// <summary>Usually the integrated graphics: less power and heat.</summary>
    PowerSaving = 1,

    /// <summary>Usually the dedicated graphics card.</summary>
    HighPerformance = 2,
}

/// <summary>
/// Reads and writes the per-program graphics card choice. Unlike the other settings it is stored
/// by Windows (per user, by executable path) and lasts until changed; it applies when the program starts.
/// </summary>
public static class GpuPreference
{
    private const string KeyPath = @"Software\Microsoft\DirectX\UserGpuPreferences";

    public static GpuChoice Get(string executablePath)
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
        return Parse(key?.GetValue(executablePath) as string);
    }

    public static void Set(string executablePath, GpuChoice choice)
    {
        using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
        var value = WithChoice(key.GetValue(executablePath) as string, choice);
        if (value.Length == 0)
        {
            key.DeleteValue(executablePath, throwOnMissingValue: false);
        }
        else
        {
            key.SetValue(executablePath, value);
        }
    }

    /// <summary>
    /// The stored value with the GPU part replaced, keeping other settings Windows keeps there
    /// (e.g. "SwapEffectUpgradeEnable=1;"). Empty when nothing is left. Public for tests.
    /// </summary>
    public static string WithChoice(string? value, GpuChoice choice)
    {
        var others = (value ?? "")
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Where(part => part.Split('=', 2)[0].Trim() != "GpuPreference");
        var parts = choice == GpuChoice.Default ? others : others.Prepend($"GpuPreference={(int)choice}");
        return string.Concat(parts.Select(part => part + ";"));
    }

    /// <summary>The value looks like "GpuPreference=2;" possibly with other settings after it. Public for tests.</summary>
    public static GpuChoice Parse(string? value)
    {
        foreach (var part in (value ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = part.Split('=', 2);
            if (pieces.Length == 2 && pieces[0].Trim() == "GpuPreference" && int.TryParse(pieces[1], out var number)
                && Enum.IsDefined(typeof(GpuChoice), number))
            {
                return (GpuChoice)number;
            }
        }

        return GpuChoice.Default;
    }
}
