using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>
/// "Otimizar celular para painel": turns off a short, fixed list of factory apps (ads, telemetry, clutter) with
/// <c>pm disable-user --user 0</c>. Nothing is uninstalled: every app the Nuvra turned off is written down per phone and
/// "Desfazer tudo" turns it back on with <c>pm enable</c>. Only packages on this list are ever touched (the list is the
/// allow-list), so the launcher, keyboard, WebView, phone, SMS, Play Store and the Nuvra app itself are never affected.
/// Package choices adapted from DoAide-Debloat's Samsung and generic profiles (MIT, github.com/DoAideAi/DoAide-Debloat).
/// </summary>
internal static class PhoneOptimizer
{
    /// <summary>group: ads (ads and telemetry, ticked), junk (no use on a panel, ticked), ask (unticked, the owner decides).</summary>
    internal sealed record Item(string Package, string Group, string Label);

    internal static readonly Item[] List =
    [
        // ---- propaganda e telemetria
        new("com.samsung.android.rubin.app", "ads", "Serviço de personalização (perfil de uso para anúncios)"),
        new("com.samsung.android.app.spage", "ads", "Samsung Free (notícias e anúncios à esquerda da tela inicial)"),
        new("com.samsung.android.smartsuggestions", "ads", "Sugestões inteligentes (feitas com dados de uso)"),
        new("com.samsung.android.beaconmanager", "ads", "Busca de beacons Bluetooth em segundo plano"),
        new("com.samsung.android.bbc.bbcagent", "ads", "Agente de relatório de erros"),
        new("com.facebook.services", "ads", "Facebook Services (coleta em segundo plano)"),
        new("com.google.android.feedback", "ads", "Envio de feedback e falhas do Google"),
        new("com.glance.internet", "ads", "Glance (notícias e anúncios na tela de bloqueio)"),
        // ---- sem uso num painel
        new("com.samsung.android.app.tips", "junk", "Dicas"),
        new("com.samsung.android.mateagent", "junk", "Galaxy Friends"),
        new("com.samsung.android.kidsinstaller", "junk", "Instalador do Samsung Kids"),
        new("com.sec.android.app.kidshome", "junk", "Samsung Kids"),
        new("com.samsung.android.app.watchmanagerstub", "junk", "Instalador do Galaxy Wearable"),
        new("com.samsung.android.aremoji", "junk", "AR Emoji"),
        new("com.samsung.android.ardrawing", "junk", "AR Doodle"),
        new("com.samsung.android.arzone", "junk", "AR Zone"),
        new("com.samsung.android.livestickers", "junk", "Figurinhas AR"),
        new("com.samsung.android.tvplus", "junk", "Samsung TV Plus"),
        new("com.samsung.android.drivelink.stub", "junk", "Modo carro (instalador)"),
        new("com.samsung.android.coldwalletservice", "junk", "Samsung Blockchain Keystore"),
        new("com.sec.android.easyMover.Agent", "junk", "Agente do Smart Switch"),
        new("com.facebook.system", "junk", "Instalador do Facebook"),
        new("com.facebook.appmanager", "junk", "Gerenciador do Facebook em segundo plano"),
        new("com.netflix.partner.activation", "junk", "Ativação de parceiro da Netflix"),
        new("com.amazon.appmanager", "junk", "Atualizador de apps da Amazon"),
        // ---- perguntar ao dono
        new("com.samsung.android.game.gamehome", "ask", "Game Launcher"),
        new("com.samsung.android.game.gametools", "ask", "Game Booster"),
        new("com.samsung.android.bixby.agent", "ask", "Bixby Voz"),
        new("com.samsung.android.bixby.wakeup", "ask", "Bixby: \"Oi, Bixby\""),
        new("com.samsung.android.bixbyvision.framework", "ask", "Bixby Vision"),
        new("com.samsung.android.dynamiclock", "ask", "Tela de bloqueio dinâmica (papéis de parede que mudam)"),
        new("com.samsung.android.voc", "ask", "Samsung Members"),
        new("com.sec.android.app.samsungapps", "ask", "Galaxy Store (atualiza apps da Samsung)"),
        new("com.microsoft.skydrive", "ask", "OneDrive"),
    ];

    internal static bool Known(string pkg) => List.Any(i => i.Package == pkg);

    /// <summary>Package names from <c>pm list packages</c> output ("package:com.x.y").</summary>
    internal static HashSet<string> ParsePackages(string output) =>
        output.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("package:", StringComparison.Ordinal))
            .Select(l => l["package:".Length..].Trim()).Where(p => p.Length > 0).ToHashSet(StringComparer.Ordinal);

    private static string StorePath => Path.Combine(AppPaths.ConfigDir, "phone-optimizer.json");
    private static readonly object s_lock = new();

    /// <summary>serial (ro.serialno) -> packages the Nuvra turned off on that phone.</summary>
    internal static Dictionary<string, List<string>> LoadStore()
    {
        lock (s_lock)
        {
            try
            {
                if (File.Exists(StorePath))
                    return JsonSerializer.Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(StorePath)) ?? [];
            }
            catch { }
            return [];
        }
    }

    private static void SaveStore(Dictionary<string, List<string>> store)
    {
        lock (s_lock)
        {
            try { AppPaths.WriteAllTextPrivate(StorePath, JsonSerializer.Serialize(store)); } catch { }
        }
    }

    internal sealed record Phone(string? Adb, string? Transport, string? Serial, string? Model, string? Error);

    /// <summary>The phone the panel runs on: the configured one, else the first connected (USB or Wi-Fi ADB).</summary>
    internal static async Task<Phone> FindPhoneAsync(ConfigStore cfg, AdbReverse adbReverse, CancellationToken ct)
    {
        var adb = AdbReverse.FindAdb(cfg.Get().AdbPath);
        if (adb is null) return new(null, null, null, null, "no-adb");
        var transport = adbReverse.DeviceList.FirstOrDefault();
        if (transport is null) return new(adb, null, null, null, "no-phone");
        var serial = (await AdbReverse.Adb(adb, ["-s", transport, "shell", "getprop", "ro.serialno"], ct, anyExit: true)).Trim();
        var model = (await AdbReverse.Adb(adb, ["-s", transport, "shell", "getprop", "ro.product.model"], ct, anyExit: true)).Trim();
        if (serial.Length == 0 || serial.Contains(' ')) serial = transport;
        return new(adb, transport, serial, model.Length > 0 && !model.Contains("error", StringComparison.OrdinalIgnoreCase) ? model : null, null);
    }

    /// <summary>The list's apps that exist on the phone, with their state and whether the Nuvra turned them off.</summary>
    internal static async Task<object> ScanAsync(ConfigStore cfg, AdbReverse adbReverse, CancellationToken ct)
    {
        var p = await FindPhoneAsync(cfg, adbReverse, ct);
        if (p.Error is not null) return new { status = p.Error };
        var enabled = ParsePackages(await AdbReverse.Adb(p.Adb!, ["-s", p.Transport!, "shell", "pm", "list", "packages", "-e"], ct, anyExit: true, timeoutSec: 15));
        var disabled = ParsePackages(await AdbReverse.Adb(p.Adb!, ["-s", p.Transport!, "shell", "pm", "list", "packages", "-d"], ct, anyExit: true, timeoutSec: 15));
        var mine = LoadStore().GetValueOrDefault(p.Serial!) ?? [];
        var items = List.Where(i => enabled.Contains(i.Package) || disabled.Contains(i.Package)).Select(i => new
        {
            package = i.Package, group = i.Group, label = i.Label,
            off = disabled.Contains(i.Package),
            byNuvra = mine.Contains(i.Package),
        }).ToList();
        return new { status = "ok", serial = p.Serial, model = p.Model, items, undoCount = mine.Count };
    }

    /// <summary>Turns off the chosen packages (only ones on the list) and writes them down for "Desfazer tudo".</summary>
    internal static async Task<object> DisableAsync(ConfigStore cfg, AdbReverse adbReverse, IEnumerable<string> packages, CancellationToken ct)
    {
        var p = await FindPhoneAsync(cfg, adbReverse, ct);
        if (p.Error is not null) return new { status = p.Error };
        var done = new List<string>();
        var failed = new List<string>();
        foreach (var pkg in packages.Distinct().Where(Known))
        {
            var r = await AdbReverse.AdbResult(p.Adb!, $"-s {p.Transport} shell pm disable-user --user 0 {pkg}", ct, timeoutSec: 15);
            var text = r.Output + r.Error;
            if (text.Contains("new state: disabled", StringComparison.OrdinalIgnoreCase)) done.Add(pkg); else failed.Add(pkg);
        }
        if (done.Count > 0)
        {
            var store = LoadStore();
            var list = store.GetValueOrDefault(p.Serial!) ?? [];
            foreach (var pkg in done) if (!list.Contains(pkg)) list.Add(pkg);
            store[p.Serial!] = list;
            SaveStore(store);
        }
        return new { status = "ok", done, failed };
    }

    /// <summary>Turns back on every app the Nuvra turned off on this phone (or only <paramref name="only"/>).</summary>
    internal static async Task<object> UndoAsync(ConfigStore cfg, AdbReverse adbReverse, IEnumerable<string>? only, CancellationToken ct)
    {
        var p = await FindPhoneAsync(cfg, adbReverse, ct);
        if (p.Error is not null) return new { status = p.Error };
        var store = LoadStore();
        var list = store.GetValueOrDefault(p.Serial!) ?? [];
        var want = only?.ToHashSet(StringComparer.Ordinal);
        var done = new List<string>();
        var failed = new List<string>();
        foreach (var pkg in list.Where(x => want is null || want.Contains(x)).ToList())
        {
            if (!Known(pkg)) { list.Remove(pkg); continue; }
            var r = await AdbReverse.AdbResult(p.Adb!, $"-s {p.Transport} shell pm enable --user 0 {pkg}", ct, timeoutSec: 15);
            var text = r.Output + r.Error;
            if (text.Contains("new state: enabled", StringComparison.OrdinalIgnoreCase)) { done.Add(pkg); list.Remove(pkg); }
            else failed.Add(pkg);
        }
        if (list.Count == 0) store.Remove(p.Serial!); else store[p.Serial!] = list;
        SaveStore(store);
        return new { status = "ok", done, failed };
    }
}

public sealed record PhoneOptimizeRequest(string[]? Packages);
