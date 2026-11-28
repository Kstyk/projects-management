using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Data;
using ProjectsManagement.Data.Remote;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Desktop.Services;
using ProjectsManagement.Remote;
using ProjectsManagement.Remote.Servers;
using Wpf.Ui.Controls;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>
/// Two sides of remote control: other computers this app controls,
/// and whether (and by whom) this computer may be controlled.
/// </summary>
public partial class MachinesViewModel : PageViewModel
{
    private readonly MachineContext _machines;
    private readonly AgentHost _agent;
    private readonly PairedDeviceStore _devices;
    private readonly SettingsStore _settings;
    private readonly DialogService _dialogs;
    private readonly Notifier _notifier;
    private readonly DispatcherTimer _pairingCountdown = new() { Interval = TimeSpan.FromSeconds(1) };

    public MachinesViewModel(
        MachineContext machines,
        AgentHost agent,
        PairedDeviceStore devices,
        SettingsStore settings,
        DialogService dialogs,
        Notifier notifier)
    {
        _machines = machines;
        _agent = agent;
        _devices = devices;
        _settings = settings;
        _dialogs = dialogs;
        _notifier = notifier;

        _pairingCountdown.Tick += (_, _) => UpdatePairingCountdown();
        _agent.DevicePaired += OnDevicePaired;
    }

    public override string Title => Strings.Page_Machines;

    public override SymbolRegular Icon => SymbolRegular.Desktop24;

    // ------------------------------------------------------------------ other computers

    public ObservableCollection<RemoteMachineRow> RemoteMachines { get; } = [];

    [ObservableProperty]
    public partial bool HasNoRemoteMachines { get; set; }

    // ------------------------------------------------------------------ this computer as agent

    [ObservableProperty]
    public partial bool AgentEnabled { get; set; }

    [ObservableProperty]
    public partial string AgentPortText { get; set; } = "";

    [ObservableProperty]
    public partial bool IsAgentRunning { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<string> AgentAddresses { get; set; } = [];

    [ObservableProperty]
    public partial string? PairingCode { get; set; }

    [ObservableProperty]
    public partial string PairingCodeHint { get; set; } = "";

    public ObservableCollection<PairedDeviceRow> PairedDevices { get; } = [];

    [ObservableProperty]
    public partial bool HasNoPairedDevices { get; set; }

    public override async Task OnActivatedAsync()
    {
        AgentEnabled = _settings.Current.AgentEnabled;
        AgentPortText = _settings.Current.AgentPort.ToString(CultureInfo.InvariantCulture);
        RefreshRemoteMachines();
        RefreshAgentStatus();
        await _notifier.TryAsync(RefreshPairedDevicesAsync);
    }

    public override void OnDeactivated() => _pairingCountdown.Stop();

    // ------------------------------------------------------------------ other computers

    [RelayCommand]
    private async Task AddMachineAsync()
    {
        var form = new AddMachineViewModel();
        if (!_dialogs.AddMachine(form))
        {
            return;
        }

        await _notifier.TryAsync(async () =>
        {
            var pairing = await AgentPairing.PairAsync(form.AgentUrl!, form.Code.Trim(), Environment.MachineName);
            var machine = await _machines.AddAgentAsync(form.AgentUrl!, pairing);

            RefreshRemoteMachines();
            _notifier.Success(Strings.FormatMachines_Added(machine.DisplayName));
        });
    }

    /// <summary>A server without the agent: checks the connection before saving it.</summary>
    [RelayCommand]
    private async Task AddServerAsync()
    {
        var form = new AddServerViewModel();
        if (!_dialogs.AddServer(form))
        {
            return;
        }

        await _notifier.TryAsync(async () =>
        {
            IMachine server;
            try
            {
                server = await _machines.AddServerAsync(form.HostName.Trim(), form.Protocol, form.Credential);
            }
            catch (ServerNotTrustedException notTrusted)
            {
                if (!await TrustServerAsync(notTrusted))
                {
                    return;
                }

                server = await _machines.AddServerAsync(form.HostName.Trim(), form.Protocol, form.Credential);
            }

            RefreshRemoteMachines();
            _notifier.Success(Strings.FormatMachines_ServerAdded(server.DisplayName));
        });
    }

    [RelayCommand]
    private async Task SwitchToAsync(IMachine machine)
    {
        await _notifier.TryAsync(async () =>
        {
            try
            {
                await _machines.SelectAsync(machine);
            }
            catch (ServerNotTrustedException notTrusted)
            {
                if (!await TrustServerAsync(notTrusted))
                {
                    return;
                }

                await _machines.SelectAsync(machine);
            }

            _notifier.Success(Strings.FormatMachines_Switched(machine.DisplayName));
        });
    }

    /// <summary>
    /// Offers to add the server to WinRM TrustedHosts, which Windows needs before it connects with a
    /// password to a server outside a domain. Returns <c>true</c> when it was added and is worth retrying.
    /// </summary>
    private async Task<bool> TrustServerAsync(ServerNotTrustedException notTrusted)
    {
        var confirmed = await _dialogs.ConfirmAsync(
            Strings.Servers_NotTrustedTitle,
            Strings.FormatServers_NotTrustedMessage(notTrusted.HostName),
            Strings.Servers_TrustButton);

        if (!confirmed)
        {
            return false;
        }

        if (!WinRmTrustedHosts.Add(notTrusted.HostName))
        {
            _notifier.Error(Strings.FormatServers_TrustFailed(WinRmTrustedHosts.ManualCommand(notTrusted.HostName)));
            return false;
        }

        return true;
    }

    [RelayCommand]
    private async Task RemoveMachineAsync(IMachine machine)
    {
        var confirmed = await _dialogs.ConfirmAsync(
            Strings.Machines_RemoveTitle,
            Strings.FormatMachines_RemoveMessage(machine.DisplayName),
            Strings.Common_Delete,
            isDestructive: true);

        if (!confirmed)
        {
            return;
        }

        await _notifier.TryAsync(async () =>
        {
            await _machines.RemoveAsync(machine);
            RefreshRemoteMachines();
        });
    }

    // ------------------------------------------------------------------ this computer as agent

    [RelayCommand]
    private async Task ApplyAgentSettingsAsync()
    {
        if (!int.TryParse(AgentPortText, NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port is < 1024 or > 65535)
        {
            _notifier.Error(Strings.Machines_InvalidPort);
            return;
        }

        await _notifier.TryAsync(async () =>
        {
            await _settings.SaveAsync(_settings.Current with { AgentEnabled = AgentEnabled, AgentPort = port });
            try
            {
                await _agent.ApplySettingsAsync();
            }
            finally
            {
                RefreshAgentStatus();
            }

            _notifier.Success(Strings.Settings_Saved);
        });
    }

    [RelayCommand]
    private void ShowPairingCode()
    {
        PairingCode = _agent.PairingCodes.CreateCode();
        UpdatePairingCountdown();
        _pairingCountdown.Start();
    }

    [RelayCommand]
    private async Task RevokeDeviceAsync(PairedDeviceRow device)
    {
        var confirmed = await _dialogs.ConfirmAsync(
            Strings.Machines_Revoke,
            Strings.FormatMachines_RevokeMessage(device.Name),
            Strings.Machines_Revoke,
            isDestructive: true);

        if (!confirmed)
        {
            return;
        }

        await _notifier.TryAsync(async () =>
        {
            await _devices.RevokeAsync(device.Id);
            await RefreshPairedDevicesAsync();
        });
    }

    [RelayCommand]
    private void AllowThroughFirewall()
    {
        if (_agent.AddFirewallRule())
        {
            _notifier.Success(Strings.Machines_FirewallAdded);
        }
        else
        {
            _notifier.Error(Strings.Machines_FirewallFailed);
        }
    }

    // ------------------------------------------------------------------ helpers

    private void RefreshRemoteMachines()
    {
        RemoteMachines.Clear();
        foreach (var machine in _machines.Machines.Where(machine => machine is not LocalMachine))
        {
            RemoteMachines.Add(new RemoteMachineRow(machine));
        }

        HasNoRemoteMachines = RemoteMachines.Count == 0;
    }

    private void RefreshAgentStatus()
    {
        IsAgentRunning = _agent.IsRunning;
        AgentAddresses = IsAgentRunning ? _agent.GetAddresses() : [];

        if (!IsAgentRunning)
        {
            PairingCode = null;
        }
    }

    private async Task RefreshPairedDevicesAsync()
    {
        PairedDevices.Clear();
        foreach (var device in await _devices.GetAllAsync())
        {
            PairedDevices.Add(new PairedDeviceRow(device));
        }

        HasNoPairedDevices = PairedDevices.Count == 0;
    }

    private void UpdatePairingCountdown()
    {
        if (_agent.PairingCodes.ExpiresAt is not { } expiresAt)
        {
            PairingCode = null;
            _pairingCountdown.Stop();
            return;
        }

        var secondsLeft = Math.Max(0, (int)(expiresAt - DateTimeOffset.UtcNow).TotalSeconds);
        PairingCodeHint = Strings.FormatMachines_CodeExpires(secondsLeft);
    }

    private async void OnDevicePaired()
    {
        PairingCode = null;
        _pairingCountdown.Stop();
        _notifier.Success(Strings.Machines_DevicePaired);
        await _notifier.TryAsync(RefreshPairedDevicesAsync);
    }
}

/// <summary>A paired device as shown in the list, with its dates formatted for the user.</summary>
public sealed record PairedDeviceRow(int Id, string Name, string Details)
{
    public PairedDeviceRow(PairedDevice device)
        : this(
            device.Id,
            device.Name,
            Strings.FormatMachines_DeviceDetails(
                device.PairedAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture),
                device.LastSeenAtUtc?.ToLocalTime().ToString("g", CultureInfo.CurrentCulture) ?? Strings.Machines_NeverSeen))
    {
    }
}

/// <summary>Another computer in the list: one with the agent, or a server without it.</summary>
public sealed record RemoteMachineRow(IMachine Machine)
{
    public string Address => Machine switch
    {
        AgentMachine agent => agent.BaseUrl.ToString(),
        ServerMachine server => $"{server.HostAddress}  ·  {server.Protocol}",
        _ => Machine.HostAddress,
    };

    public string Kind => Machine is ServerMachine ? Strings.Machines_KindServer : Strings.Machines_KindAgent;
}
