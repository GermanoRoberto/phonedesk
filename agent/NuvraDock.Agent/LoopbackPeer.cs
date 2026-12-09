using System.Globalization;
using System.Net;
using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Connections.Features;

namespace PhoneBox.Agent;

public enum PeerOwner { Same, Other, Unknown }

/// <summary>
/// Which OS account opened a loopback connection to the agent. Loopback ports are shared by every account on the
/// computer, so the Studio port refuses a connection that the operating system shows belongs to another user.
/// Linux reads the socket owner from /proc/net/tcp; Windows maps the connection to its process (GetExtendedTcpTable)
/// and compares the process's user SID. macOS gives no reliable answer without root (lsof cannot see other users'
/// sockets), so it reports Unknown and the Studio key (<see cref="StudioAuth"/>) is the protection there.
/// The answer is cached per connection (keep-alive reuses it).
/// </summary>
public static class LoopbackPeer
{
    private const string CacheKey = "nuvradock.peer";

    public static PeerOwner Of(HttpContext ctx)
    {
        var items = ctx.Features.Get<IConnectionItemsFeature>()?.Items;
        if (items is not null && items.TryGetValue(CacheKey, out var cached) && cached is PeerOwner known) return known;
        var result = PeerOwner.Unknown;
        try
        {
            var remote = ctx.Connection.RemoteIpAddress;
            if (remote is not null && remote.IsIPv4MappedToIPv6) remote = remote.MapToIPv4();
            if (remote is not null && IPAddress.IsLoopback(remote))
                result = Check(remote, ctx.Connection.RemotePort, ctx.Connection.LocalPort);
        }
        catch { result = PeerOwner.Unknown; }
        if (items is not null) items[CacheKey] = result;
        return result;
    }

    internal static PeerOwner Check(IPAddress clientAddress, int clientPort, int serverPort)
    {
        if (OperatingSystem.IsLinux()) return Linux(clientAddress, clientPort, serverPort);
        if (OperatingSystem.IsWindows()) return Windows(clientPort, serverPort);
        return PeerOwner.Unknown;
    }

    // ---- Linux ----

    [DllImport("libc", EntryPoint = "geteuid")]
    private static extern uint GetEuid();

    private static PeerOwner Linux(IPAddress clientAddress, int clientPort, int serverPort)
    {
        var me = GetEuid();
        foreach (var file in new[] { "/proc/net/tcp", "/proc/net/tcp6" })
        {
            string text;
            try { text = File.ReadAllText(file); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
            if (FindUid(text, clientPort, serverPort) is { } uid) return uid == me ? PeerOwner.Same : PeerOwner.Other;
        }
        return PeerOwner.Unknown;
    }

    /// <summary>
    /// The uid of the client's socket in /proc/net/tcp text: the row whose local port is the client's port and whose
    /// remote port is the server's (the agent's own row has them the other way round).
    /// </summary>
    internal static uint? FindUid(string procNetTcp, int clientPort, int serverPort)
    {
        foreach (var line in procNetTcp.Split('\n'))
        {
            var cols = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (cols.Length < 10 || !cols[0].EndsWith(':')) continue;
            if (PortOf(cols[1]) != clientPort || PortOf(cols[2]) != serverPort) continue;
            if (uint.TryParse(cols[7], NumberStyles.None, CultureInfo.InvariantCulture, out var uid)) return uid;
        }
        return null;
    }

    private static int PortOf(string addressAndPort)
    {
        var colon = addressAndPort.LastIndexOf(':');
        return colon > 0 && int.TryParse(addressAndPort.AsSpan(colon + 1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var port)
            ? port : -1;
    }

    // ---- Windows ----

    private const int AfInet = 2;
    private const int TcpTableOwnerPidConnections = 4;
    private const uint ErrorInsufficientBuffer = 122;
    private const int RowSize = 24;
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint TokenQuery = 0x0008;

    [DllImport("iphlpapi.dll")]
    private static extern uint GetExtendedTcpTable(nint table, ref int size, bool order, int addressFamily, int tableClass, uint reserved);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenProcess(uint access, bool inherit, int pid);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(nint process, uint access, out nint token);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint handle);

    private static PeerOwner Windows(int clientPort, int serverPort)
    {
        if (!OperatingSystem.IsWindows()) return PeerOwner.Unknown;
        var pid = OwnerPid(ReadConnections(), clientPort, serverPort);
        if (pid is not { } p || p <= 0) return PeerOwner.Unknown;
        if (p == Environment.ProcessId) return PeerOwner.Same;
        var process = OpenProcess(ProcessQueryLimitedInformation, false, p);
        if (process == 0) return PeerOwner.Unknown;
        try
        {
            // An elevated process of the same user, or a protected one, may refuse its token: that is not proof of
            // another user, so it stays Unknown (the Studio key still applies).
            if (!OpenProcessToken(process, TokenQuery, out var token)) return PeerOwner.Unknown;
            try
            {
                using var other = new System.Security.Principal.WindowsIdentity(token);
                using var self = System.Security.Principal.WindowsIdentity.GetCurrent();
                if (other.User is null || self.User is null) return PeerOwner.Unknown;
                return other.User.Equals(self.User) ? PeerOwner.Same : PeerOwner.Other;
            }
            finally { CloseHandle(token); }
        }
        finally { CloseHandle(process); }
    }

    private static byte[] ReadConnections()
    {
        var size = 0;
        for (var attempt = 0; attempt < 4; attempt++)
        {
            var result = GetExtendedTcpTable(0, ref size, false, AfInet, TcpTableOwnerPidConnections, 0);
            if (result != ErrorInsufficientBuffer || size <= 0 || size > 16 << 20) return [];
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                result = GetExtendedTcpTable(buffer, ref size, false, AfInet, TcpTableOwnerPidConnections, 0);
                if (result == 0)
                {
                    var bytes = new byte[size];
                    Marshal.Copy(buffer, bytes, 0, size);
                    return bytes;
                }
                if (result != ErrorInsufficientBuffer) return [];
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        return [];
    }

    /// <summary>
    /// The owning process of the client end in a MIB_TCPTABLE_OWNER_PID: the row whose local port is the client's port
    /// and whose remote port is the server's. Ports are in network byte order in the low 16 bits of their DWORD.
    /// </summary>
    internal static int? OwnerPid(ReadOnlySpan<byte> table, int clientPort, int serverPort)
    {
        if (table.Length < 4) return null;
        var count = BitConverter.ToUInt32(table[..4]);
        for (long i = 0; i < count; i++)
        {
            var start = 4 + i * RowSize;
            if (start + RowSize > table.Length) break;
            var row = table.Slice((int)start, RowSize);
            var localPort = (row[8] << 8) | row[9];
            var remotePort = (row[16] << 8) | row[17];
            if (localPort == clientPort && remotePort == serverPort) return BitConverter.ToInt32(row[20..]);
        }
        return null;
    }
}
