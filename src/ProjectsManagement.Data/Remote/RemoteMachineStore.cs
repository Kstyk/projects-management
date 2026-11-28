using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace ProjectsManagement.Data.Remote;

/// <summary>Other computers this app controls. Tokens are encrypted for the current Windows user.</summary>
public sealed class RemoteMachineStore(IDbContextFactory<AppDbContext> contextFactory)
{
    public async Task<List<RemoteMachine>> GetAllAsync()
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        return await db.RemoteMachines.AsNoTracking().OrderBy(m => m.Name).ToListAsync();
    }

    public async Task<RemoteMachine> AddAsync(string name, string baseUrl, string certificateThumbprint, string token)
    {
        var machine = new RemoteMachine
        {
            Name = name,
            BaseUrl = baseUrl,
            CertificateThumbprint = certificateThumbprint,
            EncryptedToken = ProtectedData.Protect(Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser),
        };

        await using var db = await contextFactory.CreateDbContextAsync();
        db.RemoteMachines.Add(machine);
        await db.SaveChangesAsync();

        return machine;
    }

    public async Task RemoveAsync(int machineId)
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        await db.RemoteMachines.Where(m => m.Id == machineId).ExecuteDeleteAsync();
    }

    /// <summary>Decrypts the access token. Only works for the Windows user who paired the machine.</summary>
    public static string ReadToken(RemoteMachine machine) =>
        Encoding.UTF8.GetString(ProtectedData.Unprotect(machine.EncryptedToken, null, DataProtectionScope.CurrentUser));
}
