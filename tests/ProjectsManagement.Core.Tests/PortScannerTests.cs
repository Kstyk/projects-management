using System.Net;
using System.Net.Sockets;
using ProjectsManagement.Core.Ports;

namespace ProjectsManagement.Core.Tests;

public class PortScannerTests
{
    [Theory]
    [InlineData(0x5000u, 80)]     // 80 = 0x0050, stored big-endian
    [InlineData(0xB80Bu, 3000)]   // 3000 = 0x0BB8
    [InlineData(0xFFFFu, 65535)]
    public void Converts_ports_from_network_byte_order(uint stored, int expected)
    {
        Assert.Equal(expected, PortScanner.ToHostPort(stored));
    }

    [Fact]
    public void Finds_a_port_this_process_is_listening_on()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var entries = PortScanner.GetPorts();

        var entry = Assert.Single(entries, e => e.Protocol == PortProtocol.Tcp && e.LocalPort == port);
        Assert.Equal(Environment.ProcessId, entry.ProcessId);
        Assert.True(entry.IsListening);
        Assert.Null(entry.RemoteAddress);
    }
}
