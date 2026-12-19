using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProjectsManagement.Core.OpenWindows;
using ProjectsManagement.Data;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Desktop.Services;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>The "Naming rules" dialog: every rule that names windows, with add, edit and remove.</summary>
public partial class WindowNameRulesViewModel(WindowNameRuleStore rules, DialogService dialogs, Notifier notifier) : ObservableObject
{
    public ObservableCollection<WindowNameRule> Rules { get; } = [];

    [ObservableProperty]
    public partial bool IsEmpty { get; set; } = true;

    public async Task LoadAsync()
    {
        Rules.Clear();
        foreach (var rule in await rules.GetAllAsync())
        {
            Rules.Add(rule);
        }

        IsEmpty = Rules.Count == 0;
    }

    [RelayCommand]
    private Task AddAsync() => EditAsync(null);

    [RelayCommand]
    private async Task EditAsync(WindowNameRule? rule)
    {
        var editor = new WindowNameEditorViewModel(rule);
        if (!dialogs.EditWindowName(editor))
        {
            return;
        }

        await notifier.TryAsync(async () =>
        {
            await rules.SaveAsync(editor.ToRule());
            await LoadAsync();
        });
    }

    [RelayCommand]
    private async Task RemoveAsync(WindowNameRule rule)
    {
        var confirmed = await dialogs.ConfirmAsync(
            Strings.WindowRules_DeleteTitle,
            Strings.FormatWindowRules_DeleteMessage(rule.Name),
            Strings.Common_Delete,
            isDestructive: true);

        if (!confirmed)
        {
            return;
        }

        await notifier.TryAsync(async () =>
        {
            await rules.RemoveAsync(rule.Id);
            await LoadAsync();
        });
    }
}
