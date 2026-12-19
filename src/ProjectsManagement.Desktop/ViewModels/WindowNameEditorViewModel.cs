using CommunityToolkit.Mvvm.ComponentModel;
using ProjectsManagement.Core.OpenWindows;
using ProjectsManagement.Desktop.Localization;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>
/// Form data for the "Window name" dialog: a name for one window, or a rule that names
/// every window of a program whose title contains some text.
/// </summary>
public partial class WindowNameEditorViewModel : ObservableObject
{
    private readonly WindowEntry? _window;

    /// <summary>Opened from a window on the list.</summary>
    /// <param name="currentName">The name given to this window only, if any.</param>
    /// <param name="currentRule">The rule naming this window now, if any; the form then edits that rule.</param>
    public WindowNameEditorViewModel(WindowEntry window, string? currentName, WindowNameRule? currentRule)
    {
        _window = window;
        Rule = currentRule;
        ProcessName = window.ProcessName;
        CanNameOneWindow = true;

        if (currentRule is not null)
        {
            IsRule = true;
            Name = currentRule.Name;
            TitleContains = currentRule.TitleContains;
            OnlyThisProgram = currentRule.ProcessName is not null;
        }
        else
        {
            IsRule = false;
            Name = currentName ?? "";
            TitleContains = window.Title;
            OnlyThisProgram = true;
        }
    }

    /// <summary>Opened from the rule list to edit an existing rule, or to add one when <paramref name="rule"/> is <c>null</c>.</summary>
    public WindowNameEditorViewModel(WindowNameRule? rule)
    {
        Rule = rule;
        IsRule = true;
        CanNameOneWindow = false;
        Name = rule?.Name ?? "";
        TitleContains = rule?.TitleContains ?? "";
        ProcessName = rule?.ProcessName ?? "";
        OnlyThisProgram = rule?.ProcessName is not null;
    }

    /// <summary>The rule being edited; <c>null</c> when a new one would be created.</summary>
    public WindowNameRule? Rule { get; }

    /// <summary>The "only this window" choice exists only when the dialog was opened from a window.</summary>
    public bool CanNameOneWindow { get; }

    /// <summary>A program name can be typed only for rules added from the rule list.</summary>
    public bool CanEditProcessName => !CanNameOneWindow;

    public string WindowTitle => _window?.Title ?? "";

    [ObservableProperty]
    public partial string Name { get; set; }

    /// <summary><c>true</c>: save a rule; <c>false</c>: name only this window.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOneWindow), nameof(MatchHint))]
    public partial bool IsRule { get; set; }

    public bool IsOneWindow
    {
        get => !IsRule;
        set => IsRule = !value;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MatchHint))]
    public partial string TitleContains { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OnlyThisProgramLabel), nameof(MatchHint))]
    public partial string ProcessName { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MatchHint))]
    public partial bool OnlyThisProgram { get; set; }

    public string OnlyThisProgramLabel => Strings.FormatWindowName_OnlyProgram(
        string.IsNullOrWhiteSpace(ProcessName) ? "…" : ProcessName.Trim());

    /// <summary>Tells whether the rule as typed would name the window the dialog was opened from.</summary>
    public string MatchHint
    {
        get
        {
            if (_window is null || !IsRule || string.IsNullOrWhiteSpace(TitleContains))
            {
                return "";
            }

            return ToRule().Matches(_window.ProcessName, _window.Title)
                ? Strings.WindowName_MatchesThis
                : Strings.WindowName_DoesNotMatchThis;
        }
    }

    /// <returns>A message describing the first problem, or <c>null</c> when the form is valid.</returns>
    public string? Validate()
    {
        if (!IsRule)
        {
            return null; // an empty name removes it
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            return Strings.Validation_NameRequired;
        }

        if (string.IsNullOrWhiteSpace(TitleContains))
        {
            return Strings.WindowName_TitleRequired;
        }

        if (OnlyThisProgram && string.IsNullOrWhiteSpace(ProcessName))
        {
            return Strings.WindowName_ProgramRequired;
        }

        return null;
    }

    /// <summary>The rule as typed, keeping the id of the rule being edited.</summary>
    public WindowNameRule ToRule() => new()
    {
        Id = Rule?.Id ?? 0,
        Name = Name.Trim(),
        TitleContains = TitleContains.Trim(),
        ProcessName = OnlyThisProgram && !string.IsNullOrWhiteSpace(ProcessName) ? NormalizeProcessName(ProcessName) : null,
    };

    /// <summary>"Chrome.exe " becomes "Chrome": the window list shows process names without the extension.</summary>
    private static string NormalizeProcessName(string processName)
    {
        var name = processName.Trim();
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }
}
