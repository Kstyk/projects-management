using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using ProjectsManagement.Core.Interop;
using ProjectsManagement.Core.Processes;

namespace ProjectsManagement.Core.Ports;

/// <summary>
/// Lists TCP and UDP sockets together with the process that owns them,
/// the same data <c>netstat -ano</c> shows, read directly from the IP Helper API.
/// </summary>
public static class PortScanner
{
    public static IReadOnlyList<PortEntry> GetPorts()
    {
        var processes = ProcessDirectory.Snapshot();
        var entries = new List<PortEntry>();

        foreach (var row in ReadTcpTable<NativeMethods.TcpRowIPv4>(NativeMethods.AfInet))
        {
            entries.Add(CreateTcpEntry(
                processes,
                new IPAddress(row.LocalAddress), row.LocalPort,
                new IPAddress(row.RemoteAddress), row.RemotePort,
                (TcpState)row.State, (int)row.OwningPid));
        }

        foreach (var row in ReadTcpTable<NativeMethods.TcpRowIPv6>(NativeMethods.AfInet6))
        {
            entries.Add(CreateTcpEntry(
                processes,
                new IPAddress(row.LocalAddress, row.LocalScopeId), row.LocalPort,
                new IPAddress(row.RemoteAddress, row.RemoteScopeId), row.RemotePort,
                (TcpState)row.State, (int)row.OwningPid));
        }

        foreach (var row in ReadUdpTable<NativeMethods.UdpRowIPv4>(NativeMethods.AfInet))
        {
            entries.Add(CreateUdpEntry(processes, new IPAddress(row.LocalAddress), row.LocalPort, (int)row.OwningPid));
        }

        foreach (var row in ReadUdpTable<NativeMethods.UdpRowIPv6>(NativeMethods.AfInet6))
        {
            entries.Add(CreateUdpEntry(
                processes, new IPAddress(row.LocalAddress, row.LocalScopeId), row.LocalPort, (int)row.OwningPid));
        }

        return entries
            .OrderBy(entry => entry.LocalPort)
            .ThenBy(entry => entry.Protocol)
            .ToList();
    }

    /// <summary>The API stores ports in network byte order (big-endian) in the low 16 bits.</summary>
    public static int ToHostPort(uint networkOrderPort) =>
        (int)(((networkOrderPort & 0xFF) << 8) | ((networkOrderPort >> 8) & 0xFF));

    private static PortEntry CreateTcpEntry(
        ProcessDirectory processes,
        IPAddress localAddress,
        uint localPort,
        IPAddress remoteAddress,
        uint remotePort,
        TcpState state,
        int processId)
    {
        // A listening socket has no peer; showing "0.0.0.0:0" there is just noise.
        var hasRemote = state != TcpState.Listen;

        return new PortEntry(
            PortProtocol.Tcp,
            localAddress,
            ToHostPort(localPort),
            hasRemote ? remoteAddress : null,
            hasRemote ? ToHostPort(remotePort) : null,
            state,
            processId,
            processes.GetName(processId),
            processes.GetPath(processId));
    }

    private static PortEntry CreateUdpEntry(
        ProcessDirectory processes, IPAddress localAddress, uint localPort, int processId) =>
        new(
            PortProtocol.Udp,
            localAddress,
            ToHostPort(localPort),
            RemoteAddress: null,
            RemotePort: null,
            State: null,
            processId,
            processes.GetName(processId),
            processes.GetPath(processId));

    private static List<TRow> ReadTcpTable<TRow>(int addressFamily) where TRow : struct =>
        ReadTable<TRow>((byte[] buffer, ref int size) => NativeMethods.GetExtendedTcpTable(
            buffer, ref size, false, addressFamily, NativeMethods.TcpTableClass.OwnerPidAll, 0));

    private static List<TRow> ReadUdpTable<TRow>(int addressFamily) where TRow : struct =>
        ReadTable<TRow>((byte[] buffer, ref int size) => NativeMethods.GetExtendedUdpTable(
            buffer, ref size, false, addressFamily, NativeMethods.UdpTableClass.OwnerPid, 0));

    private delegate int TableReader(byte[] buffer, ref int size);

    /// <summary>
    /// Calls the API until the buffer is big enough (the table can grow between calls),
    /// then reinterprets the bytes as rows. Layout: a DWORD row count followed by the rows.
    /// </summary>
    private static List<TRow> ReadTable<TRow>(TableReader read) where TRow : struct
    {
        var size = 0;
        byte[] buffer;
        int result;

        do
        {
            buffer = new byte[size];
            result = read(buffer, ref size);
        }
        while (result == NativeMethods.ErrorInsufficientBuffer);

        if (result != NativeMethods.ErrorSuccess)
        {
            return [];
        }

        var rowCount = BitConverter.ToInt32(buffer, 0);
        var rowBytes = buffer.AsSpan(sizeof(int), rowCount * Marshal.SizeOf<TRow>());

        return [.. MemoryMarshal.Cast<byte, TRow>(rowBytes)];
    }
}
