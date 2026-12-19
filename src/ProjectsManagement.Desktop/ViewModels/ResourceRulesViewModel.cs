using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProjectsManagement.Core.Resources;
using ProjectsManagement.Data;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Desktop.Services;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>A resource rule as listed in the "Resource rules" dialog.</summary>
public sealed record ResourceRuleRow(ResourceRule Rule)
{
    public string Settings => ResourceChoices.Describe(Rule);
}

/// <summary>The "Resource rules" dialog: every rule, with add, edit and delete.</summary>
public partial class ResourceRulesViewModel(ResourceRuleStore rules, DialogService dialogs, Notifier notifier) : ObservableObject
{
    public ObservableCollection<ResourceRuleRow> Rules { get; } = [];

    [ObservableProperty]
    public partial bool IsEmpty { get; set; } = true;

    public async Task LoadAsync()
    {
        Rules.Clear();
        foreach (var rule in await rules.GetAllAsync())
        {
            Rules.Add(new ResourceRuleRow(rule));
        }

        IsEmpty = Rules.Count == 0;
    }

    [RelayCommand]
    private Task AddAsync() => EditAsync(new ResourceRule { ProcessName = "" }, canChangeProgram: true);

    [RelayCommand]
    private Task EditAsync(ResourceRuleRow row) => EditAsync(row.Rule, canChangeProgram: false);

    [RelayCommand]
    private async Task RemoveAsync(ResourceRuleRow row)
    {
        var confirmed = await dialogs.ConfirmAsync(
            Strings.ResourceRules_DeleteTitle,
            Strings.FormatResourceRules_DeleteMessage(row.Rule.ProcessName),
            Strings.Common_Delete,
            isDestructive: true);

        if (confirmed)
        {
            await notifier.TryAsync(async () =>
            {
                await rules.RemoveAsync(row.Rule.Id);
                await LoadAsync();
            });
        }
    }

    private async Task EditAsync(ResourceRule rule, bool canChangeProgram)
    {
        var editor = new ResourceRuleEditorViewModel(rule, canChangeProgram);
        if (!dialogs.EditResourceRule(editor))
        {
            return;
        }

        await notifier.TryAsync(async () =>
        {
            await rules.SaveAsync(editor.ToRule());
            await LoadAsync();
        });
    }
}
