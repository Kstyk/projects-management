using System.Security.Cryptography;
using System.Text;
using ProjectsManagement.Data;

namespace ProjectsManagement.Desktop.Services;

/// <summary>
/// Keeps one running copy of the app per data folder. A second launch (for example from the
/// Start menu while the app sits in the tray) asks the first copy to show its window and exits.
/// </summary>
/// <remarks>
/// Copies with different data folders (see <see cref="AppDataPaths.OverrideVariable"/>) may run
/// side by side, which is handy for testing remote control on one computer.
/// </remarks>
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showRequested;
    private bool _ownsMutex;

    public SingleInstance()
    {
        // Named after the data folder, so each database gets its own instance.
        var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(AppDataPaths.DataFolder.ToUpperInvariant())))[..16];

        _mutex = new Mutex(initiallyOwned: true, $@"Local\ProjectsManagement-{id}", out _ownsMutex);
        _showRequested = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\ProjectsManagement-{id}-show");
    }

    /// <summary><c>true</c> for the first copy; later copies should call <see cref="AskFirstInstanceToShow"/> and exit.</summary>
    public bool IsFirstInstance => _ownsMutex;

    public void AskFirstInstanceToShow() => _showRequested.Set();

    /// <summary>
    /// Used after a restart (language change, "run as administrator"): the old copy starts this one
    /// and then quits, so this copy waits for it instead of handing over to it.
    /// </summary>
    /// <returns><c>true</c> when the old copy exited in time and this copy is now the only one.</returns>
    public bool WaitForPreviousInstanceToExit(TimeSpan timeout)
    {
        try
        {
            _ownsMutex = _mutex.WaitOne(timeout);
        }
        catch (AbandonedMutexException)
        {
            _ownsMutex = true; // the old copy ended without releasing it; we own it now
        }

        return _ownsMutex;
    }

    /// <summary>Calls <paramref name="show"/> (on a background thread) whenever another copy is launched.</summary>
    public void ListenForShowRequests(Action show)
    {
        var listener = new Thread(() =>
        {
            while (_showRequested.WaitOne())
            {
                show();
            }
        })
        {
            IsBackground = true,
            Name = "Single instance listener",
        };

        listener.Start();
    }

    public void Dispose()
    {
        if (_ownsMutex)
        {
            _mutex.ReleaseMutex();
        }

        _mutex.Dispose();
        _showRequested.Dispose();
    }
}
