using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProjectsManagement.Data;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Remote;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>Form data for the "Add computer" dialog.</summary>
public partial class AddMachineViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string Address { get; set; } = "";

    [ObservableProperty]
    public partial string Code { get; set; } = "";

    public Uri? AgentUrl => AgentAddress.Parse(Address);

    /// <summary>Computers on this network whose agent answered; picking one fills in the address.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DiscoveryStatus))]
    public partial IReadOnlyList<DiscoveredAgent> DiscoveredAgents { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DiscoveryStatus))]
    public partial bool IsSearching { get; set; }

    public string DiscoveryStatus =>
        IsSearching ? Strings.AddMachine_Searching
        : DiscoveredAgents.Count == 0 ? Strings.AddMachine_NoneFound
        : "";

    [RelayCommand]
    private async Task SearchAsync()
    {
        if (IsSearching)
        {
            return;
        }

        IsSearching = true;
        try
        {
            DiscoveredAgents = await AgentDiscovery.FindAsync(TimeSpan.FromSeconds(1.5));
        }
        catch (Exception)
        {
            // No network at all; the user can still type the address.
            DiscoveredAgents = [];
        }
        finally
        {
            IsSearching = false;
        }
    }

    [RelayCommand]
    private void UseAgent(DiscoveredAgent agent) =>
        Address = agent.Port == AppSettings.DefaultAgentPort ? agent.Address : agent.AddressWithPort;

    /// <returns>A message describing the first problem, or <c>null</c> when the form is valid.</returns>
    public string? Validate()
    {
        if (AgentUrl is null)
        {
            return Strings.Validation_AddressInvalid;
        }

        var code = Code.Trim();
        if (code.Length != 6 || !code.All(char.IsAsciiDigit))
        {
            return Strings.Validation_CodeInvalid;
        }

        return null;
    }
}
