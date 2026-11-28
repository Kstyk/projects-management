using CommunityToolkit.Mvvm.ComponentModel;
using ProjectsManagement.Core.Machines;
using Wpf.Ui.Controls;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>Base class for the pages listed in the main window's side menu.</summary>
public abstract class PageViewModel : ObservableObject
{
    public abstract string Title { get; }

    public abstract SymbolRegular Icon { get; }

    /// <summary>
    /// What the selected machine must support for this page to appear in the menu.
    /// <see cref="MachineCapabilities.None"/> means the page is always shown.
    /// </summary>
    public virtual MachineCapabilities RequiredCapability => MachineCapabilities.None;

    /// <summary>Called every time the page becomes visible. Good place to refresh data.</summary>
    public virtual Task OnActivatedAsync() => Task.CompletedTask;

    /// <summary>Called when the user switches to another page. Stop timers here.</summary>
    public virtual void OnDeactivated()
    {
    }
}
