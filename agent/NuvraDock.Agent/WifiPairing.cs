using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace PhoneBox.Agent;

/// <summary>
/// Pairing a phone over Wi-Fi without a cable (Android 11+, Developer options › Wireless debugging › Pair device with
/// pairing code). The user types only the 6-digit code in the Studio: the agent finds the phone's pairing service and,
/// after pairing, its connect port with <c>adb mdns services</c>, so nobody has to copy an address or a port.
/// </summary>
internal static class WifiPairing
{
    /// <summary>What the Studio shows. <see cref="Status"/>: ok, no-adb, bad-code, bad-target, not-found, several,
    /// pair-failed, connect-failed.</summary>
    public sealed record Result(string Status, string? Detail = null, string? Serial = null, string? Model = null,
        string? Target = null, IReadOnlyList<string>? Choices = null);

    /// <summary>
    /// The pairing services in <c>adb mdns services</c> output ("name  _adb-tls-pairing._tcp  ip:port"). The name of a
    /// pairing service is not the phone's serial, so it is not checked; only IPv4 addresses on a private network count.
    /// </summary>
    internal static List<(string Name, string Ip, int Port)> ParsePairingServices(string output)
    {
        var list = new List<(string, string, int)>();
        foreach (var line in output.Split('\n'))
        {
            var parts = line.Split([' ', '\t', '\r'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3 || !parts.Any(x => x.StartsWith("_adb-tls-pairing._tcp", StringComparison.Ordinal))) continue;
            if (TryTarget(parts[^1], out var ip, out var port) && !list.Any(e => e.Item2 == ip && e.Item3 == port))
                list.Add((parts[0], ip, port));
        }
        return list;
    }

    /// <summary>"ip:port" with a private IPv4 address (the phone on this network or on Tailscale) and a valid port.</summary>
    internal static bool TryTarget(string? text, out string ip, out int port)
    {
        ip = ""; port = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var t = text.Trim();
        var colon = t.LastIndexOf(':');
        if (colon <= 0 || !int.TryParse(t[(colon + 1)..], out port) || port is <= 0 or > 65535) return false;
        if (!IPAddress.TryParse(t[..colon], out var addr) || addr.AddressFamily != AddressFamily.InterNetwork
            || IPAddress.IsLoopback(addr) || !Lan.IsPrivateLanRemote(addr)) return false;
        ip = addr.ToString();
        return true;
    }

    internal static bool IsCode(string? code) => code is not null && Regex.IsMatch(code, @"\A[0-9]{6}\z");

    /// <summary>"Successfully paired to 192.168.0.20:37123 [guid=adb-R58N123-AbCdEf]": the service name in the guid,
    /// or null when adb did not say it paired.</summary>
    internal static string? PairedGuid(string output, out bool paired)
    {
        paired = output.Contains("Successfully paired", StringComparison.OrdinalIgnoreCase);
        var m = Regex.Match(output, @"guid=([A-Za-z0-9._-]+)");
        return m.Success ? m.Groups[1].Value : null;
    }

    public static async Task<Result> PairAsync(ConfigStore cfg, AdbReverse adbReverse, string? code, string? target, CancellationToken ct)
    {
        var adb = AdbReverse.FindAdb(cfg.Get().AdbPath);
        if (adb is null) return new("no-adb");
        code = code?.Trim().Replace(" ", "");
        if (!IsCode(code)) return new("bad-code");

        string ip; int port;
        if (!string.IsNullOrWhiteSpace(target))
        {
            if (!TryTarget(target, out ip, out port)) return new("bad-target");
        }
        else
        {
            var found = ParsePairingServices(await AdbReverse.Adb(adb, "mdns services", ct, anyExit: true, timeoutSec: 6));
            if (found.Count == 0) return new("not-found");
            if (found.Count > 1) return new("several", Choices: found.Select(f => $"{f.Ip}:{f.Port}").ToList());
            (ip, port) = (found[0].Ip, found[0].Port);
        }

        var pair = await AdbReverse.AdbResult(adb, $"pair {ip}:{port} {code}", ct, timeoutSec: 20);
        var output = (pair.Output + "\n" + pair.Error).Trim();
        var guid = PairedGuid(output, out var paired);
        if (!paired) return new("pair-failed", Detail: FirstLine(output));

        // The connect service shows up a moment after pairing; adb may also connect by itself (mDNS auto-connect).
        string? connected = null;
        for (var i = 0; i < 6 && connected is null; i++)
        {
            if (i > 0) await Task.Delay(1500, ct);
            var services = AdbReverse.ParseMdnsServices(await AdbReverse.Adb(adb, "mdns services", ct, anyExit: true, timeoutSec: 6))
                .Where(s => s.Ip == ip || (guid is not null && s.Name == guid))
                .OrderBy(s => guid is not null && s.Name == guid ? 0 : 1).ToList();
            foreach (var s in services)
            {
                var t = $"{s.Ip}:{s.Port}";
                var r = await AdbReverse.AdbResult(adb, $"connect {t}", ct, timeoutSec: 10);
                var text = r.Output + r.Error;
                if (text.Contains("connected to", StringComparison.OrdinalIgnoreCase) && !text.Contains("cannot", StringComparison.OrdinalIgnoreCase)
                    && !text.Contains("failed", StringComparison.OrdinalIgnoreCase)) { connected = t; break; }
            }
        }
        if (connected is null) return new("connect-failed");

        var serial = (await AdbReverse.Adb(adb, ["-s", connected, "shell", "getprop", "ro.serialno"], ct, anyExit: true)).Trim();
        var model = (await AdbReverse.Adb(adb, ["-s", connected, "shell", "getprop", "ro.product.model"], ct, anyExit: true)).Trim();
        if (serial.Length > 0 && !serial.Contains(' ')) await adbReverse.RememberPairedPhoneAsync(serial, connected, ct);
        return new("ok", Serial: serial, Model: model.Length > 0 && !model.Contains("error", StringComparison.OrdinalIgnoreCase) ? model : null, Target: connected);
    }

    private static string FirstLine(string s)
    {
        var line = s.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "";
        return line.Length > 200 ? line[..200] : line;
    }
}
public sealed record WifiPairRequest(string? Code, string? Target);
