using CommunityToolkit.Mvvm.ComponentModel;
using ProjectsManagement.Core.Machines;

namespace ProjectsManagement.Desktop.Services;

/// <summary>
/// The machine the user is looking at. Pages read <see cref="Current"/> instead of calling
/// system helpers directly, so switching machines switches every page at once.
/// </summary>
public sealed partial class MachineContext : ObservableObject
{
    public MachineContext(LocalMachine localMachine)
    {
        Machines = [localMachine];
        Current = localMachine;
    }

    /// <summary>Machines the user can switch between. For now only this computer.</summary>
    public IReadOnlyList<IMachine> Machines { get; }

    [ObservableProperty]
    public partial IMachine Current { get; set; }
}
