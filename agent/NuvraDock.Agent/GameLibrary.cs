using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace PhoneBox.Agent;

/// <summary>A game installed on this computer, as the panel's Games screen shows it.</summary>
/// <param name="Id">"source:id", e.g. steam:620, epic:Fortnite, gog:1207658924. The phone sends it back to start the game.</param>
/// <param name="Source">steam, epic, gog, ubisoft, ea, riot, battlenet or xbox.</param>
/// <param name="LastPlayed">Unix seconds, Steam only (the other launchers do not say); 0 = unknown.</param>
/// <param name="State">ready, update, updating or paused (Steam); ready for the others.</param>
/// <param name="CoverShape">tall (a 600x900 cover), wide (a header) or icon (the program's icon, drawn small).</param>
public sealed record LibraryGame(string Id, string Source, string Name, long LastPlayed, string State, double? Progress, bool Cover, string? CoverShape);

/// <param name="Enabled">False while the Games screen is not chosen in the Studio: then nothing is read.</param>
public sealed record GameLibraryView(bool Enabled, bool Found, IReadOnlyList<LibraryGame> Games);

/// <summary>
/// Every game installed on this computer, for the panel's Games screen: Steam (its own files, see <see cref="SteamLibrary"/>),
/// Epic (its install manifests, or what a newer launcher registers in Windows), GOG, Ubisoft Connect, the EA app, Riot and Battle.net (what they register in Windows) and
/// the Xbox app / PC Game Pass (the XboxGames folders). Nothing needs an account.
/// <para>
/// Read only while the Games screen is chosen, at most every <see cref="ScanMs"/>. Covers: Steam's library cache, else (with
/// "Look up covers on the internet", on by default) the cover of the same game in the Steam store, found by its exact name
/// and kept on this computer, else the program's icon. Only the game's name goes to the Steam store.
/// </para>
/// <para>
/// Starting a game is off by default (<see cref="DisplayConfig.GamesLaunch"/>). The phone sends only an id; the agent starts
/// a game from the list it reads right then, with a command built from that list, never from text in the request.
/// </para>
/// </summary>
public sealed class GameLibrary(ConfigStore config, SteamLibrary steam, ILogger<GameLibrary> log)
{
    internal const int ScanMs = 30_000, PlayingScanMs = 300_000;
    internal const long MaxCoverBytes = 4 << 20, MaxConfigBytes = 1 << 20;
    private static readonly TimeSpan RetryMissingCover = TimeSpan.FromDays(7);

    /// <summary>A game found by a reader. <see cref="Launch"/> is how to start it; <see cref="Icon"/> a program or image for its picture;
    /// <see cref="Folder"/> where it is installed (see <see cref="GameFolder"/>), to know when it is running (<see cref="GameNow"/>).</summary>
    internal sealed record Entry(string Source, string Key, string Name, Launcher? Launch, string? Icon, string? Folder = null);

    /// <summary>How to start a game: a URL handed to the system, or a program with arguments.</summary>
    internal sealed record Launcher(string? Url, string? Exe, IReadOnlyList<string> Args, string? WorkDir);

    private readonly Lock _gate = new();
    private List<Entry> _others = [];
    private long _othersAt = -(1L << 40);
    private readonly SemaphoreSlim _scan = new(1, 1);
    private readonly Dictionary<string, (string? Path, DateTime At)> _coverLookups = [];
    private readonly HashSet<string> _lookingUp = [];

    private static readonly HttpClient Http = CreateHttp();
    private static HttpClient CreateHttp()
    {
        var c = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) };
        c.MaxResponseContentBufferSize = MaxCoverBytes;
        c.DefaultRequestHeaders.UserAgent.ParseAdd("NuvraDock/1.0");
        return c;
    }

    /// <summary>Overridable for tests: the launchers other than Steam.</summary>
    internal Func<IEnumerable<Entry>> ReadOthers { get; init; } = DefaultOthers;
    /// <summary>Overridable for tests: starts a process (tests record it).</summary>
    internal Action<ProcessStartInfo> StartProcess { get; init; } = psi => { using var p = Process.Start(psi); };
    internal Func<long> Clock { get; init; } = () => Environment.TickCount64;
    internal string CoverDir { get; init; } = Path.Combine(AppPaths.LocalDir, "game-covers");

    public bool Wanted() => SteamLibrary.PanelScreen(config.Get());

    public GameLibraryView View()
    {
        if (!Wanted()) return new GameLibraryView(false, false, []);
        var games = new List<LibraryGame>();
        var steamView = steam.View();
        var steamNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in steamView.Games)
        {
            steamNames.Add(Normalize(g.Name));
            games.Add(new LibraryGame("steam:" + g.Id, "steam", g.Name, g.LastPlayed, g.State, g.Progress, g.Cover, "tall"));
        }
        var others = Others()
            .Where(e => !steamNames.Contains(Normalize(e.Name)))
            .OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase);
        foreach (var e in others)
        {
            var id = e.Source + ":" + e.Key;
            var found = CachedCover(id);
            if (found is null && SearchCovers()) StartCoverLookup(id, e.Name);
            games.Add(new LibraryGame(id, e.Source, e.Name, 0, "ready", null, found is not null || e.Icon is not null,
                found is not null ? (found.EndsWith("-wide.jpg", StringComparison.Ordinal) ? "wide" : "tall") : "icon"));
        }
        // Steam first, most recently played first (it is the only launcher that says); the others by name
        games = [.. games.Where(g => g.Source == "steam").OrderByDescending(g => g.LastPlayed).ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase),
                 .. games.Where(g => g.Source != "steam")];
        return new GameLibraryView(true, steamView.Found || games.Count > 0, games);
    }

    /// <summary>
    /// The installed games of the launchers <see cref="GameNow"/> does not read itself: all but Steam, Xbox and Epic's
    /// manifests (an Epic game found in the uninstall list has its <see cref="Entry.Folder"/>).
    /// Unlike <see cref="View"/> this does not need the Games screen to be chosen. Asked all the time,
    /// so the list may be up to <see cref="PlayingScanMs"/> old.
    /// </summary>
    internal IEnumerable<Entry> InstalledElsewhere() => Others(maxAge: PlayingScanMs).Where(e => e.Source is not ("steam" or "xbox") && (e.Source != "epic" || e.Folder is not null));

    /// <summary>The store cover already kept on this computer for an installed game (nothing is looked up), or null.</summary>
    internal (string File, string Shape)? KeptCover(Entry e) =>
        CachedCover(e.Source + ":" + e.Key) is { } f ? (f, f.EndsWith("-wide.jpg", StringComparison.Ordinal) ? "wide" : "tall") : null;

    private bool SearchCovers() => config.Get().Display?.GamesCoverSearch != false;

    /// <summary>The picture of an installed game: bytes and content type, or null.</summary>
    public (byte[] Bytes, string Type)? Cover(string? id)
    {
        if (!Wanted() || id is null) return null;
        var (source, key) = Split(id);
        if (source == "steam")
        {
            if (steam.CoverPath(key) is not { } p) return null;
            return ReadImage(p);
        }
        var e = Others().FirstOrDefault(x => x.Source == source && x.Key == key);
        if (e is null) return null;
        if (CachedCover(id) is { } cached && ReadImage(cached) is { } c) return c;
        if (e.Icon is null) return null;
        if (e.Icon.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || e.Icon.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)) return ReadImage(e.Icon);
        return ShortcutIcons.Icon(new Shortcut { Cmd = "\"" + e.Icon + "\"" }) is { } png ? (png, "image/png") : null;
    }

    private static (byte[] Bytes, string Type)? ReadImage(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > MaxCoverBytes) return null;
            return (File.ReadAllBytes(path), path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg");
        }
        catch { return null; }
    }

    /// <summary>A refused start: a code the phone translates (off, notinstalled, failed).</summary>
    public sealed record LaunchError(string Code, string Error);

    public LaunchError? Launch(string? deviceId, string? id)
    {
        var cfg = config.Get();
        if (!SteamLibrary.PanelScreen(cfg) || !cfg.Display.GamesLaunch)
            return new("off", "Turn on \"Open games from the phone\" in the Studio (Apps and games)");
        if (id is null) return new("notinstalled", "That game is not installed");
        var (source, key) = Split(id);
        if (source == "steam")
        {
            var refused = steam.Launch(deviceId, null, key);
            return refused is null ? null : new(refused.Code, refused.Error);
        }
        // the list read right now, not one the phone saw a while ago
        var e = Others(force: true).FirstOrDefault(x => x.Source == source && x.Key == key);
        if (e?.Launch is not { } how) return new("notinstalled", "That game is not installed");
        try
        {
            ProcessStartInfo psi;
            if (how.Url is not null) psi = new ProcessStartInfo { FileName = how.Url, UseShellExecute = true };
            else
            {
                psi = new ProcessStartInfo(how.Exe!) { UseShellExecute = false, CreateNoWindow = false };
                foreach (var a in how.Args) psi.ArgumentList.Add(a);
                if (how.WorkDir is not null) psi.WorkingDirectory = how.WorkDir;
            }
            StartProcess(psi);
            log.LogInformation("game started from the phone: {Source} {Key}", e.Source, e.Key);
            return null;
        }
        catch (Exception ex)
        {
            log.LogWarning("could not start game {Source} {Key}: {Msg}", e.Source, e.Key, ex.Message);
            return new("failed", "The game could not be started");
        }
    }

    internal static (string Source, string Key) Split(string id)
    {
        var at = id.IndexOf(':');
        return at <= 0 ? ("", "") : (id[..at], id[(at + 1)..]);
    }

    private List<Entry> Others(bool force = false, int maxAge = ScanMs)
    {
        lock (_gate)
        {
            if (!force && Clock() - _othersAt < maxAge) return _others;
        }
        if (!_scan.Wait(force ? 10_000 : 0)) { lock (_gate) return _others; }
        try
        {
            List<Entry> list = [];
            try
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in ReadOthers())
                {
                    if (string.IsNullOrWhiteSpace(e.Name) || !seen.Add(e.Source + ":" + e.Key)) continue;
                    // the same Epic game may have a manifest and an uninstall entry, with different ids
                    if (e.Source == "epic" && !seen.Add("epic name:" + Normalize(e.Name))) continue;
                    list.Add(e);
                }
            }
            catch (Exception ex) { log.LogDebug("games library: {Msg}", ex.Message); }
            lock (_gate)
            {
                _others = list;
                _othersAt = Clock();
            }
            return list;
        }
        finally { _scan.Release(); }
    }

    // ---------- covers from the Steam store ----------

    private string CoverFile(string id, bool wide) =>
        Path.Combine(CoverDir, Regex.Replace(id, "[^A-Za-z0-9._-]", "_") + (wide ? "-wide.jpg" : ".jpg"));

    /// <summary>A cover found earlier and kept on this computer, or null.</summary>
    private string? CachedCover(string id)
    {
        foreach (var wide in new[] { false, true })
        {
            var f = CoverFile(id, wide);
            if (File.Exists(f)) return f;
        }
        return null;
    }

    private void StartCoverLookup(string id, string name)
    {
        lock (_gate)
        {
            if (_coverLookups.TryGetValue(id, out var last) && DateTime.UtcNow - last.At < RetryMissingCover) return;
            if (_lookingUp.Count >= 2 || !_lookingUp.Add(id)) return; // two at a time, so a big library fills in slowly
        }
        _ = Task.Run(async () =>
        {
            string? path = null;
            try { path = await LookUpCoverAsync(id, name); }
            catch (Exception ex) { log.LogDebug("cover lookup for {Name}: {Msg}", name, ex.Message); }
            lock (_gate)
            {
                _lookingUp.Remove(id);
                _coverLookups[id] = (path, DateTime.UtcNow);
            }
        });
    }

    private async Task<string?> LookUpCoverAsync(string id, string name)
    {
        var url = "https://store.steampowered.com/api/storesearch/?l=english&cc=US&term=" + Uri.EscapeDataString(name);
        using var res = await Http.GetAsync(url);
        if (!res.IsSuccessStatusCode) return null;
        var appId = MatchStoreSearch(await res.Content.ReadAsStringAsync(), name);
        if (appId is null) return null;
        Directory.CreateDirectory(CoverDir);
        foreach (var (file, wide) in new[] { ("library_600x900.jpg", false), ("header.jpg", true) })
        {
            using var img = await Http.GetAsync($"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/{file}");
            if (!img.IsSuccessStatusCode) continue;
            var bytes = await img.Content.ReadAsByteArrayAsync();
            if (bytes.Length < 512 || bytes.Length > MaxCoverBytes || bytes[0] != 0xFF || bytes[1] != 0xD8) continue; // a JPEG
            var path = CoverFile(id, wide);
            await File.WriteAllBytesAsync(path, bytes);
            return path;
        }
        return null;
    }

    /// <summary>The app id of the store result whose name is exactly the game's (ignoring case, marks and punctuation), or null.</summary>
    internal static long? MatchStoreSearch(string json, string name)
    {
        var want = Normalize(name);
        if (want.Length == 0) return null;
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array) return null;
        foreach (var it in items.EnumerateArray())
        {
            if (it.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String && t.GetString() != "app") continue;
            if (!it.TryGetProperty("name", out var n) || n.ValueKind != JsonValueKind.String) continue;
            if (Normalize(n.GetString()!) != want) continue;
            if (it.TryGetProperty("id", out var i) && i.TryGetInt64(out var appId) && appId > 0) return appId;
        }
        return null;
    }

    /// <summary>A name for comparing: lower case, no ™ ® ©, accents or punctuation, single spaces.</summary>
    internal static string Normalize(string name)
    {
        var d = name.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        var space = false;
        foreach (var ch in d)
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(ch)) { if (space && sb.Length > 0) sb.Append(' '); sb.Append(char.ToLowerInvariant(ch)); space = false; }
            else if (char.IsWhiteSpace(ch) || ch is ':' or '-' or '–' or '—' or '_' or '.' or '/') space = true;
        }
        return sb.ToString();
    }

    // ---------- readers (Windows) ----------

    private static IEnumerable<Entry> DefaultOthers()
    {
        if (!OperatingSystem.IsWindows()) yield break;
        foreach (var reader in new Func<IEnumerable<Entry>>[] { Epic, Xbox, WindowsLaunchers })
        {
            List<Entry> part;
            try { part = reader().ToList(); } catch { continue; }
            foreach (var e in part) yield return e;
        }
    }

    private static IEnumerable<Entry> Epic()
    {
        var data = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        var dir = Path.Combine(data, "Epic", "EpicGamesLauncher", "Data", "Manifests");
        if (data.Length == 0 || !Directory.Exists(dir)) yield break;
        foreach (var file in Directory.EnumerateFiles(dir, "*.item"))
        {
            Entry? e = null;
            try
            {
                if (new FileInfo(file).Length <= MaxConfigBytes) e = ParseEpic(File.ReadAllText(file));
            }
            catch { }
            if (e is not null) yield return e;
        }
    }

    /// <summary>A game from an Epic manifest (*.item): started through the Epic launcher by its catalog ids.</summary>
    internal static Entry? ParseEpic(string json)
    {
        if (GameNow.ParseEpicManifest(json) is not { } g) return null;
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        string? Str(string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        var ns = Str("CatalogNamespace");
        var item = Str("CatalogItemId");
        if (!SafeToken(g.AppName)) return null;
        var target = SafeToken(ns) && SafeToken(item) ? $"{ns}%3A{item}%3A{g.AppName}" : g.AppName;
        string? exe = null;
        if (Str("LaunchExecutable") is { Length: > 0 } le) exe = SafeExe(g.Folder, le);
        return new Entry("epic", g.AppName, g.Name, new Launcher($"com.epicgames.launcher://apps/{target}?action=launch&silent=true", null, [], null), exe);
    }

    /// <summary>Ids that go into a URL or a command line: letters, digits and a few separators only.</summary>
    internal static bool SafeToken(string? s) => s is { Length: > 0 and <= 128 } && s.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');

    /// <summary>A program inside <paramref name="folder"/> named relative to it (no "..", must exist, .exe).</summary>
    internal static string? SafeExe(string folder, string relative)
    {
        try
        {
            if (!relative.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return null;
            var root = Path.GetFullPath(folder).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(Path.Combine(root, relative.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar)));
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full) ? full : null;
        }
        catch { return null; }
    }

    /// <summary>Games the Xbox app installed: X:\XboxGames\&lt;game&gt;\Content\MicrosoftGame.config on every fixed drive.</summary>
    private static IEnumerable<Entry> Xbox()
    {
        foreach (var drive in DriveInfo.GetDrives())
        {
            string root;
            try
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                root = Path.Combine(drive.RootDirectory.FullName, "XboxGames");
                if (!Directory.Exists(root)) continue;
            }
            catch { continue; }
            string[] dirs;
            try { dirs = Directory.GetDirectories(root); } catch { continue; }
            foreach (var dir in dirs)
            {
                var folderName = Path.GetFileName(dir);
                if (folderName.Equals("GameSave", StringComparison.OrdinalIgnoreCase)) continue;
                var content = Path.Combine(dir, "Content");
                var file = Path.Combine(content, "MicrosoftGame.config");
                Entry? e = null;
                try
                {
                    var info = new FileInfo(file);
                    if (info.Exists && info.Length <= MaxConfigBytes) e = ParseXbox(File.ReadAllText(file), folderName, content);
                }
                catch { }
                if (e is not null) yield return e;
            }
        }
    }

    /// <summary>A game from MicrosoftGame.config: started as the installed app (shell:AppsFolder\family!app).</summary>
    internal static Entry? ParseXbox(string xml, string folderName, string content)
    {
        var (name, logo) = GameNow.ParseGameConfig(xml);
        var doc = XDocument.Parse(xml);
        var identity = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "Identity");
        var pkg = (string?)identity?.Attribute("Name");
        var publisher = (string?)identity?.Attribute("Publisher");
        var app = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "Executable" && (string?)e.Attribute("Id") is { Length: > 0 });
        var appId = (string?)app?.Attribute("Id");
        Launcher? launch = null;
        if (SafeToken(pkg) && !string.IsNullOrEmpty(publisher) && SafeToken(appId))
            launch = new Launcher(null, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                [$"shell:AppsFolder\\{pkg}_{PublisherId(publisher!)}!{appId}"], null);
        var icon = logo is null ? null : GameNow.SafeInside(content, logo);
        return new Entry("xbox", folderName, name ?? folderName, launch, icon);
    }

    /// <summary>
    /// The publisher id in a package family name (the "8wekyb3d8bbwe" in Microsoft.App_8wekyb3d8bbwe): the first 8 bytes of
    /// SHA-256 of the publisher (UTF-16LE), in Crockford's base 32.
    /// </summary>
    internal static string PublisherId(string publisher)
    {
        var hash = SHA256.HashData(Encoding.Unicode.GetBytes(publisher));
        const string alphabet = "0123456789abcdefghjkmnpqrstvwxyz";
        ulong v = 0;
        for (var i = 0; i < 8; i++) v = (v << 8) | hash[i];
        var sb = new StringBuilder(13);
        // 64 bits as 13 groups of 5 (the last group padded with one zero bit)
        for (var i = 0; i < 13; i++)
        {
            var shift = 59 - i * 5;
            var idx = shift >= 0 ? (int)((v >> shift) & 31) : (int)((v << 1) & 31);
            sb.Append(alphabet[idx]);
        }
        return sb.ToString();
    }

    /// <summary>One app as Windows lists it under Uninstall (only the values the readers use).</summary>
    internal sealed record Installed(string KeyName, string? DisplayName, string? UninstallString, string? DisplayIcon, string? InstallLocation);

    private static IEnumerable<Entry> WindowsLaunchers()
    {
#if WINDOWS
        var uninstall = ReadUninstall();
        foreach (var e in Gog()) yield return e;
        foreach (var e in Ubisoft(uninstall)) yield return e;
        foreach (var e in FromUninstall(uninstall)) yield return e;
#else
        yield break;
#endif
    }

    /// <summary>Epic (launchers without the manifests folder), EA app, Riot and Battle.net games, from what they register under Uninstall.</summary>
    internal static IEnumerable<Entry> FromUninstall(IEnumerable<Installed> apps)
    {
        foreach (var a in apps)
        {
            if (string.IsNullOrWhiteSpace(a.DisplayName)) continue;
            if (a.KeyName.StartsWith("EpicGames-", StringComparison.OrdinalIgnoreCase))
            {
                if (ParseEpicInstalled(a) is { } epic) yield return epic;
                continue;
            }
            if (string.IsNullOrWhiteSpace(a.UninstallString)) continue;
            var u = a.UninstallString!;
            if (u.Contains("RiotClientServices.exe", StringComparison.OrdinalIgnoreCase) && ParseRiot(u) is { } riot)
            {
                yield return new Entry("riot", riot.Product + "." + riot.Patchline, a.DisplayName!.Trim(),
                    new Launcher(null, riot.Exe, [$"--launch-product={riot.Product}", $"--launch-patchline={riot.Patchline}"], null), IconPath(a.DisplayIcon) ?? riot.Exe,
                    GameFolder(a.InstallLocation));
            }
            else if (u.Contains("Blizzard Uninstaller", StringComparison.OrdinalIgnoreCase) && Arg(u, "--uid") is { } uid && SafeToken(uid))
            {
                if (uid.Equals("battle.net", StringComparison.OrdinalIgnoreCase)) continue; // the launcher itself
                var code = BattleNetCode(uid);
                yield return new Entry("battlenet", uid, a.DisplayName!.Trim(),
                    new Launcher("battlenet://" + (code ?? ""), null, [], null), IconPath(a.DisplayIcon), GameFolder(a.InstallLocation));
            }
            else if (u.Contains("EAInstaller", StringComparison.OrdinalIgnoreCase) && !a.DisplayName!.StartsWith("EA app", StringComparison.OrdinalIgnoreCase))
            {
                // the icon may be the uninstaller's (EAInstaller\…\Cleanup.exe): never the game, and never to be started
                var icon = IconPath(a.DisplayIcon);
                var exe = icon is not null && icon.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    && !icon.Contains("EAInstaller", StringComparison.OrdinalIgnoreCase) ? icon : null;
                var folder = GameFolder(a.InstallLocation) ?? GameFolder(Path.GetDirectoryName(exe));
                if (exe is null && folder is null) continue;
                yield return new Entry("ea", a.KeyName, a.DisplayName!.Trim(),
                    exe is null ? null : new Launcher(null, exe, [], Path.GetDirectoryName(exe)), exe, folder);
            }
        }
    }

    /// <summary>
    /// A game the Epic launcher registered under Uninstall (key "EpicGames-&lt;id&gt;"): newer launchers keep no manifests in
    /// ProgramData. It can be started only when the uninstall command names it as com.epicgames.launcher://apps/&lt;id&gt;.
    /// </summary>
    internal static Entry? ParseEpicInstalled(Installed a)
    {
        var key = a.KeyName["EpicGames-".Length..];
        var name = a.DisplayName!.Trim();
        if (!SafeToken(key) || GameFolder(a.InstallLocation) is not { } folder) return null;
        if (name.StartsWith("Epic ", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Unreal Engine", StringComparison.OrdinalIgnoreCase)) return null;
        var m = Regex.Match(a.UninstallString ?? "", @"com\.epicgames\.launcher://apps/((?:[A-Za-z0-9._-]|:|%3A)+)(?=[?""\s]|$)", RegexOptions.IgnoreCase);
        var launch = m.Success ? new Launcher($"com.epicgames.launcher://apps/{m.Groups[1].Value.Replace(":", "%3A")}?action=launch&silent=true", null, [], null) : null;
        // an icon outside the game's folder is the launcher's own
        var icon = IconPath(a.DisplayIcon);
        if (icon is not null && !icon.Replace('/', '\\').StartsWith(folder, StringComparison.OrdinalIgnoreCase)) icon = null;
        return new Entry("epic", key, name, launch, icon, folder);
    }

    /// <summary>
    /// A game's install folder as <see cref="GameNow"/> compares it (backslashes, one at the end), or null when it is not a
    /// folder of its own: a whole drive, or a system folder that every program shares.
    /// </summary>
    internal static string? GameFolder(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return null;
        var f = folder.Trim().Trim('"').Replace('/', '\\').TrimEnd('\\');
        if (f.Length < 4) return null;
        foreach (var shared in new[]
        {
            Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.Windows,
            Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.CommonApplicationData,
        })
        {
            if (f.Equals(Environment.GetFolderPath(shared).Replace('/', '\\').TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return null;
        }
        return f + "\\";
    }

    /// <summary>The program in a DisplayIcon value ("C:\x\game.exe,0" or quoted), if it exists.</summary>
    internal static string? IconPath(string? displayIcon)
    {
        if (string.IsNullOrWhiteSpace(displayIcon)) return null;
        var s = displayIcon.Trim();
        var comma = s.LastIndexOf(',');
        if (comma > 2 && int.TryParse(s[(comma + 1)..].Trim(), out _)) s = s[..comma];
        s = s.Trim().Trim('"');
        if (!(s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || s.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))) return null;
        return File.Exists(s) ? s : null;
    }

    /// <summary>A command line's value for <paramref name="name"/> (--name=value or --name="value"), or null.</summary>
    internal static string? Arg(string cmd, string name)
    {
        var m = Regex.Match(cmd, Regex.Escape(name) + "=(\"([^\"]*)\"|([^\\s\"]+))");
        return m.Success ? (m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value) : null;
    }

    /// <summary>Riot's uninstall command: the client program and the product (valorant, league_of_legends…) and patchline.</summary>
    internal static (string Exe, string Product, string Patchline)? ParseRiot(string uninstall)
    {
        var m = Regex.Match(uninstall, "^\\s*\"([^\"]+RiotClientServices\\.exe)\"", RegexOptions.IgnoreCase);
        if (!m.Success) return null;
        var product = Arg(uninstall, "--uninstall-product");
        var patchline = Arg(uninstall, "--uninstall-patchline") ?? "live";
        if (!SafeToken(product) || !SafeToken(patchline)) return null;
        var exe = m.Groups[1].Value;
        return File.Exists(exe) ? (exe, product!, patchline) : null;
    }

    /// <summary>Battle.net's launch code for a game's uid (what battlenet://CODE opens); null opens Battle.net itself.</summary>
    internal static string? BattleNetCode(string uid) => uid.ToLowerInvariant() switch
    {
        "prometheus" => "Pro",
        "wow" => "WoW",
        "wow_classic" or "wow_classic_era" => "WoWC",
        "diablo3" or "d3" => "D3",
        "fenris" => "Fen",
        "osi" => "OSI",
        "anbs" => "ANBS",
        "hs_beta" => "WTCG",
        "heroes" => "Hero",
        "s2" => "S2",
        "s1" => "S1",
        "w3" => "W3",
        "odin" => "ODIN",
        "viper" => "VIPR",
        "lazarus" => "LAZR",
        "zeus" => "ZEUS",
        "fore" => "FORE",
        "auks" => "AUKS",
        "spot" => "SPOT",
        "rtro" => "RTRO",
        _ => null,
    };

#if WINDOWS
    private static List<Installed> ReadUninstall()
    {
        var list = new List<Installed>();
        const string path = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        foreach (var (hive, view) in new[]
        {
            (Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64),
            (Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry32),
            (Microsoft.Win32.RegistryHive.CurrentUser, Microsoft.Win32.RegistryView.Default),
        })
        {
            try
            {
                using var root = Microsoft.Win32.RegistryKey.OpenBaseKey(hive, view);
                using var key = root.OpenSubKey(path);
                if (key is null) continue;
                foreach (var name in key.GetSubKeyNames())
                {
                    try
                    {
                        using var k = key.OpenSubKey(name);
                        if (k is null) continue;
                        list.Add(new Installed(name, k.GetValue("DisplayName") as string, k.GetValue("UninstallString") as string,
                            k.GetValue("DisplayIcon") as string, k.GetValue("InstallLocation") as string));
                    }
                    catch { }
                }
            }
            catch { }
        }
        return list;
    }

    /// <summary>GOG Galaxy and GOG installers: HKLM\SOFTWARE\WOW6432Node\GOG.com\Games\&lt;id&gt; (gameName, exe, workingDir).</summary>
    private static IEnumerable<Entry> Gog()
    {
        List<Entry> list = [];
        try
        {
            using var root = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry32);
            using var games = root.OpenSubKey(@"SOFTWARE\GOG.com\Games");
            if (games is null) return list;
            foreach (var id in games.GetSubKeyNames())
            {
                try
                {
                    using var k = games.OpenSubKey(id);
                    if (k is null || !SafeToken(id)) continue;
                    if (k.GetValue("dependsOn") is string dep && dep.Length > 0) continue; // a DLC
                    var name = k.GetValue("gameName") as string;
                    var exe = k.GetValue("exe") as string;
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(exe) || !File.Exists(exe) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                    var work = k.GetValue("workingDir") as string;
                    list.Add(new Entry("gog", id, name.Trim(), new Launcher(null, exe, [], Directory.Exists(work) ? work : Path.GetDirectoryName(exe)), exe,
                        GameFolder(k.GetValue("path") as string) ?? GameFolder(Path.GetDirectoryName(exe))));
                }
                catch { }
            }
        }
        catch { }
        return list;
    }

    /// <summary>Ubisoft Connect: HKLM\SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs\&lt;id&gt; (InstallDir); the name from "Uplay Install &lt;id&gt;".</summary>
    private static IEnumerable<Entry> Ubisoft(List<Installed> uninstall)
    {
        List<Entry> list = [];
        try
        {
            using var root = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry32);
            using var installs = root.OpenSubKey(@"SOFTWARE\Ubisoft\Launcher\Installs");
            if (installs is null) return list;
            foreach (var id in installs.GetSubKeyNames())
            {
                try
                {
                    if (!id.All(char.IsAsciiDigit) || id.Length > 10) continue;
                    using var k = installs.OpenSubKey(id);
                    var dir = k?.GetValue("InstallDir") as string;
                    if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) continue;
                    var u = uninstall.FirstOrDefault(x => x.KeyName.Equals("Uplay Install " + id, StringComparison.OrdinalIgnoreCase));
                    var name = u?.DisplayName is { Length: > 0 } n ? n : Path.GetFileName(dir.TrimEnd('\\', '/'));
                    list.Add(new Entry("ubisoft", id, name.Trim(), new Launcher($"uplay://launch/{id}/0", null, [], null), IconPath(u?.DisplayIcon), GameFolder(dir)));
                }
                catch { }
            }
        }
        catch { }
        return list;
    }
#endif
}
