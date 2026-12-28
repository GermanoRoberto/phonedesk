using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace PhoneBox.Agent;

/// <summary>What <c>/api/games/now</c> sends: the game being played, or <see cref="Playing"/> false.</summary>
/// <param name="Source">steam, epic, gog, ubisoft, ea, riot, battlenet or xbox.</param>
/// <param name="Key">Changes when the game changes: the phone adds it to the cover address so an old cover is not reused.</param>
/// <param name="Since">When the game was opened (Unix ms); when the system does not say, when the agent first saw it.</param>
public sealed record GameNowView(bool Playing, string? Source, string? Name, string? Key, long Since, bool Cover, string? CoverShape);

/// <summary>
/// "Playing now" for the phone's Game screen: the game running on this computer, from the Steam client
/// (RunningAppID, see <see cref="SteamLibrary.Running"/>), the Epic Games launcher (its install manifests, matched against
/// the programs running) or the Xbox app / PC Game Pass (programs running from an XboxGames folder, named by the game's
/// MicrosoftGame.config). Games of newer Epic launchers, the EA app, Ubisoft Connect, GOG, Riot and Battle.net are the ones
/// <see cref="GameLibrary"/> finds installed, matched by their folder. Nothing is sent to the internet and nothing needs a widget or a setting.
/// <para>
/// Results are kept for <see cref="CacheMs"/>, so several phones (and a phone asking every few seconds) share one look.
/// Epic manifests are read again at most every minute. Covers: Steam's library cache, the Xbox game's own logo inside
/// its Content folder (checked to stay inside it), the cover the Games screen already keeps, or the program's icon.
/// </para>
/// </summary>
public sealed class GameNow(SteamLibrary steam, GameLibrary library, ILogger<GameNow> log)
{
    internal const int CacheMs = 3000;
    internal const long MaxCoverBytes = 4 << 20;
    private const long MaxManifestBytes = 1 << 20, MaxGameConfigBytes = 1 << 20;

    private readonly Lock _gate = new();
    private Found? _last;
    private long _lastAt = -(1L << 40);
    private string? _sinceKey;
    private long _since;
    private List<EpicGame> _epic = [];
    private long _epicAt = -(1L << 40);

    /// <summary>A game found running: <see cref="CoverFile"/> is a file to serve, <see cref="IconExe"/> a program whose icon to serve.</summary>
    internal sealed record Found(string Source, string Id, string Name, string? CoverFile, string? IconExe, string? CoverShape)
    {
        /// <summary>The game's programs running now, to know when it was opened.</summary>
        public IReadOnlyList<int> Pids { get; init; } = [];
    }
    internal sealed record EpicGame(string Name, string AppName, string Folder);

    /// <summary>Overridable for tests: the running programs (process id, full path, or only the file name when Windows does not give the path).</summary>
    internal Func<IEnumerable<(int Pid, string Path)>> Programs { get; init; } = RunningPrograms;
    /// <summary>Overridable for tests: when a program was opened (Unix ms), or null when the system does not say.</summary>
    internal Func<int, long?> OpenedAt { get; init; } = StartTime;
    /// <summary>Overridable for tests: Epic's manifests folder.</summary>
    internal Func<string?> EpicManifests { get; init; } = DefaultEpicManifests;
    internal Func<long> Clock { get; init; } = () => Environment.TickCount64;

    public GameNowView View()
    {
        var found = Current();
        if (found is null) return new GameNowView(false, null, null, null, 0, false, null);
        long since;
        lock (_gate) since = _since;
        return new GameNowView(true, found.Source, found.Name, found.Source + "-" + found.Id, since,
            found.CoverFile is not null || found.IconExe is not null, found.CoverShape);
    }

    /// <summary>The cover of the game running now (never of another game): bytes and content type, or null.</summary>
    public (byte[] Bytes, string Type)? Cover()
    {
        var found = Current();
        if (found is null) return null;
        if (found.CoverFile is { } file)
        {
            try
            {
                var info = new FileInfo(file);
                if (!info.Exists || info.Length > MaxCoverBytes) return null;
                var type = file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg";
                return (File.ReadAllBytes(file), type);
            }
            catch { return null; }
        }
        if (found.IconExe is { } exe && ShortcutIcons.Icon(new Shortcut { Cmd = "\"" + exe + "\"" }) is { } png) return (png, "image/png");
        return null;
    }

    private Found? Current()
    {
        lock (_gate)
        {
            if (Clock() - _lastAt < CacheMs) return _last;
        }
        Found? found = null;
        try { found = Look(); }
        catch (Exception ex) { log.LogDebug("games now: {Msg}", ex.Message); }
        // from the system, not from when we first looked: that would start again whenever the agent restarts
        long? opened = null;
        foreach (var pid in found?.Pids ?? [])
            if (OpenedAt(pid) is { } at && (opened is null || at < opened)) opened = at;
        lock (_gate)
        {
            _last = found;
            _lastAt = Clock();
            var key = found is null ? null : found.Source + "-" + found.Id;
            if (key != _sinceKey)
            {
                _sinceKey = key;
                _since = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            }
            if (opened is not null) _since = opened.Value;
        }
        return found;
    }

    private Found? Look()
    {
        var programs = Programs().ToList();
        if (steam.Running() is { } s)
        {
            var folder = string.IsNullOrWhiteSpace(s.InstallDir) ? null : "\\steamapps\\common\\" + s.InstallDir + "\\";
            return new Found("steam", s.Id, s.Name, s.Cover,
                null, s.Cover is null ? null : Path.GetFileName(s.Cover).StartsWith("header", StringComparison.OrdinalIgnoreCase) ? "wide" : "tall")
            {
                Pids = folder is null ? [] : [.. programs.Where(p => p.Path.Contains(folder, StringComparison.OrdinalIgnoreCase)).Select(p => p.Pid)],
            };
        }
        var epic = EpicGames();
        List<Found> candidates = [];
        foreach (var (pid, path) in programs)
        {
            if (FromXbox(path) is { } x) { candidates.Add(x with { Pids = [pid] }); continue; }
            foreach (var g in epic)
            {
                if (path.StartsWith(g.Folder, StringComparison.OrdinalIgnoreCase))
                {
                    candidates.Add(new Found("epic", g.AppName, g.Name, null, path, "square") { Pids = [pid] });
                    break;
                }
            }
        }
        if (candidates.Count == 0) return FromLibrary(programs, library.InstalledElsewhere());
        // a game usually runs more than one program (launcher, crash handler): the first one is enough, they share the name
        var first = candidates[0];
        return first with { Pids = [.. candidates.Where(c => c.Source == first.Source && c.Id == first.Id).SelectMany(c => c.Pids)] };
    }

    /// <summary>
    /// The installed game (Epic without manifests, EA app, Ubisoft, GOG, Riot, Battle.net) with a program running from its folder. Programs that also
    /// run without the game (launchers, anti-cheat services, crash handlers) do not count. A program whose path Windows does
    /// not give (some anti-cheats protect it) is matched by the file name of the game's own program.
    /// </summary>
    private Found? FromLibrary(List<(int Pid, string Path)> programs, IEnumerable<GameLibrary.Entry> installed)
    {
        // the deepest folder first, so a game inside another one's folder is itself
        var games = installed.OrderByDescending(g => g.Folder?.Length ?? 0).ToList();
        if (games.Count == 0) return null;
        GameLibrary.Entry? game = null;
        string? exe = null;
        List<int> pids = [];
        foreach (var (pid, raw) in programs)
        {
            var path = raw.Replace('/', '\\');
            var file = FileName(path);
            if (IsHelper(file)) continue;
            var hasPath = file.Length < path.Length;
            var match = games.FirstOrDefault(g => hasPath
                ? g.Folder is not null && path.StartsWith(g.Folder, StringComparison.OrdinalIgnoreCase)
                : g.Icon is not null && FileName(g.Icon.Replace('/', '\\')).Equals(file, StringComparison.OrdinalIgnoreCase));
            if (match is null || (game is not null && match != game)) continue;
            game = match;
            if (hasPath) exe ??= raw;
            pids.Add(pid);
        }
        if (game is null) return null;
        var kept = library.KeptCover(game);
        return new Found(game.Source, game.Key, game.Name, kept?.File, kept is null ? game.Icon ?? exe : null, kept?.Shape ?? "square") { Pids = pids };
    }

    private static string FileName(string path) => path[(path.LastIndexOf('\\') + 1)..];

    private static readonly string[] HelperNames =
        ["launcher", "anticheat", "crash", "uninst", "cleanup", "touchup", "updater", "redist", "leagueclient", "riotclient"];

    /// <summary>A program in a game's folder that is not the game: it may run before it, after it or without it.</summary>
    internal static bool IsHelper(string file) => HelperNames.Any(h => file.Contains(h, StringComparison.OrdinalIgnoreCase));

    /// <summary>Epic's installed games from its manifests (*.item, JSON), read again at most every minute.</summary>
    private List<EpicGame> EpicGames()
    {
        lock (_gate)
        {
            if (Clock() - _epicAt < 60_000) return _epic;
        }
        List<EpicGame> games = [];
        try
        {
            if (EpicManifests() is { } dir && Directory.Exists(dir))
            {
                foreach (var file in Directory.EnumerateFiles(dir, "*.item"))
                {
                    try
                    {
                        if (new FileInfo(file).Length > MaxManifestBytes) continue;
                        if (ParseEpicManifest(File.ReadAllText(file)) is { } g) games.Add(g);
                    }
                    catch { }
                }
            }
        }
        catch { }
        lock (_gate)
        {
            _epic = games;
            _epicAt = Clock();
        }
        return games;
    }

    internal static EpicGame? ParseEpicManifest(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        string? Str(string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        if (r.TryGetProperty("bIsIncompleteInstall", out var inc) && inc.ValueKind == JsonValueKind.True) return null;
        if (r.TryGetProperty("AppCategories", out var cats) && cats.ValueKind == JsonValueKind.Array
            && !cats.EnumerateArray().Any(c => c.ValueKind == JsonValueKind.String && c.GetString() == "games")) return null;
        var name = Str("DisplayName");
        var folder = Str("InstallLocation");
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(folder)) return null;
        folder = folder.Replace('/', '\\').TrimEnd('\\') + "\\";
        if (folder.Length < 4) return null; // never a whole drive
        return new EpicGame(name.Trim(), Str("AppName") ?? name.Trim(), folder);
    }

    /// <summary>
    /// A program running from <c>X:\XboxGames\&lt;game&gt;\…</c> (where the Xbox app installs PC Game Pass and Microsoft Store
    /// games): the game's name and logo from its <c>Content\MicrosoftGame.config</c>, or null.
    /// </summary>
    internal static Found? FromXbox(string path)
    {
        const string marker = "\\XboxGames\\";
        var at = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (at < 0) return null;
        var rest = path[(at + marker.Length)..];
        var slash = rest.IndexOf('\\');
        if (slash <= 0) return null;
        var folderName = rest[..slash];
        if (folderName.Equals("GameSave", StringComparison.OrdinalIgnoreCase)) return null;
        var content = path[..(at + marker.Length)] + folderName + "\\Content";
        string name = folderName;
        string? logo = null;
        try
        {
            var config = Path.Combine(content, "MicrosoftGame.config");
            var info = new FileInfo(config);
            if (info.Exists && info.Length <= MaxGameConfigBytes)
            {
                var (n, l) = ParseGameConfig(File.ReadAllText(config));
                if (n is not null) name = n;
                if (l is not null) logo = SafeInside(content, l);
            }
        }
        catch { }
        return new Found("xbox", folderName, name, logo, logo is null ? path : null, "square");
    }

    /// <summary>The display name (unless it is an ms-resource reference) and the largest logo named in MicrosoftGame.config.</summary>
    internal static (string? Name, string? Logo) ParseGameConfig(string xml)
    {
        var doc = XDocument.Parse(xml);
        var visuals = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "ShellVisuals");
        if (visuals is null) return (null, null);
        var name = (string?)visuals.Attribute("DefaultDisplayName");
        if (name is not null && (name.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase) || name.Trim().Length == 0)) name = null;
        string? logo = null;
        foreach (var attr in new[] { "Square480x480Logo", "Square150x150Logo", "StoreLogo", "Square44x44Logo" })
        {
            if ((string?)visuals.Attribute(attr) is { Length: > 0 } v) { logo = v; break; }
        }
        return (name?.Trim(), logo);
    }

    /// <summary>A file named relative to <paramref name="folder"/> that really is inside it (no "..", no other drive), with an image extension.</summary>
    internal static string? SafeInside(string folder, string relative)
    {
        try
        {
            if (!relative.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && !relative.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)) return null;
            var root = Path.GetFullPath(folder).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(Path.Combine(root, relative.Replace('\\', Path.DirectorySeparatorChar)));
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return null;
            return File.Exists(full) ? full : null;
        }
        catch { return null; }
    }

    private static string? DefaultEpicManifests()
    {
        if (!OperatingSystem.IsWindows()) return null;
        var data = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        return data.Length == 0 ? null : Path.Combine(data, "Epic", "EpicGamesLauncher", "Data", "Manifests");
    }

    /// <summary>The programs running on Windows, by full path, or by file name when Windows does not give the path (protected programs).</summary>
    private static IEnumerable<(int Pid, string Path)> RunningPrograms()
    {
        if (!OperatingSystem.IsWindows()) yield break;
        Process[] all;
        try { all = Process.GetProcesses(); } catch { yield break; }
        foreach (var p in all)
        {
            int pid;
            string path;
            try
            {
                pid = p.Id;
                if (pid <= 4) continue;
                path = ImagePath(pid) ?? p.ProcessName + ".exe";
            }
            catch { continue; }
            finally { p.Dispose(); }
            yield return (pid, path);
        }
    }

    private static long? StartTime(int pid)
    {
        if (!OperatingSystem.IsWindows()) return null;
        var h = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, pid);
        if (h == 0) return null;
        try
        {
            if (!GetProcessTimes(h, out var created, out _, out _, out _) || created <= 0) return null;
            var at = DateTimeOffset.FromFileTime(created).ToUnixTimeMilliseconds();
            return Math.Min(at, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        }
        catch { return null; }
        finally { CloseHandle(h); }
    }

    private static string? ImagePath(int pid)
    {
        var h = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, pid);
        if (h == 0) return null;
        try
        {
            var sb = new StringBuilder(1024);
            var size = sb.Capacity;
            return QueryFullProcessImageName(h, 0, sb, ref size) ? sb.ToString() : null;
        }
        finally { CloseHandle(h); }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(nint h, int flags, StringBuilder name, ref int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessTimes(nint h, out long created, out long exited, out long kernel, out long user);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint h);
}
