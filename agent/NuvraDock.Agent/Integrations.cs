using System.Diagnostics;
using System.Net.Sockets;

namespace PhoneBox.Agent;

/// <summary>
/// What the Studio's "Apps e jogos" panel shows: which of OBS, Steam, Spotify, Discord and Plex are on this computer,
/// running and connected, and what is still missing. Read only when the Studio asks (local port only).
/// </summary>
internal static class Integrations
{
    internal static bool Running(params string[] names)
    {
        foreach (var n in names)
        {
            Process[] ps = [];
            try { ps = Process.GetProcessesByName(n); }
            catch { }
            var any = ps.Length > 0;
            foreach (var p in ps) p.Dispose();
            if (any) return true;
        }
        return false;
    }

    internal static async Task<bool> PortOpenAsync(int port, int timeoutMs = 300)
    {
        try
        {
            using var c = new TcpClient();
            using var cts = new CancellationTokenSource(timeoutMs);
            await c.ConnectAsync("127.0.0.1", port, cts.Token);
            return c.Connected;
        }
        catch { return false; }
    }

    /// <summary>The port of an OBS WebSocket address ("ws://127.0.0.1:4455"), when it is on this computer.</summary>
    internal static int? LocalPort(string? url)
    {
        if (!Uri.TryCreate(string.IsNullOrWhiteSpace(url) ? "ws://127.0.0.1:4455" : url, UriKind.Absolute, out var u)) return null;
        return u.IsLoopback ? (u.Port > 0 ? u.Port : 4455) : null;
    }

    internal static async Task<object> SnapshotAsync(AgentConfig cfg, ObsMonitor obs, SteamLibrary steam, string spotifyRedirect)
    {
        var o = obs.Snapshot();
        var obsPort = LocalPort(cfg.Obs.Url);
        var steamGames = steam.Installed();
        return new
        {
            obs = new
            {
                running = Running("obs64", "obs32", "obs"),
                websocket = obsPort is { } port ? await PortOpenAsync(port) : (bool?)null,
                enabled = cfg.Obs.Enabled,
                hasPassword = !string.IsNullOrEmpty(cfg.Obs.Password),
                connected = o.Connected,
                error = cfg.Obs.Enabled && !o.Connected ? o.Error : null,
                scenes = o.Connected ? o.Scenes : [],
                mic = o.Connected ? o.MicName : null,
            },
            steam = new
            {
                found = steamGames.Count > 0 || Running("steam"),
                running = Running("steam", "steamwebhelper"),
                games = steamGames,
            },
            spotify = new
            {
                running = Running("Spotify", "spotify"),
                configured = !string.IsNullOrWhiteSpace(cfg.Controls.SpotifyClientId) || !string.IsNullOrWhiteSpace(cfg.Controls.SpotifyToken),
                redirectUri = spotifyRedirect,
            },
            discord = new
            {
                running = Running("Discord", "discord"),
                configured = cfg.Discord.Enabled && !string.IsNullOrWhiteSpace(cfg.Discord.ClientId),
            },
            plex = new
            {
                running = Running("Plex", "Plex Media Server", "plexmediaserver"),
                configured = !string.IsNullOrWhiteSpace(cfg.Controls.PlexUrl) && !string.IsNullOrWhiteSpace(cfg.Controls.PlexToken),
            },
        };
    }
}
