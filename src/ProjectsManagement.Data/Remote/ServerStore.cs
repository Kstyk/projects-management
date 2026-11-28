using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace ProjectsManagement.Data.Remote;

/// <summary>Servers managed without an agent. Passwords are encrypted for the current Windows user.</summary>
public sealed class ServerStore(IDbContextFactory<AppDbContext> contextFactory)
{
    public async Task<List<ServerConnection>> GetAllAsync()
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        return await db.Servers.AsNoTracking().OrderBy(s => s.Name).ToListAsync();
    }

    /// <param name="credential"><c>null</c> to connect with the current Windows account.</param>
    public async Task<ServerConnection> AddAsync(string name, string hostName, ServerProtocol protocol, NetworkCredential? credential)
    {
        var server = new ServerConnection
        {
            Name = name,
            HostName = hostName,
            Protocol = protocol,
            UserName = credential is null ? null : FullUserName(credential),
            EncryptedPassword = credential is null
                ? null
                : ProtectedData.Protect(Encoding.UTF8.GetBytes(credential.Password), null, DataProtectionScope.CurrentUser),
        };

        await using var db = await contextFactory.CreateDbContextAsync();
        db.Servers.Add(server);
        await db.SaveChangesAsync();

        return server;
    }

    public async Task RemoveAsync(int serverId)
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        await db.Servers.Where(s => s.Id == serverId).ExecuteDeleteAsync();
    }

    /// <summary>The stored login, or <c>null</c> for "use my Windows account".</summary>
    public static NetworkCredential? ReadCredential(ServerConnection server)
    {
        if (server.UserName is null || server.EncryptedPassword is null)
        {
            return null;
        }

        var password = Encoding.UTF8.GetString(
            ProtectedData.Unprotect(server.EncryptedPassword, null, DataProtectionScope.CurrentUser));

        return ParseUserName(server.UserName, password);
    }

    /// <summary>Splits <c>DOMAIN\user</c>; a plain <c>user</c> is a local account of the server.</summary>
    public static NetworkCredential ParseUserName(string userName, string password)
    {
        var separator = userName.IndexOf('\\');
        return separator < 0
            ? new NetworkCredential(userName, password)
            : new NetworkCredential(userName[(separator + 1)..], password, userName[..separator]);
    }

    private static string FullUserName(NetworkCredential credential) =>
        string.IsNullOrEmpty(credential.Domain) ? credential.UserName : $@"{credential.Domain}\{credential.UserName}";
}
