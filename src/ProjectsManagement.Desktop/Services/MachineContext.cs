using System.Collections.ObjectModel;
using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Data.Remote;
using ProjectsManagement.Remote;
using ProjectsManagement.Remote.Servers;

namespace ProjectsManagement.Desktop.Services;

/// <summary>
/// The machine the user is looking at, and the list to choose from. Pages read
/// <see cref="Current"/> instead of calling system helpers directly, so switching machines
/// switches every page at once.
/// </summary>
public sealed partial class MachineContext : ObservableObject
{
    private readonly RemoteMachineStore _agents;
    private readonly ServerStore _servers;

    public MachineContext(LocalMachine localMachine, RemoteMachineStore agents, ServerStore servers)
    {
        _agents = agents;
        _servers = servers;
        Local = localMachine;
        Machines = [localMachine];
        Current = localMachine;
    }

    public LocalMachine Local { get; }

    /// <summary>Stable key of a machine for data saved on this computer (e.g. window names).</summary>
    public static string KeyOf(IMachine machine) => machine switch
    {
        LocalMachine => "local",
        AgentMachine agent => $"agent:{agent.Id}",
        ServerMachine server => $"server:{server.Id}",
        _ => machine.DisplayName,
    };

    /// <summary>This computer first, then computers with the agent, then servers without it.</summary>
    public ObservableCollection<IMachine> Machines { get; }

    /// <summary>Changed only through <see cref="SelectAsync"/>, after the machine answered.</summary>
    [ObservableProperty]
    public partial IMachine Current { get; private set; }

    /// <summary>Adds the remote computers and servers saved in the database.</summary>
    public async Task LoadRemoteMachinesAsync()
    {
        foreach (var saved in await _agents.GetAllAsync())
        {
            Machines.Add(ToAgentMachine(saved));
        }

        foreach (var saved in await _servers.GetAllAsync())
        {
            Machines.Add(ToServerMachine(saved));
        }
    }

    /// <summary>Switches to a machine after checking that it answers. Throws when it does not.</summary>
    public async Task SelectAsync(IMachine machine)
    {
        await machine.ConnectAsync();
        Current = machine;
    }

    public async Task<AgentMachine> AddAgentAsync(Uri baseUrl, PairingResult pairing)
    {
        var saved = await _agents.AddAsync(pairing.MachineName, baseUrl.ToString(), pairing.CertificateThumbprint, pairing.Token);
        var machine = ToAgentMachine(saved);
        Machines.Add(machine);
        return machine;
    }

    /// <summary>Checks the server answers with these settings, then saves it.</summary>
    public async Task<ServerMachine> AddServerAsync(string hostName, ServerProtocol protocol, NetworkCredential? credential)
    {
        await new ServerMachine(0, hostName, hostName, protocol, credential).ConnectAsync();

        var saved = await _servers.AddAsync(hostName, hostName, protocol, credential);
        var machine = ToServerMachine(saved);
        Machines.Add(machine);
        return machine;
    }

    public async Task RemoveAsync(IMachine machine)
    {
        if (Current == machine)
        {
            await SelectAsync(Local);
        }

        switch (machine)
        {
            case AgentMachine agent:
                await _agents.RemoveAsync(agent.Id);
                agent.Dispose();
                break;

            case ServerMachine server:
                await _servers.RemoveAsync(server.Id);
                break;
        }

        Machines.Remove(machine);
    }

    private static AgentMachine ToAgentMachine(RemoteMachine saved) => new(
        saved.Id,
        saved.Name,
        new Uri(saved.BaseUrl),
        saved.CertificateThumbprint,
        RemoteMachineStore.ReadToken(saved));

    private static ServerMachine ToServerMachine(ServerConnection saved) => new(
        saved.Id,
        saved.Name,
        saved.HostName,
        saved.Protocol,
        ServerStore.ReadCredential(saved));
}
