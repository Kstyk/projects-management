using System.ComponentModel;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Sessions;
using ProjectsManagement.Core.OpenWindows;
using ProjectsManagement.Core.Ports;
using ProjectsManagement.Core.Processes;
using ProjectsManagement.Core.VirtualDesktops;

namespace ProjectsManagement.Remote;

/// <summary>The agent could not be reached (offline, wrong address, firewall, ...).</summary>
public sealed class MachineUnreachableException(string machineName, Exception inner)
    : Exception($"{machineName} cannot be reached: {inner.Message}", inner)
{
    public string MachineName => machineName;
}

/// <summary>The agent refused our token: this device was removed from its paired devices.</summary>
public sealed class MachineAccessRevokedException(string machineName)
    : Exception($"{machineName} no longer accepts this device.")
{
    public string MachineName => machineName;
}

/// <summary>Another computer, controlled through the agent running on it.</summary>
public sealed class AgentMachine : IMachine, IDisposable
{
    private readonly HttpClient _http;

    /// <param name="certificateThumbprint">Fingerprint remembered when pairing; any other certificate is rejected.</param>
    public AgentMachine(int id, string name, Uri baseUrl, string certificateThumbprint, string token)
    {
        Id = id;
        DisplayName = name;
        BaseUrl = baseUrl;

        var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, certificate, _, _) =>
                certificate is not null && AgentProtocol.Thumbprint(certificate) == certificateThumbprint,
        };

        _http = new HttpClient(handler) { BaseAddress = baseUrl, Timeout = TimeSpan.FromSeconds(10) };
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    /// <summary>Id of the saved machine in the local database.</summary>
    public int Id { get; }

    public string DisplayName { get; }

    public Uri BaseUrl { get; }

    public string HostAddress => BaseUrl.Host;

    public MachineCapabilities Capabilities { get; private set; }

    public async Task ConnectAsync()
    {
        var info = await GetAsync<MachineInfo>("api/machine");
        Capabilities = info.Capabilities;
    }

    public async Task<IReadOnlyList<PortEntry>> GetPortsAsync() =>
        (await GetAsync<List<PortDto>>("api/ports")).Select(port => port.ToPortEntry()).ToList();

    public Task<KillResult> KillProcessAsync(int processId) => PostAsync<KillResult>($"api/processes/{processId}/kill");

    public async Task<IReadOnlyList<WindowEntry>> GetWindowsAsync() => await GetAsync<List<WindowEntry>>("api/windows");

    public Task<bool> FocusWindowAsync(long windowHandle) => PostAsync<bool>($"api/windows/{windowHandle}/focus");

    public Task<bool> MinimizeWindowAsync(long windowHandle) => PostAsync<bool>($"api/windows/{windowHandle}/minimize");

    public Task<bool> CloseWindowAsync(long windowHandle) => PostAsync<bool>($"api/windows/{windowHandle}/close");

    public async Task<IReadOnlyList<VirtualDesktopInfo>> GetDesktopsAsync() => await GetAsync<List<VirtualDesktopInfo>>("api/desktops");

    public Task<bool> MoveWindowToDesktopAsync(long windowHandle, Guid desktopId) =>
        PostAsync<bool>($"api/windows/{windowHandle}/desktop/{desktopId}");

    public Task<bool> SwitchToDesktopAsync(Guid desktopId) => PostAsync<bool>($"api/desktops/{desktopId}/switch");

    public async Task<IReadOnlyList<Project>> GetProjectsAsync() => await GetAsync<List<Project>>("api/projects");

    public async Task LaunchAsync(ProjectLaunchRequest request)
    {
        using var response = await SendAsync(() => _http.PostAsJsonAsync("api/projects/launch", request, AgentProtocol.JsonOptions));

        // A missing tool or folder on the other computer: rethrow it as the same exception a local launch would throw.
        if (response.StatusCode == HttpStatusCode.UnprocessableEntity
            && await response.Content.ReadFromJsonAsync<LaunchFailure>(AgentProtocol.JsonOptions) is { } failure)
        {
            throw failure.ToException();
        }

        response.EnsureSuccessStatusCode();
    }

    public async Task<IReadOnlyList<SessionEntry>> GetSessionsAsync() => await GetAsync<List<SessionEntry>>("api/sessions");

    public async Task<IReadOnlyList<SessionProcess>> GetSessionProcessesAsync() =>
        await GetAsync<List<SessionProcess>>("api/sessions/processes");

    public Task DisconnectSessionAsync(int sessionId) =>
        SessionActionAsync(() => _http.PostAsync($"api/sessions/{sessionId}/disconnect", content: null));

    public Task LogOffSessionAsync(int sessionId) =>
        SessionActionAsync(() => _http.PostAsync($"api/sessions/{sessionId}/logoff", content: null));

    public Task SendSessionMessageAsync(int sessionId, string title, string message) =>
        SessionActionAsync(() => _http.PostAsJsonAsync(
            $"api/sessions/{sessionId}/message", new SessionMessage(title, message), AgentProtocol.JsonOptions));

    public void Dispose() => _http.Dispose();

    /// <summary>A Windows error on the other computer comes back as the same <see cref="Win32Exception"/> code.</summary>
    private async Task SessionActionAsync(Func<Task<HttpResponseMessage>> send)
    {
        using var response = await SendAsync(send);

        if (response.StatusCode == HttpStatusCode.UnprocessableEntity
            && await response.Content.ReadFromJsonAsync<WindowsErrorResponse>(AgentProtocol.JsonOptions) is { } error)
        {
            throw new Win32Exception(error.ErrorCode);
        }

        response.EnsureSuccessStatusCode();
    }

    private Task<T> GetAsync<T>(string path) => ReadAsync<T>(() => _http.GetAsync(path));

    private Task<T> PostAsync<T>(string path) => ReadAsync<T>(() => _http.PostAsync(path, content: null));

    private async Task<T> ReadAsync<T>(Func<Task<HttpResponseMessage>> send)
    {
        using var response = await SendAsync(send);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>(AgentProtocol.JsonOptions))!;
    }

    /// <summary>Sends a request and turns network and authorization problems into clear exceptions.</summary>
    private async Task<HttpResponseMessage> SendAsync(Func<Task<HttpResponseMessage>> send)
    {
        HttpResponseMessage response;
        try
        {
            response = await send();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new MachineUnreachableException(DisplayName, ex);
        }

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            response.Dispose();
            throw new MachineAccessRevokedException(DisplayName);
        }

        return response;
    }
}
