using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Data.Remote;
using ProjectsManagement.Remote;

namespace ProjectsManagement.Desktop.Services;

/// <summary>
/// The machine the user is looking at, and the list to choose from. Pages read
/// <see cref="Current"/> instead of calling system helpers directly, so switching machines
/// switches every page at once.
/// </summary>
public sealed partial class MachineContext : ObservableObject
{
    private readonly RemoteMachineStore _store;

    public MachineContext(LocalMachine localMachine, RemoteMachineStore store)
    {
        _store = store;
        Local = localMachine;
        Machines = [localMachine];
        Current = localMachine;
    }

    public LocalMachine Local { get; }

    /// <summary>This computer first, then the paired remote computers.</summary>
    public ObservableCollection<IMachine> Machines { get; }

    /// <summary>Changed only through <see cref="SelectAsync"/>, after the machine answered.</summary>
    [ObservableProperty]
    public partial IMachine Current { get; private set; }

    /// <summary>Adds the remote computers saved in the database.</summary>
    public async Task LoadRemoteMachinesAsync()
    {
        foreach (var saved in await _store.GetAllAsync())
        {
            Machines.Add(ToAgentMachine(saved));
        }
    }

    /// <summary>Switches to a machine after checking that it answers. Throws when it does not.</summary>
    public async Task SelectAsync(IMachine machine)
    {
        await machine.ConnectAsync();
        Current = machine;
    }

    public async Task<AgentMachine> AddRemoteAsync(Uri baseUrl, PairingResult pairing)
    {
        var saved = await _store.AddAsync(pairing.MachineName, baseUrl.ToString(), pairing.CertificateThumbprint, pairing.Token);
        var machine = ToAgentMachine(saved);
        Machines.Add(machine);
        return machine;
    }

    public async Task RemoveRemoteAsync(AgentMachine machine)
    {
        if (Current == machine)
        {
            await SelectAsync(Local);
        }

        await _store.RemoveAsync(machine.Id);
        Machines.Remove(machine);
        machine.Dispose();
    }

    private static AgentMachine ToAgentMachine(RemoteMachine saved) => new(
        saved.Id,
        saved.Name,
        new Uri(saved.BaseUrl),
        saved.CertificateThumbprint,
        RemoteMachineStore.ReadToken(saved));
}
