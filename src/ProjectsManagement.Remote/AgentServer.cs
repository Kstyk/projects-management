using System.ComponentModel;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProjectsManagement.Core.Machines;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Data.Remote;

namespace ProjectsManagement.Remote;

/// <summary>
/// The agent: an HTTPS API that lets paired devices control this computer.
/// Every endpoint except pairing requires the token the device received when it was paired.
/// </summary>
public sealed class AgentServer(IMachine machine, IMainThread mainThread, PairedDeviceStore devices, PairingCodes pairingCodes)
    : IAsyncDisposable
{
    private WebApplication? _app;

    /// <summary>Raised (on a background thread) after a device has been paired.</summary>
    public event Action? DevicePaired;

    public bool IsRunning => _app is not null;

    public async Task StartAsync(int port, X509Certificate2 certificate)
    {
        await StopAsync();

        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args = [] });
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.ListenAnyIP(port, listen => listen.UseHttps(certificate)));
        builder.Services.ConfigureHttpJsonOptions(options => AgentProtocol.Configure(options.SerializerOptions));

        var app = builder.Build();
        MapEndpoints(app);

        await app.StartAsync();
        _app = app;
    }

    public async Task StopAsync()
    {
        if (_app is null)
        {
            return;
        }

        await _app.StopAsync();
        await _app.DisposeAsync();
        _app = null;
    }

    public ValueTask DisposeAsync() => new(StopAsync());

    private void MapEndpoints(WebApplication app)
    {
        app.MapPost("/api/pair", PairAsync);

        var api = app.MapGroup("/api").AddEndpointFilter(RequirePairedDeviceAsync);

        api.MapGet("/machine", () => OnMainThread(() =>
            Task.FromResult(new MachineInfo(
                machine.DisplayName,
                // The Resources page talks to this computer directly, not through the agent API.
                machine.Capabilities & ~MachineCapabilities.Resources))));

        api.MapGet("/ports", () => OnMainThread(async () =>
            (await machine.GetPortsAsync()).Select(PortDto.From).ToList()));

        api.MapPost("/processes/{processId:int}/kill", (int processId) =>
            OnMainThread(() => machine.KillProcessAsync(processId)));

        api.MapGet("/windows", () => OnMainThread(machine.GetWindowsAsync));

        api.MapPost("/windows/{handle:long}/focus", (long handle) => OnMainThread(() => machine.FocusWindowAsync(handle)));
        api.MapPost("/windows/{handle:long}/minimize", (long handle) => OnMainThread(() => machine.MinimizeWindowAsync(handle)));
        api.MapPost("/windows/{handle:long}/close", (long handle) => OnMainThread(() => machine.CloseWindowAsync(handle)));
        api.MapPost("/windows/{handle:long}/desktop/{desktopId:guid}", (long handle, Guid desktopId) =>
            OnMainThread(() => machine.MoveWindowToDesktopAsync(handle, desktopId)));

        api.MapGet("/desktops", () => OnMainThread(machine.GetDesktopsAsync));
        api.MapPost("/desktops/{desktopId:guid}/switch", (Guid desktopId) =>
            OnMainThread(() => machine.SwitchToDesktopAsync(desktopId)));

        api.MapGet("/projects", () => OnMainThread(machine.GetProjectsAsync));
        api.MapPost("/projects/launch", LaunchAsync);

        api.MapGet("/sessions", () => OnMainThread(machine.GetSessionsAsync));
        api.MapGet("/sessions/processes", () => OnMainThread(machine.GetSessionProcessesAsync));
        api.MapPost("/sessions/{sessionId:int}/disconnect", (int sessionId) =>
            SessionActionAsync(() => machine.DisconnectSessionAsync(sessionId)));
        api.MapPost("/sessions/{sessionId:int}/logoff", (int sessionId) =>
            SessionActionAsync(() => machine.LogOffSessionAsync(sessionId)));
        api.MapPost("/sessions/{sessionId:int}/message", (int sessionId, SessionMessage message) =>
            SessionActionAsync(() => machine.SendSessionMessageAsync(sessionId, message.Title, message.Message)));
    }

    /// <summary>Windows errors (typically "access denied") are returned as data, not as a server error.</summary>
    private async Task<IResult> SessionActionAsync(Func<Task> action)
    {
        try
        {
            await mainThread.RunAsync(async () =>
            {
                await action();
                return true;
            });
            return Results.NoContent();
        }
        catch (Win32Exception ex)
        {
            return Results.UnprocessableEntity(new WindowsErrorResponse(ex.NativeErrorCode));
        }
    }

    /// <summary>Known failures (missing tool, folder, project) are returned as data, not as a server error.</summary>
    private async Task<IResult> LaunchAsync(ProjectLaunchRequest request)
    {
        try
        {
            await mainThread.RunAsync(async () =>
            {
                await machine.LaunchAsync(request);
                return true;
            });
            return Results.NoContent();
        }
        catch (Exception ex) when (LaunchFailure.From(ex) is { } failure)
        {
            return Results.UnprocessableEntity(failure);
        }
    }

    private async Task<IResult> PairAsync(PairRequest request)
    {
        if (!pairingCodes.TryUse(request.Code))
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var token = await devices.AddAsync(request.DeviceName);
        DevicePaired?.Invoke();

        return Results.Ok(new PairResponse(token, machine.DisplayName));
    }

    private async ValueTask<object?> RequirePairedDeviceAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        const string prefix = "Bearer ";
        var header = context.HttpContext.Request.Headers.Authorization.ToString();

        if (!header.StartsWith(prefix, StringComparison.Ordinal)
            || await devices.FindByTokenAsync(header[prefix.Length..]) is null)
        {
            return Results.Unauthorized();
        }

        return await next(context);
    }

    private async Task<IResult> OnMainThread<T>(Func<Task<T>> action) =>
        Results.Ok(await mainThread.RunAsync(action));
}
