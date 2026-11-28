using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace ProjectsManagement.Data.Remote;

/// <summary>Devices allowed to use this computer's agent, and their access tokens.</summary>
public sealed class PairedDeviceStore(IDbContextFactory<AppDbContext> contextFactory)
{
    /// <summary>Registers a new device and returns the access token it must send with every request.</summary>
    public async Task<string> AddAsync(string deviceName)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

        await using var db = await contextFactory.CreateDbContextAsync();
        db.PairedDevices.Add(new PairedDevice
        {
            Name = string.IsNullOrWhiteSpace(deviceName) ? "Unknown device" : deviceName.Trim(),
            TokenHash = HashToken(token),
        });
        await db.SaveChangesAsync();

        return token;
    }

    /// <returns>The device that owns the token, or <c>null</c> when the token is unknown or was revoked.</returns>
    public async Task<PairedDevice?> FindByTokenAsync(string token)
    {
        var hash = HashToken(token);

        await using var db = await contextFactory.CreateDbContextAsync();
        var device = await db.PairedDevices.SingleOrDefaultAsync(d => d.TokenHash == hash);

        // Clients poll every few seconds; writing "last seen" once a minute is plenty.
        if (device is not null && (device.LastSeenAtUtc is null || DateTime.UtcNow - device.LastSeenAtUtc > TimeSpan.FromMinutes(1)))
        {
            device.LastSeenAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        return device;
    }

    public async Task<List<PairedDevice>> GetAllAsync()
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        return await db.PairedDevices.AsNoTracking().OrderBy(d => d.PairedAtUtc).ToListAsync();
    }

    public async Task RevokeAsync(int deviceId)
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        await db.PairedDevices.Where(d => d.Id == deviceId).ExecuteDeleteAsync();
    }

    public static string HashToken(string token) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
