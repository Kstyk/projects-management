using Microsoft.EntityFrameworkCore;

namespace ProjectsManagement.Data;

/// <summary>Names the user gave to windows. Stored per machine, only on this computer.</summary>
public sealed class WindowNameStore(IDbContextFactory<AppDbContext> contextFactory)
{
    /// <summary>
    /// How long a name is kept after its window was last seen. Hidden windows (e.g. an app sent to
    /// the notification area) drop off the list for a while, so the name is not removed right away.
    /// </summary>
    public static readonly TimeSpan KeepAfterLastSeen = TimeSpan.FromDays(2);

    /// <summary>
    /// Returns the names of the given windows, marks them as seen and forgets names of windows
    /// not seen for <see cref="KeepAfterLastSeen"/>.
    /// </summary>
    public async Task<IReadOnlyDictionary<(long Handle, int ProcessId), string>> LoadForWindowsAsync(
        string machineKey,
        IEnumerable<(long Handle, int ProcessId)> liveWindows,
        DateTime nowUtc)
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        var saved = await db.WindowNames.Where(name => name.MachineKey == machineKey).ToListAsync();
        var live = liveWindows.ToHashSet();
        var result = new Dictionary<(long Handle, int ProcessId), string>();

        foreach (var name in saved)
        {
            if (live.Contains((name.Handle, name.ProcessId)))
            {
                name.LastSeenUtc = nowUtc;
                result[(name.Handle, name.ProcessId)] = name.Name;
            }
            else if (nowUtc - name.LastSeenUtc > KeepAfterLastSeen)
            {
                db.WindowNames.Remove(name);
            }
        }

        await db.SaveChangesAsync();
        return result;
    }

    /// <summary>Saves the name of a window; an empty name removes it.</summary>
    public async Task SetAsync(string machineKey, long handle, int processId, string? name, DateTime nowUtc)
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        var existing = await db.WindowNames.FirstOrDefaultAsync(
            saved => saved.MachineKey == machineKey && saved.Handle == handle && saved.ProcessId == processId);

        name = name?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            if (existing is not null)
            {
                db.WindowNames.Remove(existing);
            }
        }
        else if (existing is null)
        {
            db.WindowNames.Add(new WindowName
            {
                MachineKey = machineKey,
                Handle = handle,
                ProcessId = processId,
                Name = name,
                LastSeenUtc = nowUtc,
            });
        }
        else
        {
            existing.Name = name;
            existing.LastSeenUtc = nowUtc;
        }

        await db.SaveChangesAsync();
    }
}
