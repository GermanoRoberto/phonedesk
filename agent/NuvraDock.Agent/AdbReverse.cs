using System.Diagnostics;
using System.IO.Compression;

namespace PhoneBox.Agent;

/// <summary>
/// While a phone is connected over USB, keeps an "adb reverse tcp:8765 tcp:&lt;USB port&gt;" rule in place so that
/// 127.0.0.1:8765 on the phone reaches this agent's USB port, and reads the key the phone's app sends there (see
/// <see cref="UsbLink"/>). When a phone is newly plugged in, wakes it and opens the panel
/// (unless Settings › Display › open on connect is off).
/// </summary>
public sealed class AdbReverse(ConfigStore cfg, ILogger<AdbReverse> log, AgentEndpoint? endpoint = null, UsbLink? usb = null,
    IHostApplicationLifetime? lifetime = null) : BackgroundService
{
    public const string PhoneDeskActivity = "com.nuvradock.app/.MainActivity";
    public const string PanelActivity = "com.nuvradock.app/.MainActivity";
    /// <summary>
    /// The app's pairing entry: an activity alias that only holders of android.permission.DUMP (the adb shell) can
    /// start. The app takes the token and the address only from this entry, never from the launcher activity, which any
    /// other app on the phone can start.
    /// </summary>
    public const string PairEntryActivity = "com.nuvradock.app/.PairEntry";
    private const string LegacyPanelActivity = "net.oxog.phonebox.deskpanel/.MainActivity";
    private const string HomeAlias = "net.oxog.phonebox.deskpanel/.HomeAlias";
    private readonly HashSet<string> _homeSet = [];
    private readonly HashSet<string> _awakeSet = [];
    private readonly HashSet<string> _wifiProvisioned = [];
    private readonly Dictionary<string, string> _deviceActivity = [];
    private long _lastWifiProbeMs;
    private const int WifiAdbPort = 5555;
    private const long WifiProbeIntervalMs = 15_000;
    private string WifiDevicesPath => Path.Combine(Path.GetDirectoryName(cfg.Path) ?? AppPaths.ConfigDir, "wifi-adb-devices.json");
    private string LegacyWifiIpPath => Path.Combine(Path.GetDirectoryName(cfg.Path) ?? AppPaths.ConfigDir, "wifi-phone-ip.txt");
    private volatile string[] _missingApp = [];

    /// <summary>Connected phones that do not have the PhoneDesk app yet.</summary>
    public string[] MissingApp => _missingApp;
    private const string Rule = "tcp:8765";
    private string TargetRule => $"tcp:{usb?.Port ?? endpoint?.Port ?? 8765}";
    private string? WebRule => cfg.Get().Lan is { WebEnabled: true, WebPort: >= 1024 and <= 65535 } lan ? $"tcp:{lan.WebPort}" : null;
    private string ActivityFor(string device) => _deviceActivity.TryGetValue(device, out var act) ? act : PhoneDeskActivity;

    /// <summary>
    /// Builds the <c>am start</c> arguments for launching the panel over USB, handing the pairing token
    /// as a dedicated intent extra (<c>auth_token</c>) rather than embedding it in the URL string.
    /// </summary>
    private string StartPanelCommand(string device)
    {
        var act = ActivityFor(device);
        var lan = cfg.Get().Lan;
        if (act != PhoneDeskActivity || !lan.WebEnabled) return $"am start -n {act}";
        // Over USB the phone reaches the agent through the adb reverse tunnel (127.0.0.1 on the phone). Over Wi-Fi ADB
        // "adb reverse" is not available on many phones, so the app is pointed straight at this computer's LAN address.
        var host = IsWireless(device) ? LanHostFor(device) : "127.0.0.1";
        if (host is null) return $"am start -n {act}";
        var url = $"http://{host}:{lan.WebPort}/";
        var token = lan.WebRequireToken && !string.IsNullOrWhiteSpace(lan.Token) ? $" --es auth_token \"{lan.Token}\"" : "";
        return $"am start -n {PairEntryActivity} --es url \"{url}\"{token}";
    }

    /// <summary>
    /// Opens the panel with <see cref="StartPanelCommand"/>. An app older than the pairing entry (<c>.PairEntry</c>, the
    /// security update) answers that the activity does not exist: then the panel is opened the old way, through the
    /// launcher activity, so the cable keeps working until the app is updated too.
    /// </summary>
    private async Task StartPanelAsync(string adb, string device, CancellationToken ct, bool anyExit = false)
    {
        var command = StartPanelCommand(device);
        var result = await AdbResult(adb, $"-s {device} shell {command}", ct);
        if (command.Contains(PairEntryActivity, StringComparison.Ordinal) && IsMissingActivity(result.Output + "\n" + result.Error))
        {
            log.LogInformation("{Device}: the app on the phone has no pairing entry yet (older version); opening the panel the old way", device);
            command = command.Replace(PairEntryActivity, PhoneDeskActivity, StringComparison.Ordinal);
            result = await AdbResult(adb, $"-s {device} shell {command}", ct);
        }
        if (result.ExitCode != 0 && !anyExit) throw new IOException($"ADB exited with code {result.ExitCode}");
    }

    /// <summary>What <c>am start</c> prints for a component the installed app does not have.</summary>
    internal static bool IsMissingActivity(string amOutput) =>
        amOutput.Contains("does not exist", StringComparison.OrdinalIgnoreCase)
        || amOutput.Contains("Error type 3", StringComparison.OrdinalIgnoreCase);

    /// <summary>An adb transport over TCP (Wi-Fi ADB, "IP:port"), not a USB serial or an emulator.</summary>
    internal static bool IsWireless(string device) =>
        device.Contains(':') && !device.StartsWith("emulator-", StringComparison.OrdinalIgnoreCase);

    /// <summary>This computer's LAN address for a phone on Wi-Fi ADB: the one on the phone's own /24 when there is one.</summary>
    private static string? LanHostFor(string device) => PickLanHost(device, Lan.Addresses());

    internal static string? PickLanHost(string device, IReadOnlyList<string> hosts)
    {
        if (hosts.Count == 0) return null;
        var ip = device[..device.LastIndexOf(':')];
        var prefix = ip.LastIndexOf('.') is var dot and > 0 ? ip[..(dot + 1)] : null;
        return (prefix is null ? null : hosts.FirstOrDefault(h => h.StartsWith(prefix, StringComparison.Ordinal))) ?? hosts[0];
    }

    /// <summary>
    /// Applies Settings › Phone connection (deviceSerial) to the attached transports. A phone on Wi-Fi ADB is listed as
    /// "IP:5555", not by its serial, so its real serial (ro.serialno) is compared too: the chosen phone is kept over
    /// Wi-Fi as well. When the same phone is attached over USB and Wi-Fi, only the USB transport is kept.
    /// </summary>
    internal static string[] SelectDevices(IReadOnlyList<(string Transport, string? Serial)> attached, string? chosen)
    {
        var picked = attached.Where(a => string.IsNullOrEmpty(chosen) || a.Transport == chosen || a.Serial == chosen).ToList();
        var usbSerials = picked.Where(a => !IsWireless(a.Transport)).Select(a => a.Transport).ToHashSet(StringComparer.Ordinal);
        return picked.Where(a => !IsWireless(a.Transport) || a.Serial is null || !usbSerials.Contains(a.Serial))
            .Select(a => a.Transport).ToArray();
    }

    private readonly Dictionary<string, string?> _hwSerial = [];        // Wi-Fi ADB transport -> the phone's ro.serialno
    private readonly HashSet<string> _wirelessOpened = [];               // Wi-Fi ADB transports the panel was opened on

    private async Task<string?> HardwareSerialAsync(string adb, string transport, CancellationToken ct)
    {
        if (!IsWireless(transport)) return transport;
        if (_hwSerial.TryGetValue(transport, out var known)) return known;
        string? serial = null;
        try
        {
            var answer = (await Adb(adb, ["-s", transport, "shell", "getprop", "ro.serialno"], ct, anyExit: true)).Trim();
            if (answer.Length is > 0 and < 64 && answer.All(char.IsAsciiLetterOrDigit)) serial = answer;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException) { return null; } // asked again next round
        _hwSerial[transport] = serial;
        return serial;
    }

    private readonly Dictionary<string, long> _keyTriedAt = []; // serial -> when its key was last asked for (Ensure only)
    private readonly HashSet<string> _oldApp = [];              // phones already told that their app is too old
    private readonly HashSet<string> _reverseSet = [];          // phones whose reverse rule this agent set (read only for Android 5 and 6)
    private readonly Dictionary<string, int> _sdk = [];         // serial -> Android API level, asked once per connection
    private readonly Dictionary<string, string> _transport = []; // serial -> adb transport id its remembered rule was set on
    // serial -> API level of each attached phone this agent set its rule on, kept when Settings › Phone connection
    // selects another phone (_reverseSet and _sdk follow the selection), so a stop can still take that rule off
    private readonly Dictionary<string, int> _setHere = [];
    // phones a "reverse" command was sent to that has not answered (cancelled by a stop, or timed out): the adb server
    // may have applied it, so a stop removes it too (removing a rule that isn't there does no harm)
    private readonly HashSet<string> _pending = [];
    internal const long KeyRetryMs = 30_000;
    // asked again now and then even when known: an app whose data was cleared has a new key and no pin, and can't say so
    internal const long KeyRefreshMs = 120_000;

    private string _lastState = "";
    private volatile string[] _devices = [];
    private volatile string[] _all = [];
    private volatile string[] _unauthorized = [];
    private volatile bool _downloadingAdb;
    private long _lastAdbDownloadAttemptMs;

    public bool Connected => _devices.Length > 0;
    public string[] UnauthorizedDevices => _unauthorized;
    /// <summary>Why the phone is missing from adb although it reports in over Wi-Fi (see <see cref="UsbDoctor"/>), or null.</summary>
    public string? UsbProblem =>
        _downloadingAdb ? "Baixando Android Platform Tools (ADB) automaticamente em segundo plano…"
        : _unauthorized.Length > 0 ? $"Celular conectado via USB ({string.Join(", ", _unauthorized)}), mas aguardando autorização: desbloqueie a tela do aparelho e toque em 'Permitir depuração USB'."
        : UsbDoctor.Diagnose(ChargeGuard.LastReport, Connected, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    private string? _lastProblem;
    public string Devices => string.Join(", ", _devices);
    /// <summary>Connected phones after the deviceSerial filter (the phone mic picks the first one).</summary>
    public string[] DeviceList => _devices;
    /// <summary>All attached devices, before the deviceSerial filter (for the settings page).</summary>
    public string[] AllDevices => _all;
    public event Action? StateChanged;

    /// <summary>
    /// True for a minute after Windows starts ending the session (shutdown, restart, sign-out). A process started then
    /// can't initialize, and Windows shows "adb.exe - Application Error (0xc0000142)" for it (#179), so no adb is
    /// started. Windows sends no event when a shutdown is cancelled (an app refused to close); if the agent is still
    /// running after the minute, the session went on, and adb runs again.
    /// </summary>
    internal static bool SessionEnding
    {
        get { var since = Interlocked.Read(ref _endingSince); return since != 0 && Clock() - since < EndingWindowMs; }
    }

    internal static void MarkSessionEnding() => Interlocked.Exchange(ref _endingSince, Math.Max(1, Clock()));
    internal static Func<long> Clock { get; set; } = () => Environment.TickCount64;
    internal const long EndingWindowMs = 60_000;
    internal static void ResetSessionEnding() => Interlocked.Exchange(ref _endingSince, 0); // tests
    private static long _endingSince;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
#if WINDOWS
        Microsoft.Win32.SystemEvents.SessionEnding += (_, _) => MarkSessionEnding();
#endif
        // rounds end on their own token too: a stop cancels the one that is running, so the rule can come off before
        // the agent's port closes instead of after it (RemoveBeforeThePortCloses)
        using var rounds = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _rounds = rounds;
        lifetime?.ApplicationStopping.Register(RemoveBeforeThePortCloses);
        TakeHandoff(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        while (!ct.IsCancellationRequested && !_stopping)
        {
            // while the session is ending nothing is started; the loop goes on, for a shutdown that is cancelled
            if (SessionEnding) { await Task.Delay(TimeSpan.FromSeconds(4), ct); continue; }
            try { await _round.WaitAsync(ct); }
            catch (OperationCanceledException) { return; }
            try { if (!_stopping) await Ensure(rounds.Token); }
            // only a stop ends the loop: an adb call that timed out (also an OperationCanceledException) is one failed
            // round, and returning here left the agent running with no phone reconnecting until it was restarted
            catch (OperationCanceledException) when (ct.IsCancellationRequested || _stopping) { return; }
            catch (OperationCanceledException ex) { Report($"adb timed out: {ex.Message}"); }
            catch (Exception ex) { Report($"adb error: {ex.Message}"); }
            finally { _round.Release(); }
            await Task.Delay(TimeSpan.FromSeconds(4), ct);
        }
    }

    private volatile bool _stopping;
    private volatile CancellationTokenSource? _rounds;
    private readonly SemaphoreSlim _round = new(1, 1); // one Ensure round at a time, and none while the rule comes off

    /// <summary>
    /// A regular stop (Quit in the tray, an update, a restart) takes this agent's rule off the phone. Left behind, it
    /// points at a port nobody listens on any more; the panel keeps connecting there, and the adb server stops
    /// answering everyone (the next agent included) until it is restarted. It has to happen when the stop begins:
    /// the agent's port closes before the services are stopped, and the adb server hung within a second of that.
    /// </summary>
    private void RemoveBeforeThePortCloses()
    {
        _stopping = true; // a round that is still running sets no rule from here on (see Ensure)
        // That round also uses _reverseSet and _sdk, which are not shared safely, so it is cancelled (its adb calls end
        // at once) and the rule comes off once it has stopped. The callbacks of the cancel run on the thread pool, not
        // on this thread (the tray's UI thread on Quit). Should it still not have stopped within the (bounded) wait,
        // the rule is tried again in StopAsync, after the loop ended.
        try { _ = _rounds?.CancelAsync(); }
        catch (ObjectDisposedException) { } // the loop has already ended
        if (!_round.Wait(RoundStopWait)) return;
        try
        {
            // on the thread pool: Quit in the tray stops the agent from the UI thread, whose context the awaits
            // inside would wait for while this blocks it. Not done within StopBudget and a second (a busy thread
            // pool), StopAsync waits for the rest; no round can start meanwhile, the loop ends on _stopping.
            _cleanup = Task.Run(() => RemoveOwnRulesAsync(CancellationToken.None));
            _cleanup.Wait(StopBudget + TimeSpan.FromSeconds(1));
        }
        catch (AggregateException) { }
        finally { _round.Release(); }
    }

    private volatile Task? _cleanup; // the removal started when the stop began

    /// <summary>How long a stop may spend taking the rule off the phones, all of them together (tests give more).</summary>
    internal TimeSpan StopBudget { get; init; } = TimeSpan.FromSeconds(3);
    /// <summary>How long the start of a stop waits for a cancelled round to end before leaving the rule to StopAsync.</summary>
    internal TimeSpan RoundStopWait { get; init; } = TimeSpan.FromSeconds(2);

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _stopping = true;
        await base.StopAsync(cancellationToken);
        if (_cleanup is { } started)
        {
            try { await started.WaitAsync(cancellationToken); }
            catch (OperationCanceledException) { } // the host's own shutdown deadline
        }
        // no lifetime (the tests), or a round was still running when the stop began: the loop has ended now
        else await RemoveOwnRulesAsync(cancellationToken);
    }

    internal async Task RemoveOwnRulesAsync(CancellationToken ct)
    {
        // The selected phones, and any other attached phone this agent set its rule on: Settings › Phone connection may
        // have switched to another phone since, which leaves the earlier one out of _devices with the rule still on it.
        var attached = _all;
        var phones = _devices.Union(_setHere.Keys.Where(attached.Contains)).Union(_pending.Where(attached.Contains)).ToArray();
        if (SessionEnding || phones.Length == 0 || FindAdb(cfg.Get().AdbPath) is not { } adb) return;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(StopBudget); // the agent is closing: never hold that up for long
        // Android 5 and 6 can't list their rules (see Ensure; asking even drops the connection): the one this agent set
        // is remembered instead. So is the rule on a phone whose version isn't known (its version read was cancelled):
        // it may be one of those. Only a phone known to be newer is asked. A phone no longer selected keeps its level
        // in _setHere. Read here, before the phones run side by side: the sets are only ever touched from one thread
        // at a time.
        int Level(string d) => _sdk.TryGetValue(d, out var sdk) && sdk > 0 ? sdk : _setHere.GetValueOrDefault(d);
        var remembered = phones.ToDictionary(d => d, d => Level(d) > 23
            ? (bool?)null
            : _reverseSet.Contains(d) || _setHere.ContainsKey(d) || _pending.Contains(d));
        // all phones at once, each with the whole budget: a slow phone must not leave the next one its stale rule
        var removed = await Task.WhenAll(phones.Select(async d =>
        {
            try
            {
                // on the others the rule must still be this agent's: a newer agent may have taken the phone over
                var ours = remembered[d] ?? HasOwnRule(await Adb(adb, ["-s", d, "reverse", "--list"], limit.Token));
                if (!ours) return null;
                await Adb(adb, ["-s", d, "reverse", "--remove", Rule], limit.Token);
                if (WebRule is { } webRule)
                    try { await Adb(adb, ["-s", d, "reverse", "--remove", webRule], limit.Token); } catch { }
                log.LogInformation("{Device}: adb reverse removed (the agent is stopping)", d);
                return d;
            }
            // Win32Exception: adb is there but can't be started; the other phones are still tried
            catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException or System.ComponentModel.Win32Exception)
            {
                log.LogInformation("{Device}: could not remove adb reverse ({Message})", d, ex.Message);
                return null;
            }
        }));
        foreach (var d in removed.OfType<string>())
        {
            _reverseSet.Remove(d);
            _setHere.Remove(d);
            _pending.Remove(d);
        }
        if (removed.OfType<string>().ToArray() is { Length: > 0 } handedOver) WriteHandoff(handedOver);
    }

    /// <summary>
    /// The phones whose rule a stop took off, for the agent that starts next (a restart, an update): it sets the rule
    /// again without waking the phone or opening the panel, as it did when the rule was still there. Kept only briefly.
    /// </summary>
    internal string HandoffPath => Path.Combine(Path.GetDirectoryName(cfg.Path) ?? AppPaths.ConfigDir, "usb-handoff.json");

    private sealed record Handoff(long Until, string[] Serials);

    private void WriteHandoff(string[] serials)
    {
        try
        {
            var until = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + QuietAfterRestartMs;
            AppPaths.WriteAllTextPrivate(HandoffPath, System.Text.Json.JsonSerializer.Serialize(new Handoff(until, serials)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.LogInformation("could not note the phones for the next start ({Message})", ex.Message);
        }
    }

    /// <summary>Reads (and deletes) what the previous agent left in <see cref="HandoffPath"/>.</summary>
    internal void TakeHandoff(long nowUnixMs)
    {
        Handoff? handoff;
        try
        {
            if (!File.Exists(HandoffPath)) return;
            handoff = System.Text.Json.JsonSerializer.Deserialize<Handoff>(File.ReadAllText(HandoffPath));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { handoff = null; }
        try { File.Delete(HandoffPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        // expired, or from a clock that has jumped: the phones count as newly plugged in
        if (handoff?.Serials is not { } serials || handoff.Until - nowUnixMs is not (> 0 and <= QuietAfterRestartMs) || serials.Length == 0) return;
        _quiet.UnionWith(serials.Where(x => !string.IsNullOrEmpty(x)));
        _quietUntil = Environment.TickCount64 + (handoff.Until - nowUnixMs);
    }

    private readonly AdbWatchdog _watchdog = new();

    /// <summary>
    /// The adb server took the "devices" call but never answered it for a minute: it is hung (an agent that was killed
    /// left its rule behind, for one) and nothing gets through until it is restarted. adb's own kill-server asks the
    /// server itself, which a hung one may never answer, so its process is ended too; the next round's adb starts a
    /// fresh server, which also drops every reverse rule.
    /// </summary>
    internal async Task RestartAdbServerAsync(string adb, CancellationToken ct)
    {
        if (AdbServerPort() is not { } port)
        {
            // ADB_SERVER_SOCKET or ANDROID_ADB_SERVER_ADDRESS: a server somewhere else, not ours to restart
            if (!_remoteLogged) log.LogWarning("adb server has not answered for a minute; it is not a local one (ADB_SERVER_SOCKET or "
                + "ANDROID_ADB_SERVER_ADDRESS is set), so the agent doesn't restart it");
            _remoteLogged = true;
            return;
        }
        var pid = await FindServerPid(port, ct);
        // an install may have begun meanwhile (the lookup takes a moment): ending the server would cut it short. Nor
        // is adb started while the session ends (see SessionEnding; RunAdb doesn't cover the kill-server below).
        // Nothing awaits between here and kill-server.
        if (CalledOffForInstall()) return;
        if (SessionEnding) { log.LogInformation("the session is ending: the adb server restart is called off"); return; }
        if (pid is null)
            // kill-server is all that is left, and a hung server may not answer it: the log must not claim a restart
            log.LogWarning("adb server has not answered for a minute, and its process on port {Port} could not be found: "
                + "only asking it to stop (adb kill-server)", port);
        else log.LogWarning("adb server has not answered for a minute: restarting it (process {Pid})", pid);
        // the phones that had their rule keep their screen as it is when it is set again: not woken, no panel opened
        _quietUntil = Environment.TickCount64 + QuietAfterRestartMs;
        _quiet.Clear();
        _quiet.UnionWith(_all);
        _quiet.UnionWith(_setHere.Keys);
        // A fresh server has no reverse rules and numbers its transports from 1 again, so with one phone the transport
        // id can come back unchanged: on Android 5 and 6 nothing else would tell that the remembered rule is gone.
        _reverseSet.Clear();
        _transport.Clear();
        _setHere.Clear();
        _pending.Clear();
        _restarted = true;
        try { await ToolProcess.RunAsync(new ProcessStartInfo(adb) { ArgumentList = { "kill-server" } }, TimeSpan.FromSeconds(3), ct); }
        catch (Exception ex) when (ex is IOException or TimeoutException or System.ComponentModel.Win32Exception) { }
        if (pid is not { } id || CalledOffForInstall()) return;
        try
        {
            using var process = Process.GetProcessById(id);
            // only adb itself: whatever else may hold the port is left alone
            if (!process.HasExited && process.ProcessName.Equals("adb", StringComparison.OrdinalIgnoreCase)) process.Kill();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            log.LogInformation("could not end the adb server ({Message})", ex.Message);
        }
    }

    private bool _remoteLogged;

    /// <summary>An app install started after the restart was decided on: the restart (or what is left of it) is called off.</summary>
    private bool CalledOffForInstall()
    {
        if (!InstallRunning) return false;
        log.LogInformation("an app install started: the adb server restart is called off");
        return true;
    }

    /// <summary>
    /// The adb server's port as adb itself picks it, or null when ADB_SERVER_SOCKET or a non-local
    /// ANDROID_ADB_SERVER_ADDRESS points adb at a server elsewhere.
    /// </summary>
    internal static int? AdbServerPort()
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ADB_SERVER_SOCKET"))) return null;
        if (Environment.GetEnvironmentVariable("ANDROID_ADB_SERVER_ADDRESS") is { Length: > 0 } address
            && address.Trim() is not ("localhost" or "127.0.0.1" or "::1" or "[::1]")) return null;
        return int.TryParse(Environment.GetEnvironmentVariable("ANDROID_ADB_SERVER_PORT"), System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out var p) && p is > 0 and < 65536 ? p : 5037;
    }

    private bool _restarted; // the next "devices" answer (or its absence) is logged: did the restart help?

    // Phones attached when the adb server was restarted: their rule is set again without waking them (an automatic
    // restart at night must not light up the phones). Kept for a while rather than until the first "devices" answer,
    // which may come before a phone is listed again; one plugged in again meanwhile is not woken either.
    private readonly HashSet<string> _quiet = [];
    private long _quietUntil;
    internal const long QuietAfterRestartMs = 120_000;

    private int _installs;
    private bool _heldForInstall;

    /// <summary>An "adb install" is running (see <see cref="UpdateService"/>): a restart of the adb server would end it.</summary>
    public bool InstallRunning => Volatile.Read(ref _installs) > 0;

    /// <summary>Marks an "adb install" as running until the returned scope is disposed.</summary>
    internal IDisposable Installing()
    {
        Interlocked.Increment(ref _installs);
        return new InstallScope(this);
    }

    private sealed class InstallScope(AdbReverse owner) : IDisposable
    {
        private int _done;
        public void Dispose() { if (Interlocked.Exchange(ref _done, 1) == 0) Interlocked.Decrement(ref owner._installs); }
    }

    /// <summary>
    /// "devices" timed out: whether the adb server is restarted now. Not while an app install is running: the restart
    /// would cut it short, and an install streaming to an old phone can keep the server busy for a while.
    /// </summary>
    internal bool RestartDue(long now)
    {
        if (InstallRunning)
        {
            if (!_heldForInstall) log.LogInformation("adb server does not answer, but an app install is running: not restarting it meanwhile");
            _heldForInstall = true;
            _watchdog.Answered(); // time spent installing doesn't count: the minute starts again after the install
            return false;
        }
        _heldForInstall = false;
        return _watchdog.Silent(now);
    }

    /// <summary>Finds the adb server's process (the tests replace it, so they never touch a real adb server).</summary>
    internal static Func<int, CancellationToken, Task<int?>> FindServerPid { get; set; } = AdbServerPidAsync;

    /// <summary>The process listening on the adb server's port, or null when that can't be told.</summary>
    private static async Task<int?> AdbServerPidAsync(int port, CancellationToken ct)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                // by its full path: a lookup on PATH starts in the agent's own folder, where a planted netstat.exe would win
                var netstat = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netstat.exe"))
                {
                    ArgumentList = { "-ano", "-p", "TCP" },
                    WorkingDirectory = AppPaths.NeutralCwd,
                };
                return ListenerFromNetstat((await ToolProcess.RunAsync(netstat, TimeSpan.FromSeconds(5), ct)).Output, port);
            }
            // by their full paths too (a bare name is looked up in the agent's folder first); many Linux distributions
            // don't install lsof, while ss comes with iproute2
            if (FirstExisting("/usr/sbin/lsof", "/usr/bin/lsof", "/sbin/lsof", "/bin/lsof") is { } lsofPath)
            {
                var lsof = new ProcessStartInfo(lsofPath) { ArgumentList = { "-nP", $"-iTCP:{port}", "-sTCP:LISTEN", "-t" } };
                // lsof that can't start or hangs leaves ss to try (a stop's cancellation still ends the lookup)
                try
                {
                    var output = (await ToolProcess.RunAsync(lsof, TimeSpan.FromSeconds(5), ct)).Output;
                    if (int.TryParse(output.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim(), out var pid)) return pid;
                }
                catch (Exception ex) when (ex is IOException or TimeoutException or System.ComponentModel.Win32Exception) { }
            }
            if (OperatingSystem.IsLinux() && FirstExisting("/usr/bin/ss", "/bin/ss", "/usr/sbin/ss", "/sbin/ss") is { } ssPath)
            {
                var ss = new ProcessStartInfo(ssPath) { ArgumentList = { "-Hltnp", "sport", "=", $":{port}" } };
                return ListenerFromSs((await ToolProcess.RunAsync(ss, TimeSpan.FromSeconds(5), ct)).Output);
            }
            return null;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or System.ComponentModel.Win32Exception) { return null; }
    }

    private static string? FirstExisting(params string[] paths) => paths.FirstOrDefault(File.Exists);

    /// <summary>
    /// The process in "ss -Hltnp" output: users:(("adb",pid=1234,fd=6)). ss shows it only for the user's own processes
    /// (the adb server normally is one); an empty answer, or one without a process, gives null.
    /// </summary>
    internal static int? ListenerFromSs(string output) =>
        System.Text.RegularExpressions.Regex.Match(output, @"\bpid=(\d+)") is { Success: true } m
        && int.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var pid)
        && pid > 0 ? pid : null;

    /// <summary>
    /// The listener on <paramref name="port"/> in "netstat -ano" output. The state column is translated on a Windows
    /// in another language (ABHÖREN …), so a listener is told by its remote address instead, which is all zeros.
    /// </summary>
    internal static int? ListenerFromNetstat(string output, int port)
    {
        foreach (var line in output.Split('\n'))
        {
            var p = line.Split((char[])[' ', '\t', '\r'], StringSplitOptions.RemoveEmptyEntries);
            if (p.Length >= 5 && p[0] == "TCP" && p[1].EndsWith(":" + port, StringComparison.Ordinal)
                && p[2] is "0.0.0.0:0" or "[::]:0" && int.TryParse(p[^1], out var pid) && pid > 0)
                return pid;
        }
        return null;
    }

    public async Task OpenPanelAsync()
    {
        var adb = FindAdb(cfg.Get().AdbPath);
        if (adb is null) return;
        foreach (var d in _devices)
        {
            await Adb(adb, $"-s {d} shell input keyevent KEYCODE_WAKEUP", CancellationToken.None);
            await StartPanelAsync(adb, d, CancellationToken.None);
        }
    }

    private ScreenSynchronizer? _screenSync;
    private ScreenSynchronizer ScreenSync => LazyInitializer.EnsureInitialized(ref _screenSync,
        () => new ScreenSynchronizer(MacSessionLock.IsLocked, ApplyScreenAsync));

    public Task<bool> SyncSessionAsync(CancellationToken ct, bool force = false) => ScreenSync.ReconcileAsync(_devices, ct, force);
    public Task ResetSessionAsync(CancellationToken ct) => ScreenSync.ResetAsync(ct);

    private async Task ApplyScreenAsync(string device, bool locked, CancellationToken ct)
    {
        var adb = FindAdb(cfg.Get().AdbPath);
        if (adb is null) throw new IOException("ADB is not available");
        if (locked) await Adb(adb, $"-s {device} shell input keyevent KEYCODE_SLEEP", ct);
        else
        {
            await Adb(adb, $"-s {device} shell input keyevent KEYCODE_WAKEUP", ct);
            // A secure PIN/password keyguard still needs the user's unlock.
            await Adb(adb, $"-s {device} shell wm dismiss-keyguard", ct);
            await StartPanelAsync(adb, device, ct);
        }
        log.LogInformation("{Device}: phone screen {State}", device, locked ? "asleep" : "awake");
    }

    /// <summary>Puts connected phone screens to sleep immediately (e.g. when the lock shortcut is triggered).</summary>
    public async Task SleepPhonesAsync(CancellationToken ct = default)
    {
        var adb = FindAdb(cfg.Get().AdbPath);
        if (adb is null) return;
        // after the running round: a phone it just connected gets its wake-up before this sleep, not after.
        // A round that hangs does not hold the lock shortcut back for long.
        var held = await _round.WaitAsync(SleepRoundWait, ct);
        try
        {
            // the stop cancels the rounds' token: these calls end with it, so the stop gets the round in time to take
            // the rule off before the port closes (RemoveBeforeThePortCloses)
            CancellationToken stop;
            try { stop = _rounds?.Token ?? CancellationToken.None; }
            catch (ObjectDisposedException) { return; } // the loop has ended: the agent is stopping
            using var calls = CancellationTokenSource.CreateLinkedTokenSource(ct, stop);
            foreach (var d in _devices)
            {
                if (_stopping) return;
                try
                {
                    await Adb(adb, ["-s", d, "shell", "input", "keyevent", "KEYCODE_SLEEP"], calls.Token);
                    log.LogInformation("{Device}: phone screen asleep (lock shortcut)", d);
                }
                catch (OperationCanceledException) { return; }
                catch (Exception ex)
                {
                    log.LogWarning(ex, "{Device}: failed to sleep phone screen", d);
                }
            }
        }
        finally { if (held) _round.Release(); }
    }
    internal TimeSpan SleepRoundWait { get; init; } = TimeSpan.FromSeconds(30);

    private async Task Ensure(CancellationToken ct)
    {
        var adb = FindAdb(cfg.Get().AdbPath);
        if (adb is null)
        {
            adb = await TryAutoInstallPlatformToolsAsync(ct);
        }
        if (adb is null)
        {
            SetDevices([]);
            _unauthorized = [];
            Report("adb not found: " + (OperatingSystem.IsWindows() ? "run 'winget install Google.PlatformTools'"
                : OperatingSystem.IsMacOS() ? "run 'brew install android-platform-tools'" : "run 'sudo apt install adb' (or your distribution's package)") + " or set adbPath in the settings");
            return;
        }

        var serial = cfg.Get().DeviceSerial;
        string listed;
        try { listed = await Adb(adb, "devices", ct); }
        catch (TimeoutException)
        {
            if (_restarted) { _restarted = false; log.LogWarning("adb server still does not answer after the restart"); }
            if (RestartDue(Environment.TickCount64)) await RestartAdbServerAsync(adb, ct);
            throw;
        }
        if (_restarted) { _restarted = false; log.LogInformation("adb server answers again after the restart"); }
        _watchdog.Answered();
        listed = await ReconcileWirelessAdbAsync(adb, listed, ct);
        var parsedRows = listed
            .Split('\n').Skip(1)
            .Select(l => l.Trim().Split('\t'))
            .Where(p => p.Length >= 2)
            .ToArray();
        _unauthorized = parsedRows
            .Where(p => p[1].Equals("unauthorized", StringComparison.OrdinalIgnoreCase))
            .Select(p => p[0])
            .ToArray();
        var devices = parsedRows
            .Where(p => p[1] == "device")
            .Select(p => p[0])
            .ToArray();
        _all = devices;
        foreach (var gone in _setHere.Keys.Except(devices).ToList()) _setHere.Remove(gone); // unplugged: adb dropped its rule
        foreach (var gone in _hwSerial.Keys.Except(devices).ToList()) _hwSerial.Remove(gone);
        var attached = new List<(string, string?)>();
        foreach (var d in devices) attached.Add((d, await HardwareSerialAsync(adb, d, ct)));
        devices = SelectDevices(attached, serial);
        _wirelessOpened.IntersectWith(devices);

        SetDevices(devices);
        usb?.Retain(devices);
        foreach (var gone in _keyTriedAt.Keys.Except(devices).ToList()) _keyTriedAt.Remove(gone); // plugged in again: ask at once
        _oldApp.IntersectWith(devices);
        // a request came with a key the agent doesn't know (the app was reinstalled, its data cleared): ask again
        var refreshKeys = usb?.TakeUnknownKey() ?? false;
        var problem = UsbProblem;
        if (problem != _lastProblem)
        {
            _lastProblem = problem;
            if (problem is not null) log.LogWarning("USB: {Problem}", problem);
            if (problem is null && devices.Length > 0) log.LogInformation("USB: the phone is back on USB");
        }
        _missingApp = _missingApp.Where(devices.Contains).ToArray();
        if (devices.Length == 0) { Report("no phone connected, waiting..."); return; }

        // A phone that did not answer "reverse --list" sits out the rest of this round (home screen, keep awake): one
        // more failure there would end the round before the phones after it. The next round tries it again.
        var unreachable = new HashSet<string>();
        Dictionary<string, string>? transports = null; // read at most once a round, only for Android 5 and 6
        foreach (var d in devices)
        {
            // Wi-Fi ADB: no reverse tunnel (adb reverse fails over TCP on many phones). The app talks to this computer's
            // LAN address instead (StartPanelCommand); the panel is opened once per connection when open on connect is on.
            if (IsWireless(d))
            {
                if (_wirelessOpened.Add(d) && cfg.Get().Display.OpenOnConnect && !cfg.Get().Display.FollowComputerLock)
                {
                    try
                    {
                        await Adb(adb, $"-s {d} shell input keyevent KEYCODE_WAKEUP", ct, anyExit: true);
                        await StartPanelAsync(adb, d, ct, anyExit: true);
                        log.LogInformation("{Device}: panel opened over Wi-Fi ADB (LAN address)", d);
                    }
                    catch (Exception ex) when (ex is IOException or TimeoutException)
                    {
                        _wirelessOpened.Remove(d);
                        log.LogWarning("{Device}: could not open the panel over Wi-Fi ADB ({Message})", d, ex.Message);
                    }
                }
                continue;
            }
            // adbd on Android 5 and 6 (API 21-23) answers "reverse --list" with "protocol fault", and adb then drops and
            // re-attaches the phone (the phone's own USB dialog covers the panel); later calls list nothing although the
            // rule is there. Those phones are never asked: the agent remembers the rule it set on them instead.
            if (!_sdk.TryGetValue(d, out var sdk))
            {
                try
                {
                    var answer = await Adb(adb, $"-s {d} shell getprop ro.build.version.sdk", ct, anyExit: true);
                    if (int.TryParse(answer.Trim(), out sdk)) _sdk[d] = sdk;
                }
                catch (Exception ex) when (ex is IOException or TimeoutException)
                {
                    log.LogWarning("{Device}: could not read the Android version ({Message})", d, ex.Message);
                    unreachable.Add(d);
                    continue;
                }
            }
            var listable = sdk is <= 0 or > 23;
            var list = "";
            if (listable)
            {
                try { list = await Adb(adb, $"-s {d} reverse --list", ct); }
                catch (Exception ex) when (ex is IOException or TimeoutException)
                {
                    log.LogWarning("{Device}: could not list adb reverse rules ({Message})", d, ex.Message);
                    unreachable.Add(d);
                    continue;
                }
            }
            if (!listable)
            {
                // A phone unplugged and plugged in again between two rounds keeps its serial but loses its rule (adb binds
                // reverse rules to the connection). adb gives each connection a new transport id: a new one means set it again.
                transports ??= await Transports(adb, ct);
                // no id on record (adb could not say when the rule was set): set it once more to have one
                if (transports.TryGetValue(d, out var now) && (!_transport.TryGetValue(d, out var then) || now != then))
                {
                    _reverseSet.Remove(d);
                    _setHere.Remove(d);
                }
            }
            // Check packages and report version to UpdateService
            var hasPhoneDesk = (await Adb(adb, $"-s {d} shell pm path com.nuvradock.app", ct, anyExit: true)).Contains("package:");
            var hasOldPhoneDesk = (await Adb(adb, $"-s {d} shell pm path com.phonedesk.app", ct, anyExit: true)).Contains("package:")
                || (await Adb(adb, $"-s {d} shell pm path br.com.camilo.phonedesk", ct, anyExit: true)).Contains("package:");

            if (hasPhoneDesk)
            {
                var dump = await Adb(adb, $"-s {d} shell dumpsys package com.nuvradock.app", ct, anyExit: true);
                if (UsbLink.ParseVersionName(dump) is { } v)
                {
                    UpdateService.AppVersion = v;
                }
            }
            else if (hasOldPhoneDesk)
            {
                var oldPkg = (await Adb(adb, $"-s {d} shell pm path br.com.camilo.phonedesk", ct, anyExit: true)).Contains("package:")
                    ? "br.com.camilo.phonedesk" : "com.phonedesk.app";
                var dump = await Adb(adb, $"-s {d} shell dumpsys package {oldPkg}", ct, anyExit: true);
                if (UsbLink.ParseVersionName(dump) is { } v)
                {
                    UpdateService.AppVersion ??= v;
                }
            }

            // Automatic migration & first-time install: if old package is present or new package is missing
            if (hasOldPhoneDesk || !hasPhoneDesk)
            {
                var bundledApk = ResolveBundledApk();

                if (!hasPhoneDesk && bundledApk is not null)
                {
                    try
                    {
                        using var installing = Installing();
                        var installOut = await Adb(adb, ["-s", d, "install", "-r", bundledApk], ct, anyExit: true, timeoutSec: 45);
                        if (installOut.Contains("INSTALL_FAILED_UPDATE_INCOMPATIBLE", StringComparison.OrdinalIgnoreCase)
                            || installOut.Contains("INSTALL_FAILED_VERSION_DOWNGRADE", StringComparison.OrdinalIgnoreCase)
                            || installOut.Contains("INSTALL_FAILED_ALREADY_EXISTS", StringComparison.OrdinalIgnoreCase))
                        {
                            await Adb(adb, $"-s {d} uninstall br.com.camilo.phonedesk", ct, anyExit: true);
                            await Adb(adb, $"-s {d} uninstall com.phonedesk.app", ct, anyExit: true);
                            await Adb(adb, $"-s {d} uninstall com.nuvradock.app", ct, anyExit: true);
                            installOut = await Adb(adb, ["-s", d, "install", bundledApk], ct, anyExit: true, timeoutSec: 45);
                        }
                        if (!installOut.Contains("Success", StringComparison.OrdinalIgnoreCase)
                            && !installOut.Contains("INSTALL_FAILED_", StringComparison.Ordinal)
                            && !installOut.Contains("INSTALL_PARSE_FAILED_", StringComparison.Ordinal))
                        {
                            installOut = await Adb(adb, ["-s", d, "install", "-r", "--no-streaming", bundledApk], ct, anyExit: true, timeoutSec: 45);
                        }
                        hasPhoneDesk = installOut.Contains("Success", StringComparison.OrdinalIgnoreCase);
                        if (hasPhoneDesk)
                        {
                            log.LogInformation("{Device}: auto-installed/migrated Android app to Nuvra Dock (com.nuvradock.app)", d);
                            var dump = await Adb(adb, $"-s {d} shell dumpsys package com.nuvradock.app", ct, anyExit: true);
                            if (UsbLink.ParseVersionName(dump) is { } v) UpdateService.AppVersion = v;
                        }
                        else
                        {
                            log.LogWarning("{Device}: auto-install of NuvraDock.apk failed: {Out}", d, installOut.Trim());
                        }
                    }
                    catch (Exception ex) when (ex is IOException or TimeoutException)
                    {
                        log.LogWarning("{Device}: auto-install of NuvraDock.apk error: {Msg}", d, ex.Message);
                    }
                }

                if (hasPhoneDesk && hasOldPhoneDesk)
                {
                    try
                    {
                        log.LogInformation("{Device}: removing legacy PhoneDesk Android packages...", d);
                        await Adb(adb, $"-s {d} uninstall com.phonedesk.app", ct, anyExit: true);
                        await Adb(adb, $"-s {d} uninstall br.com.camilo.phonedesk", ct, anyExit: true);
                        await StartPanelAsync(adb, d, ct, anyExit: true);
                        log.LogInformation("{Device}: removed legacy PhoneDesk Android package and started Nuvra Dock", d);
                    }
                    catch (Exception ex) when (ex is IOException or TimeoutException) { }
                }
            }

            var webRule = WebRule;
            var webRuled = webRule is null || !listable || HasWebRule(list, webRule);
            var ruled = (listable ? HasOwnRule(list) : _reverseSet.Contains(d)) && webRuled;
            var isPhoneDeskApp = _deviceActivity.TryGetValue(d, out var knownAct) && knownAct == PhoneDeskActivity;
            var keyed = isPhoneDeskApp || usb is null || KeyAskedRecently(d, usb.HasKey(d) && !refreshKeys ? KeyRefreshMs : KeyRetryMs);
            if (ruled && keyed && !_missingApp.Contains(d)) continue;
            var hasLegacy = !hasPhoneDesk && (await Adb(adb, $"-s {d} shell pm path net.oxog.phonebox.deskpanel", ct, anyExit: true)).Contains("package:");
            var installed = hasPhoneDesk || hasLegacy;
            if (hasPhoneDesk) _deviceActivity[d] = PhoneDeskActivity;
            else if (hasLegacy) _deviceActivity[d] = LegacyPanelActivity;
            _missingApp = installed ? _missingApp.Where(x => x != d).ToArray() : _missingApp.Union([d]).ToArray();
            if (!installed) { Report($"{d}: the Nuvra Dock app is not installed"); continue; }
            if (hasLegacy && !keyed) await ReadKeyAsync(adb, d, ct);
            if (ruled) continue;
            // the phone had a rule already: this agent restarted (its USB port changed), the phone was not plugged in now
            var moved = HasAnyRule(list);
            if (_stopping) return; // the agent is closing: a rule set now would be left behind (RemoveBeforeThePortCloses)
            // noted before it is sent: a stop that cancels it may come after the adb server applied it
            _pending.Add(d);
            try
            {
                await Adb(adb, $"-s {d} reverse {Rule} {TargetRule}", ct);
                if (webRule is not null)
                    await Adb(adb, $"-s {d} reverse {webRule} {webRule}", ct);
            }
            catch (IOException) { _pending.Remove(d); throw; } // adb refused it: no rule was set
            _pending.Remove(d);
            _reverseSet.Add(d);
            _setHere[d] = sdk;
            if (transports?.TryGetValue(d, out var transport) == true) _transport[d] = transport;
            if (moved) { log.LogInformation("{Device}: adb reverse moved to this agent", d); continue; }
            // the adb server was restarted: the phone was set up already, and is left as it is
            if (_quiet.Remove(d) && Environment.TickCount64 < _quietUntil)
            {
                log.LogInformation("{Device}: adb reverse set again after the adb server restart", d);
                continue;
            }
            // A newly plugged-in phone must not light up while the computer is locked.
            if (cfg.Get().Display.FollowComputerLock && OperatingSystem.IsMacOS())
            {
                await SyncSessionAsync(ct, force: true);
            }
            else if (cfg.Get().Display.OpenOnConnect)
            {
                await Adb(adb, $"-s {d} shell input keyevent KEYCODE_WAKEUP", ct);
                // Settings › Display › wake and unlock: the keyguard is dismissed only when the phone reports it
                // is showing one — no input goes to whatever else is on screen, and a PIN, pattern or password is
                // not passed: "wm dismiss-keyguard" only steps over swipe-to-unlock screens.
                if (cfg.Get().Display.WakeOnUnlock && await KeyguardShowingAsync(adb, d, ct))
                {
                    // optional: a dismiss that fails must not keep the panel from opening (the rule is set already, so
                    // the next round would not come back to open it)
                    try { await Adb(adb, $"-s {d} shell wm dismiss-keyguard", ct); }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                    catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException or System.ComponentModel.Win32Exception)
                    { log.LogInformation("{Device}: the lock screen could not be stepped over ({Why})", d, ex.Message); }
                }
                await StartPanelAsync(adb, d, ct);
                log.LogInformation("{Device}: adb reverse set up, panel opened", d);
            }
            // Settings › Display › open on connect is off: the phone stays as it is (the panel opens when the user starts it).
            else log.LogInformation("{Device}: adb reverse set up", d);
        }
        // Settings › Display › home screen: the app offers itself as a home app; make it the default one (no root needed).
        if (cfg.Get().Display.HomeScreen)
        {
            foreach (var d in devices.Where(d => !_homeSet.Contains(d) && !unreachable.Contains(d)))
            {
                // Android answers a refusal with exit code 1; that must not end the round for the other phones and keep-awake.
                var r = await Adb(adb, $"-s {d} shell cmd package set-home-activity {HomeAlias}", ct, anyExit: true);
                if (!r.Contains("Success")) continue; // the app has not enabled its home entry yet; try again shortly
                _homeSet.Add(d);
                log.LogInformation("{Device}: Nuvra Dock is now the home app", d);
            }
        }
        else _homeSet.Clear();
        // Settings › Display › keep awake: Android's screen saver (Daydream) starts on the dock or charger and covers the
        // panel; turn it off and keep the screen on while plugged in (plain adb settings, no root).
        if (cfg.Get().Display.KeepAwake)
        {
            foreach (var d in devices.Where(d => !_awakeSet.Contains(d) && !_missingApp.Contains(d) && !unreachable.Contains(d)))
            {
                await Adb(adb, $"-s {d} shell settings put secure screensaver_enabled 0", ct);
                await Adb(adb, $"-s {d} shell settings put secure screensaver_activate_on_dock 0", ct);
                await Adb(adb, $"-s {d} shell settings put secure screensaver_activate_on_sleep 0", ct);
                await Adb(adb, $"-s {d} shell settings put global stay_on_while_plugged_in 7", ct);
                _awakeSet.Add(d);
                log.LogInformation("{Device}: screen saver off, stays awake while plugged in", d);
            }
        }
        else _awakeSet.Clear();
        await ReopenClosedPanelsAsync(adb, devices, unreachable, ct);
        Report($"phone connected: {Devices}");
    }

    // Panel watchdog: the panel is opened once per connection, so when Android ends the app later on (memory, battery
    // saving, a crash after days on screen) while the phone stays connected, nothing brought it back. Once a minute each
    // phone is asked whether the app still runs; a phone where it no longer does gets the panel opened again, at most
    // ReopenLimit times an hour (an app that keeps dying, or that the user keeps closing, is then left alone).
    private readonly Dictionary<string, long> _panelCheckedAt = [];
    private readonly Dictionary<string, List<long>> _panelReopenedAt = [];
    internal const long PanelCheckMs = 60_000, ReopenWindowMs = 3_600_000;
    internal const int ReopenLimit = 3;

    private async Task ReopenClosedPanelsAsync(string adb, string[] devices, HashSet<string> unreachable, CancellationToken ct)
    {
        foreach (var gone in _panelCheckedAt.Keys.Except(devices).ToList()) { _panelCheckedAt.Remove(gone); _panelReopenedAt.Remove(gone); }
        var display = cfg.Get().Display;
        if (!display.OpenOnConnect || display.FollowComputerLock) return;
        var now = Environment.TickCount64;
        foreach (var d in devices)
        {
            if (unreachable.Contains(d) || _missingApp.Contains(d) || ActivityFor(d) != PhoneDeskActivity) continue;
            // the panel has just been opened on this connection: the first check waits a full minute
            if (!_panelCheckedAt.TryGetValue(d, out var at)) { _panelCheckedAt[d] = now; continue; }
            if (now - at < PanelCheckMs) continue;
            _panelCheckedAt[d] = now;
            bool? running;
            try { running = AppRunning(await AdbResult(adb, $"-s {d} shell pidof {PhoneDeskActivity.Split('/')[0]}", ct)); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException or System.ComponentModel.Win32Exception) { continue; }
            if (running != false) continue; // running, or a phone that cannot say: leave it as it is
            var recent = _panelReopenedAt.TryGetValue(d, out var list) ? list : _panelReopenedAt[d] = [];
            recent.RemoveAll(t => now - t > ReopenWindowMs);
            if (recent.Count >= ReopenLimit)
            {
                if (recent.Count == ReopenLimit) { recent.Add(now); log.LogWarning("{Device}: the panel keeps closing on the phone; not reopening it for the next hour", d); }
                continue;
            }
            recent.Add(now);
            try
            {
                await Adb(adb, $"-s {d} shell input keyevent KEYCODE_WAKEUP", ct, anyExit: true);
                await StartPanelAsync(adb, d, ct, anyExit: IsWireless(d));
                log.LogInformation("{Device}: the panel had closed on the phone; opened it again", d);
            }
            catch (Exception ex) when (ex is IOException or TimeoutException)
            {
                log.LogWarning("{Device}: the panel had closed on the phone and could not be opened again ({Message})", d, ex.Message);
            }
        }
    }

    /// <summary>
    /// Reads "pidof &lt;package&gt;": a process id means the app runs; exit code 1 with no output means it does not. Anything
    /// else (no pidof on an old Android, an error) is unknown: null.
    /// </summary>
    internal static bool? AppRunning(ToolProcess.Result r)
    {
        var output = (r.Output ?? "").Trim();
        if (r.ExitCode == 0 && output.Length > 0 && output.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(p => p.All(char.IsAsciiDigit))) return true;
        if (r.ExitCode == 1 && output.Length == 0 && string.IsNullOrWhiteSpace(r.Error)) return false;
        return null;
    }

    /// <summary>
    /// Reads the phone app's USB key and gives the app this agent's certificate fingerprint (see <see cref="UsbLink"/>),
    /// once the key provider is known to be the app's own. An app from before the key has no provider: it can't use
    /// USB until it is updated, which the settings page offers once it knows the app's version.
    /// </summary>
    private async Task ReadKeyAsync(string adb, string d, CancellationToken ct)
    {
        if (usb is null) return;
        _keyTriedAt[d] = Environment.TickCount64;
        var dump = await Adb(adb, $"-s {d} shell dumpsys package {UsbLink.Package}", ct, anyExit: true);
        var key = UsbLink.OwnsKeyProvider(dump)
            ? UsbLink.ParseKey(await Adb(adb, $"-s {d} shell content query --uri {UsbLink.KeyUri}", ct, anyExit: true))
            : null;
        if (key is not null)
        {
            await Adb(adb, $"-s {d} shell content insert --uri {UsbLink.PinUri} --bind fp:s:{usb.Pin}", ct, anyExit: true);
            usb.SetKey(d, key);
            _oldApp.Remove(d);
            return;
        }
        usb.Forget(d);
        if (!_oldApp.Add(d)) return;
        log.LogWarning("{Device}: the Nuvra Dock app on the phone is too old for this agent's USB connection; update it from the settings page", d);
        // it can't report its version over USB any more, so the update check takes it from here
        if (UsbLink.ParseVersionName(dump) is { } version)
            UpdateService.AppVersion ??= version;
        else
        {
            var nuvraDump = await Adb(adb, $"-s {d} shell dumpsys package com.nuvradock.app", ct, anyExit: true);
            if (UsbLink.ParseVersionName(nuvraDump) is { } nv) UpdateService.AppVersion ??= nv;
        }
    }

    private bool KeyAskedRecently(string d, long window) =>
        _keyTriedAt.TryGetValue(d, out var at) && Environment.TickCount64 - at < window;

    /// <summary>
    /// True when a "dumpsys window" dump says a keyguard is on screen. Which flag says so depends on the build:
    /// "mShowingLockscreen=true" (Android 11 and older), "isKeyguardShowing=true" (Android 12 and newer), or only
    /// "showing=true" on devices whose window service prints neither — measured on a Redmi Note 7 (MIUI 12.5, Android
    /// 10), which when locked printed just "showing=true", "showingAndNotOccluded=true", "secure=false" and
    /// "mDreamingLockscreen=true", and when unlocked printed "showing=false". "showing=" is therefore compared as a
    /// whole trimmed line, so MIUI's "showingAndNotOccluded=true", which is not a keyguard state, cannot match. A dump
    /// that names no flag reads false: the unlock is then skipped, which is the safe direction, the phone being left as
    /// it is rather than acted on blindly.
    /// </summary>
    /// <summary>Whether the phone shows a keyguard; a dump that fails or takes too long reads false, so the unlock is
    /// skipped and the panel still opens.</summary>
    private async Task<bool> KeyguardShowingAsync(string adb, string d, CancellationToken ct)
    {
        try { return KeyguardShowing(await Adb(adb, $"-s {d} shell dumpsys window", ct, anyExit: true)); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException or System.ComponentModel.Win32Exception)
        {
            log.LogInformation("{Device}: could not read the lock screen state ({Why}); not unlocking", d, ex.Message);
            return false;
        }
    }

    internal static bool KeyguardShowing(string dumpsysWindow) =>
        dumpsysWindow.Contains("mShowingLockscreen=true", StringComparison.Ordinal) ||
        dumpsysWindow.Contains("isKeyguardShowing=true", StringComparison.Ordinal) ||
        dumpsysWindow.Split('\n').Any(line => line.Trim() == "showing=true");

    /// <summary>True when "reverse --list" has any rule for the phone's tcp:8765, whatever it points at.</summary>
    internal static bool HasAnyRule(string list) => list.Split('\n')
        .Select(l => l.Split([' ', '\t', '\r'], StringSplitOptions.RemoveEmptyEntries))
        .Any(p => p.Length >= 2 && p[^2] == Rule);

    /// <summary>
    /// True when "reverse --list" has this agent's rule: phone tcp:8765 to this agent's port. A rule left by an agent on
    /// another port (--port) points the phone at a dead port; lines read "&lt;transport&gt; &lt;phone&gt; &lt;computer&gt;".
    /// </summary>
    private bool HasOwnRule(string list) => list.Split('\n')
        .Select(l => l.Split([' ', '\t', '\r'], StringSplitOptions.RemoveEmptyEntries))
        .Any(p => p.Length >= 2 && p[^2] == Rule && p[^1] == TargetRule);

    private static bool HasWebRule(string list, string webRule) => list.Split('\n')
        .Select(l => l.Split([' ', '\t', '\r'], StringSplitOptions.RemoveEmptyEntries))
        .Any(p => p.Length >= 2 && p[^2] == webRule && p[^1] == webRule);

    /// <summary>
    /// Wireless ADB reconciliation (Windows, macOS &amp; Linux):
    /// - Provisioning a USB-attached phone with <c>adb tcpip 5555</c> is strictly opt-in via <see cref="LanConfig.AdbWifiAuto"/>
    ///   (disabled by default so TCP port 5555 is never opened on a phone without user consent).
    /// - Reconnecting already-remembered wireless devices in <c>wifi-adb-devices.json</c> (and remembering active
    ///   <c>IP:5555</c> sessions) always runs when LAN is enabled so existing Wi-Fi ADB setups survive PC reboots.
    /// </summary>
    private async Task<string> ReconcileWirelessAdbAsync(string adb, string listed, CancellationToken ct)
    {
        var lan = cfg.Get().Lan;
        if (!lan.Enabled && !lan.WebEnabled) return listed;

        var rows = listed.Split('\n').Skip(1)
            .Select(l => l.Trim().Split('\t', StringSplitOptions.RemoveEmptyEntries))
            .Where(p => p.Length >= 2)
            .ToList();

        var usbDevices = rows
            .Where(p => p[1] == "device" && !p[0].Contains(':') && !p[0].StartsWith("emulator-", StringComparison.OrdinalIgnoreCase))
            .Select(p => p[0])
            .ToArray();

        _wifiProvisioned.IntersectWith(usbDevices);
        var savedMap = LoadWifiDevices();
        var mapDirty = false;
        var changed = false;

        if (lan.AdbWifiAuto)
        {
            foreach (var usbSerial in usbDevices)
            {
                if (!_wifiProvisioned.Add(usbSerial)) continue;
                try
                {
                    var ipOut = await Adb(adb, $"-s {usbSerial} shell ip -f inet addr show", ct, anyExit: true);
                    var phoneIp = ExtractAndroidWifiIpv4(ipOut);
                    if (phoneIp is null) continue;

                    if (!savedMap.TryGetValue(usbSerial, out var prevIp) || prevIp != phoneIp)
                    {
                        savedMap[usbSerial] = phoneIp;
                        mapDirty = true;
                    }

                    var curPort = (await Adb(adb, $"-s {usbSerial} shell getprop service.adb.tcp.port", ct, anyExit: true)).Trim();
                    if (curPort != WifiAdbPort.ToString())
                    {
                        await Adb(adb, $"-s {usbSerial} tcpip {WifiAdbPort}", ct, anyExit: true);
                        await Task.Delay(1500, ct);
                    }
                    var target = $"{phoneIp}:{WifiAdbPort}";
                    if (!rows.Any(p => p[0] == target && p[1] == "device"))
                    {
                        await Adb(adb, $"connect {target}", ct, anyExit: true);
                        changed = true;
                    }
                }
                catch (Exception ex) when (ex is IOException or TimeoutException) { }
            }
        }

        // With Wi-Fi ADB provisioning on, also learn an already-connected wireless IP:5555 device so a session the user
        // started by hand survives a PC reboot. Off: only phones remembered earlier are reconnected (below).
        foreach (var row in rows.Where(p => lan.AdbWifiAuto && p[1] == "device" && p[0].EndsWith($":{WifiAdbPort}", StringComparison.Ordinal)))
        {
            var hostPart = row[0][..^(WifiAdbPort.ToString().Length + 1)];
            if (System.Net.IPAddress.TryParse(hostPart, out _) && !savedMap.Values.Contains(hostPart, StringComparer.Ordinal))
            {
                savedMap[$"wifi-{hostPart}"] = hostPart;
                mapDirty = true;
            }
        }

        if (mapDirty) SaveWifiDevices(savedMap);

        var now = Clock();
        if (!changed && savedMap.Count > 0 && now - _lastWifiProbeMs >= WifiProbeIntervalMs)
        {
            _lastWifiProbeMs = now;
            // phones remembered by their serial that are still missing after this round: looked for at a new address below
            var missing = new List<string>();
            foreach (var (savedKey, savedIp) in savedMap.GroupBy(kv => kv.Value, StringComparer.Ordinal).Select(g => (g.First().Key, g.Key)).ToList())
            {
                if (!System.Net.IPAddress.TryParse(savedIp, out _)) continue;
                var target = $"{savedIp}:{WifiAdbPort}";
                var existing = rows.FirstOrDefault(p => p[0] == target);
                if (existing is not null && existing[1] == "device") continue;
                var bySerial = !savedKey.StartsWith("wifi-", StringComparison.Ordinal);
                // already back through another address (found by the search below in an earlier round)
                if (bySerial && rows.Any(p => p[1] == "device" && p[0].Contains(':') && _wifiSerials.TryGetValue(p[0], out var sn) && sn == savedKey)) continue;

                if (existing is not null)
                    try { await Adb(adb, $"disconnect {target}", ct, anyExit: true); } catch { }

                var back = false;
                if (await TcpReachableAsync(savedIp, WifiAdbPort, 1500, ct))
                {
                    try
                    {
                        await Adb(adb, $"connect {target}", ct, anyExit: true);
                        // the address may belong to another device now (DHCP): a phone remembered by its serial must answer
                        // with that serial, or the connection is dropped (the phone is then looked for elsewhere)
                        if (bySerial)
                        {
                            var answer = (await Adb(adb, ["-s", target, "shell", "getprop", "ro.serialno"], ct, anyExit: true)).Trim();
                            if (string.Equals(answer, savedKey, StringComparison.Ordinal)) back = true;
                            else
                            {
                                try { await Adb(adb, $"disconnect {target}", ct, anyExit: true); } catch { }
                                if (answer.Length > 0 && !answer.Contains("error", StringComparison.OrdinalIgnoreCase))
                                    log.LogWarning("{Target}: another device answers at this address now", target);
                            }
                        }
                        else back = true;
                        if (back)
                        {
                            log.LogInformation("{Target}: reconnected automatically over Wi-Fi ADB", target);
                            changed = true;
                        }
                    }
                    catch (Exception ex) when (ex is IOException or TimeoutException) { }
                }
                if (!back && bySerial) missing.Add(savedKey);
            }

            // The phone came back with another address (the router gave it a new one, e.g. after the phone or the
            // computer restarted). Look for it by its serial: in the phone's own mDNS announcement, and at the address
            // the panel last reached this computer from with the phone's key. Only an answer with the same serial is kept,
            // so no other device on the network is touched beyond a connection attempt that it refuses.
            if (missing.Count > 0 && now - _lastWifiSearchMs >= WifiSearchIntervalMs)
            {
                _lastWifiSearchMs = now;
                var found = await FindMovedPhonesAsync(adb, missing, savedMap, ct);
                foreach (var (serial, ip) in found)
                {
                    changed = true;
                    if (ip is null || savedMap.TryGetValue(serial, out var had) && had == ip) continue;
                    savedMap[serial] = ip;
                    mapDirty = true;
                }
                if (mapDirty) SaveWifiDevices(savedMap);
            }
        }

        if (!changed) return listed;
        try { return await Adb(adb, "devices", ct); }
        catch (Exception ex) when (ex is IOException or TimeoutException) { return listed; }
    }

    private long _lastWifiSearchMs;
    private const long WifiSearchIntervalMs = 30_000;
    /// <summary>"ip:port" -> serial of the phones the search below connected, for the ones on a port other than 5555.</summary>
    private readonly Dictionary<string, string> _wifiSerials = new(StringComparer.Ordinal);

    // where the panel last reached the Wi-Fi web port from with the phone's key: ip -> when
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> s_panelAddresses = new();

    /// <summary>The panel reached this computer from <paramref name="remote"/> with the phone's key (LAN web port).</summary>
    internal static void NotePhoneLanAddress(System.Net.IPAddress remote)
    {
        if (remote.IsIPv4MappedToIPv6) remote = remote.MapToIPv4();
        if (remote.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork || System.Net.IPAddress.IsLoopback(remote)) return;
        s_panelAddresses[remote.ToString()] = Clock();
        if (s_panelAddresses.Count > 16)
            foreach (var old in s_panelAddresses.OrderBy(kv => kv.Value).Take(s_panelAddresses.Count - 16).ToList())
                s_panelAddresses.TryRemove(old.Key, out _);
    }

    /// <summary>
    /// Parses <c>adb mdns services</c>: "adb-SERIAL[-xxxx]  _adb._tcp / _adb-tls-connect._tcp  ip:port" lines, with the
    /// serial read from the service name. Returns (serial-part of the name, ip, port).
    /// </summary>
    internal static List<(string Name, string Ip, int Port)> ParseMdnsServices(string output)
    {
        var list = new List<(string, string, int)>();
        foreach (var line in output.Split('\n'))
        {
            var parts = line.Split([' ', '\t', '\r'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3 || !parts[0].StartsWith("adb-", StringComparison.Ordinal)) continue;
            if (!parts.Any(x => x.StartsWith("_adb._tcp", StringComparison.Ordinal) || x.StartsWith("_adb-tls-connect._tcp", StringComparison.Ordinal))) continue;
            var addr = parts[^1];
            var colon = addr.LastIndexOf(':');
            if (colon <= 0 || !int.TryParse(addr[(colon + 1)..], out var port) || port is <= 0 or > 65535) continue;
            var ip = addr[..colon];
            if (!System.Net.IPAddress.TryParse(ip, out var parsed) || parsed.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
            list.Add((parts[0], ip, port));
        }
        return list;
    }

    /// <summary>True when an mDNS service name ("adb-SERIAL" or "adb-SERIAL-xxxxxx") belongs to <paramref name="serial"/>.</summary>
    internal static bool MdnsNameMatches(string name, string serial) =>
        name.Equals("adb-" + serial, StringComparison.Ordinal) || name.StartsWith("adb-" + serial + "-", StringComparison.Ordinal);

    /// <summary>
    /// Looks for remembered phones that are not at their saved address and connects the ones it finds. Returns every
    /// phone found: serial -> its new IP, or null when it was found on its Wireless debugging port (not saved: it changes).
    /// </summary>
    private async Task<Dictionary<string, string?>> FindMovedPhonesAsync(string adb, List<string> serials, Dictionary<string, string> savedMap, CancellationToken ct)
    {
        var found = new Dictionary<string, string?>(StringComparer.Ordinal);
        var candidates = new List<(string Serial, string Ip, int Port)>();
        try
        {
            var mdns = ParseMdnsServices(await Adb(adb, "mdns services", ct, anyExit: true, timeoutSec: 6));
            foreach (var serial in serials)
                foreach (var svc in mdns.Where(m => MdnsNameMatches(m.Name, serial)).OrderBy(m => m.Port == WifiAdbPort ? 0 : 1))
                    candidates.Add((serial, svc.Ip, svc.Port));
        }
        catch (Exception ex) when (ex is IOException or TimeoutException) { }

        // the panel's own address: one phone remembered here and one address the panel came from lately is that phone
        var recent = s_panelAddresses.Where(kv => Clock() - kv.Value < 10 * 60_000).Select(kv => kv.Key)
            .Where(ip => !savedMap.ContainsValue(ip)).ToList();
        foreach (var serial in serials)
            foreach (var ip in recent)
                if (!candidates.Any(c => c.Serial == serial && c.Ip == ip)) candidates.Add((serial, ip, WifiAdbPort));

        foreach (var (serial, ip, port) in candidates)
        {
            if (found.ContainsKey(serial)) continue;
            if (!await TcpReachableAsync(ip, port, 1500, ct)) continue;
            var target = $"{ip}:{port}";
            try
            {
                await Adb(adb, $"connect {target}", ct, anyExit: true);
                var answer = (await Adb(adb, ["-s", target, "shell", "getprop", "ro.serialno"], ct, anyExit: true)).Trim();
                if (!string.Equals(answer, serial, StringComparison.Ordinal))
                {
                    try { await Adb(adb, $"disconnect {target}", ct, anyExit: true); } catch { }
                    continue;
                }
                _wifiSerials[target] = serial;
                log.LogInformation("{Serial}: found again over Wi-Fi at {Target} (its address changed), reconnected", serial, target);
                // a port other than 5555 is the phone's own Wireless debugging port, which changes: looked up again next time
                found[serial] = port == WifiAdbPort ? ip : null;
            }
            catch (Exception ex) when (ex is IOException or TimeoutException) { }
        }
        return found;
    }

    internal static string? ExtractAndroidWifiIpv4(string ipAddrOutput)
    {
        string? currentIface = null;
        string? fallbackPrivateIp = null;
        foreach (var rawLine in ipAddrOutput.Split('\n'))
        {
            var line = rawLine.Trim();
            var headerMatch = System.Text.RegularExpressions.Regex.Match(line, @"^\d+:\s+([A-Za-z0-9_.-]+):");
            if (headerMatch.Success)
            {
                currentIface = headerMatch.Groups[1].Value;
                continue;
            }
            if (currentIface is null || currentIface.Equals("lo", StringComparison.OrdinalIgnoreCase)
                || currentIface.StartsWith("rmnet", StringComparison.OrdinalIgnoreCase)
                || currentIface.StartsWith("ccmni", StringComparison.OrdinalIgnoreCase)
                || currentIface.StartsWith("tun", StringComparison.OrdinalIgnoreCase))
                continue;

            var inetMatch = System.Text.RegularExpressions.Regex.Match(line, @"^inet\s+(\d+\.\d+\.\d+\.\d+)/");
            if (!inetMatch.Success || !System.Net.IPAddress.TryParse(inetMatch.Groups[1].Value, out var ip)) continue;
            if (!Lan.IsPrivateLanRemote(ip) || System.Net.IPAddress.IsLoopback(ip)) continue;

            if (currentIface.Contains("wlan", StringComparison.OrdinalIgnoreCase)
                || currentIface.StartsWith("ap", StringComparison.OrdinalIgnoreCase)
                || currentIface.StartsWith("wifi", StringComparison.OrdinalIgnoreCase))
                return inetMatch.Groups[1].Value;

            fallbackPrivateIp ??= inetMatch.Groups[1].Value;
        }
        return fallbackPrivateIp;
    }

    /// <summary>
    /// A phone paired in the Studio with the Wireless debugging code: remembered by its serial, so the round below finds
    /// it again by its mDNS announcement after a restart or a new address (its connect port changes every time).
    /// </summary>
    internal async Task RememberPairedPhoneAsync(string serial, string target, CancellationToken ct)
    {
        var colon = target.LastIndexOf(':');
        if (colon <= 0) return;
        var ip = target[..colon];
        var held = await _round.WaitAsync(TimeSpan.FromSeconds(15), ct);
        try
        {
            var map = LoadWifiDevices();
            if (!map.TryGetValue(serial, out var had) || had != ip) { map[serial] = ip; SaveWifiDevices(map); }
            if (held) _wifiSerials[target] = serial;
            log.LogInformation("{Serial}: paired over Wi-Fi with a code, connected at {Target}", serial, target);
        }
        finally { if (held) _round.Release(); }
    }

    private Dictionary<string, string> LoadWifiDevices()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (File.Exists(WifiDevicesPath))
            {
                var parsed = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(WifiDevicesPath));
                if (parsed is not null)
                    foreach (var kv in parsed)
                        if (!string.IsNullOrWhiteSpace(kv.Value)) map[kv.Key] = kv.Value.Trim();
            }
            else if (File.Exists(LegacyWifiIpPath))
            {
                var legacy = File.ReadAllText(LegacyWifiIpPath).Trim();
                if (!string.IsNullOrEmpty(legacy)) map["default"] = legacy;
            }
        }
        catch { }
        return map;
    }

    private void SaveWifiDevices(Dictionary<string, string> map)
    {
        try { AppPaths.WriteAllTextPrivate(WifiDevicesPath, System.Text.Json.JsonSerializer.Serialize(map)); }
        catch { }
    }

    private static async Task<bool> TcpReachableAsync(string host, int port, int timeoutMs, CancellationToken ct)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(timeoutMs);
            using var client = new System.Net.Sockets.TcpClient();
            await client.ConnectAsync(host, port, timeoutCts.Token);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return false; }
    }

    private void SetDevices(string[] devices)
    {
        _awakeSet.IntersectWith(devices);
        _reverseSet.IntersectWith(devices); // plugged in again: the rule has to be set again
        foreach (var gone in _sdk.Keys.Except(devices).ToList()) _sdk.Remove(gone);
        foreach (var gone in _transport.Keys.Except(devices).ToList()) _transport.Remove(gone);
        var changed = string.Join(",", devices) != string.Join(",", _devices);
        _devices = devices;
        if (changed) StateChanged?.Invoke();
    }

    private void Report(string state)
    {
        if (state == _lastState) return;
        _lastState = state;
        log.LogInformation("{State}", state);
    }

    /// <summary>
    /// Locates NuvraDock.apk on disk or extracts the APK embedded inside the agent binary so first-time USB
    /// setup always works offline and out of the box on Windows, macOS and Linux.
    /// </summary>
    public static string? ResolveBundledApk()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "NuvraDock.apk"),
            Path.Combine(AppPaths.InstallDir, "NuvraDock.apk"),
            Path.Combine(AppPaths.LocalDir, "app", "NuvraDock.apk"),
            Path.Combine(AppPaths.LocalDir, $"NuvraDock-{AppPaths.Version}.apk"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NuvraDock", "app", "NuvraDock.apk"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "PhoneDesk", "NuvraDock.apk"),
        };
        if (candidates.FirstOrDefault(File.Exists) is { } existing) return existing;

        try
        {
            using var stream = AppPaths.Resource("NuvraDock.apk");
            if (stream is null) return null;
            Directory.CreateDirectory(AppPaths.LocalDir);
            var extracted = Path.Combine(AppPaths.LocalDir, $"NuvraDock-{AppPaths.Version}.apk");
            var tmp = extracted + ".tmp";
            using (var fs = File.Create(tmp)) stream.CopyTo(fs);
            File.Move(tmp, extracted, overwrite: true);
            return extracted;
        }
        catch { return null; }
    }

    private async Task<string?> TryAutoInstallPlatformToolsAsync(CancellationToken ct)
    {
        var now = Clock();
        if (_lastAdbDownloadAttemptMs != 0 && now - _lastAdbDownloadAttemptMs < 600_000) return null;
        _lastAdbDownloadAttemptMs = now;

        // Versao fixa (r37.0.3) pinada por SHA-256 calculado em 2026-12-02 (SHA-1 conferido em repository2-3.xml do Google).
        // Aborta e apaga o arquivo se houver qualquer divergencia de hash.
        (string Url, string ExpectedSha256)? pkg = OperatingSystem.IsWindows()
            ? ("https://dl.google.com/android/repository/platform-tools_r37.0.3-win.zip",
               "89d108360a3bf2924d3bea837239edaccc22fd6ff5befd3787c4348a9fe4f09d")
            : OperatingSystem.IsMacOS()
                ? ("https://dl.google.com/android/repository/platform-tools_r37.0.3-darwin.zip",
                   "df21339b9371fef9b19264404338dc686f59a88a1dce634b963da344909001d6")
                : OperatingSystem.IsLinux() && System.Runtime.InteropServices.RuntimeInformation.OSArchitecture == System.Runtime.InteropServices.Architecture.X64
                    ? ("https://dl.google.com/android/repository/platform-tools_r37.0.3-linux.zip",
                       "214548146cadb2ca3508143d8a1d4be4c59de5bb837253e3ede89ed74cf450d1")
                    : null;
        if (pkg is null) return null;
        var (url, expectedSha256) = pkg.Value;

        _downloadingAdb = true;
        StateChanged?.Invoke();
        try
        {
            var ptRoot = Path.Combine(AppPaths.LocalDir, "platform-tools");
            var adbName = OperatingSystem.IsWindows() ? "adb.exe" : "adb";
            var adbTarget = Path.Combine(ptRoot, adbName);
            if (File.Exists(adbTarget)) return adbTarget;

            log.LogInformation("adb not found on system; downloading pinned Android Platform Tools r37.0.3 from Google...");
            Directory.CreateDirectory(AppPaths.LocalDir);
            var zipPath = Path.Combine(AppPaths.LocalDir, "platform-tools.zip.part");
            using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) })
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd("NuvraDock/" + AppPaths.Version);
                using var res = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
                res.EnsureSuccessStatusCode();
                await using var src = await res.Content.ReadAsStreamAsync(ct);
                await using var dst = File.Create(zipPath);
                await src.CopyToAsync(dst, ct);
            }

            string actualSha256;
            await using (var verifyStream = File.OpenRead(zipPath))
            {
                var hashBytes = await System.Security.Cryptography.SHA256.HashDataAsync(verifyStream, ct);
                actualSha256 = Convert.ToHexString(hashBytes).ToLowerInvariant();
            }
            if (!string.Equals(actualSha256, expectedSha256, StringComparison.Ordinal))
            {
                try { File.Delete(zipPath); } catch { }
                throw new InvalidDataException($"Android Platform Tools SHA-256 mismatch (expected {expectedSha256}, got {actualSha256})");
            }
            log.LogInformation("Android Platform Tools SHA-256 verified ({Hash})", actualSha256);

            var staging = Path.Combine(AppPaths.LocalDir, "platform-tools-staging");
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            ZipFile.ExtractToDirectory(zipPath, staging);
            try { File.Delete(zipPath); } catch { }

            var extractedDir = Directory.Exists(Path.Combine(staging, "platform-tools"))
                ? Path.Combine(staging, "platform-tools") : staging;
            if (Directory.Exists(ptRoot)) Directory.Delete(ptRoot, true);
            Directory.Move(extractedDir, ptRoot);
            try { if (Directory.Exists(staging)) Directory.Delete(staging, true); } catch { }

            if (!OperatingSystem.IsWindows() && File.Exists(adbTarget))
                File.SetUnixFileMode(adbTarget, (UnixFileMode)0b111_101_101);

            if (File.Exists(adbTarget))
            {
                log.LogInformation("Android Platform Tools installed automatically at {Path}", adbTarget);
                return adbTarget;
            }
            return null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.LogWarning("Auto-download of Android Platform Tools failed: {Msg}", ex.Message);
            return null;
        }
        finally
        {
            _downloadingAdb = false;
            StateChanged?.Invoke();
        }
    }

    public static string? FindAdb(string? configured)
    {
        if (!string.IsNullOrEmpty(configured) && File.Exists(configured)) return configured;
        var candidates = new List<string>();
        if (!OperatingSystem.IsWindows())
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            candidates.Add(Path.Combine(AppContext.BaseDirectory, "adb"));
            candidates.Add(Path.Combine(AppContext.BaseDirectory, "platform-tools", "adb"));
            candidates.Add(Path.Combine(AppPaths.LocalDir, "platform-tools", "adb"));
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':', StringSplitOptions.RemoveEmptyEntries))
                candidates.Add(Path.Combine(dir, "adb"));
            candidates.AddRange([Path.Combine(home, "Android", "Sdk", "platform-tools", "adb"), Path.Combine(home, "Library", "Android", "sdk", "platform-tools", "adb"),
                "/opt/homebrew/bin/adb", "/usr/local/bin/adb", "/usr/bin/adb", "/usr/lib/android-sdk/platform-tools/adb"]);
            return candidates.FirstOrDefault(File.Exists);
        }
        candidates.Add(Path.Combine(AppContext.BaseDirectory, "adb.exe"));
        candidates.Add(Path.Combine(AppContext.BaseDirectory, "platform-tools", "adb.exe"));
        candidates.Add(Path.Combine(AppPaths.LocalDir, "platform-tools", "adb.exe"));
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
            candidates.Add(Path.Combine(dir.Trim().Trim('"'), "adb.exe")); // PATH entries may be quoted
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        candidates.Add(Path.Combine(local, "Android", "Sdk", "platform-tools", "adb.exe"));
        var winget = Path.Combine(local, "Microsoft", "WinGet", "Packages");
        if (Directory.Exists(winget))
            candidates.AddRange(Directory.GetDirectories(winget, "Google.PlatformTools*")
                .Select(d => Path.Combine(d, "platform-tools", "adb.exe")));
        return candidates.FirstOrDefault(File.Exists);
    }

    /// <summary>serial -> transport id from "adb devices -l" (adb 1.0.40 and later); empty when adb does not say.</summary>
    private static async Task<Dictionary<string, string>> Transports(string adb, CancellationToken ct)
    {
        var map = new Dictionary<string, string>();
        try
        {
            foreach (var line in (await Adb(adb, "devices -l", ct)).Split('\n').Skip(1))
            {
                var parts = line.Split((char[])[' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 1 && parts.FirstOrDefault(x => x.StartsWith("transport_id:", StringComparison.Ordinal)) is { } id)
                    map[parts[0]] = id["transport_id:".Length..];
            }
        }
        catch (Exception ex) when (ex is IOException or TimeoutException) { }
        return map;
    }

    internal static Task<string> Adb(string adb, string args, CancellationToken ct, bool anyExit = false, int timeoutSec = 8) =>
        RunAdb(new ProcessStartInfo(adb, args), ct, anyExit, timeoutSec);

    /// <summary>The same with each argument kept separate (a serial is passed as it is).</summary>
    internal static Task<string> Adb(string adb, IEnumerable<string> args, CancellationToken ct, bool anyExit = false, int timeoutSec = 8)
    {
        var psi = new ProcessStartInfo(adb);
        foreach (var a in args) psi.ArgumentList.Add(a);
        return RunAdb(psi, ct, anyExit, timeoutSec);
    }

    /// <summary>Runs adb and returns its exit code and both outputs, without throwing on a non-zero exit.</summary>
    internal static async Task<ToolProcess.Result> AdbResult(string adb, string args, CancellationToken ct, int timeoutSec = 8)
    {
        if (SessionEnding) throw new OperationCanceledException("the session is ending");
        var psi = new ProcessStartInfo(adb, args)
        {
            RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
            WorkingDirectory = AppPaths.NeutralCwd,
        };
        return await ToolProcess.RunAsync(psi, TimeSpan.FromSeconds(timeoutSec), ct);
    }

    private static async Task<string> RunAdb(ProcessStartInfo psi, CancellationToken ct, bool anyExit, int timeoutSec = 8)
    {
        if (SessionEnding) throw new OperationCanceledException("the session is ending");
        psi.RedirectStandardOutput = psi.RedirectStandardError = true;
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.WorkingDirectory = AppPaths.NeutralCwd;
        var result = await ToolProcess.RunAsync(psi, TimeSpan.FromSeconds(timeoutSec), ct);
        if (result.ExitCode != 0 && !anyExit) throw new IOException($"ADB exited with code {result.ExitCode}");
        return result.Output + (anyExit ? "\n" + result.Error : "");
    }
}

/// <summary>
/// When the adb server counts as hung: its "devices" call has timed out for <paramref name="silentMs"/> in a row. A
/// restart is not repeated within <paramref name="cooldownMs"/>, so a server that is slow for some other reason is
/// not restarted over and over.
/// </summary>
internal sealed class AdbWatchdog(long silentMs = 60_000, long cooldownMs = 300_000)
{
    private long? _silentSince, _restartedAt;

    /// <summary>The server answered (or the silence doesn't count, as during an install): the minute starts over. The
    /// cooldown after a restart is kept.</summary>
    public void Answered() => _silentSince = null;

    /// <returns>True when the server should be restarted now.</returns>
    public bool Silent(long now)
    {
        _silentSince ??= now;
        if (now - _silentSince < silentMs || now - _restartedAt < cooldownMs) return false;
        _restartedAt = now;
        _silentSince = null; // a fresh minute before the next one
        return true;
    }
}
