using System.Diagnostics;

namespace PhoneBox.Agent;

/// <summary>
/// Clean cross-platform uninstaller invoked via <c>NuvraDockAgent --uninstall [--purge]</c>.
/// Stops running instances, removes autostart entries (Startup shortcut / LaunchAgent / systemd user unit),
/// and removes installed binaries. Pass <c>--purge</c> to also delete <see cref="AppPaths.ConfigDir"/>.
/// </summary>
internal static class Uninstall
{
    public static void Run(bool purge)
    {
        Console.WriteLine("Desinstalando Nuvra Dock...");

        RemoveAutostart();
        StopOtherInstances();

        TryDeleteDirectory(Path.Combine(AppPaths.LocalDir, "platform-tools"));
        TryDeleteDirectory(AppPaths.InstallDir);

        if (purge)
        {
            TryDeleteDirectory(AppPaths.ConfigDir);
            if (!string.Equals(AppPaths.LocalDir, AppPaths.ConfigDir, StringComparison.OrdinalIgnoreCase))
                TryDeleteDirectory(AppPaths.LocalDir);
            Console.WriteLine("Configuracoes e dados locais removidos (--purge).");
        }
        else
        {
            Console.WriteLine($"Configuracoes preservadas em: {AppPaths.ConfigDir} (use --purge para remover tambem).");
        }

        Console.WriteLine("Nuvra Dock desinstalado.");
    }

    private static void RemoveAutostart()
    {
        if (OperatingSystem.IsWindows())
        {
            AppShortcuts.Remove();
            var startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            foreach (var name in new[] { "NuvraDock.lnk", "PhoneDesk.lnk" })
            {
                var p = Path.Combine(startup, name);
                if (File.Exists(p))
                {
                    try { File.Delete(p); Console.WriteLine($"Atalho de inicializacao removido: {p}"); }
                    catch (Exception ex) { Console.WriteLine($"Aviso ao remover {p}: {ex.Message}"); }
                }
            }
        }
        else if (OperatingSystem.IsMacOS())
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var plist = Path.Combine(home, "Library", "LaunchAgents", "com.nuvradock.agent.plist");
            if (File.Exists(plist))
            {
                RunQuiet("/bin/launchctl", ["unload", plist]);
                try { File.Delete(plist); Console.WriteLine($"LaunchAgent removido: {plist}"); }
                catch (Exception ex) { Console.WriteLine($"Aviso ao remover {plist}: {ex.Message}"); }
            }
        }
        else if (OperatingSystem.IsLinux())
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var unit = Path.Combine(home, ".config", "systemd", "user", "nuvradock.service");
            RunQuiet("systemctl", ["--user", "disable", "--now", "nuvradock.service"]);
            if (File.Exists(unit))
            {
                try { File.Delete(unit); Console.WriteLine($"Unidade systemd removida: {unit}"); }
                catch (Exception ex) { Console.WriteLine($"Aviso ao remover {unit}: {ex.Message}"); }
            }
            RunQuiet("systemctl", ["--user", "daemon-reload"]);
        }
    }

    private static void StopOtherInstances()
    {
        var selfPid = Environment.ProcessId;
        foreach (var procName in new[] { "NuvraDockAgent", "PhoneDeskAgent" })
        {
            try
            {
                foreach (var p in Process.GetProcessesByName(procName))
                {
                    if (p.Id == selfPid) continue;
                    try { p.Kill(entireProcessTree: true); p.WaitForExit(3000); } catch { }
                    finally { p.Dispose(); }
                }
            }
            catch { }
        }
    }

    internal static bool IsAllowedUninstallDirectory(string? path, string localDir, string configDir, string installDir)
    {
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(localDir) || string.IsNullOrWhiteSpace(configDir) || string.IsNullOrWhiteSpace(installDir))
            return false;
        var norm = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var root = Path.GetPathRoot(norm)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.IsNullOrEmpty(norm) || string.Equals(norm, root, StringComparison.OrdinalIgnoreCase) || string.Equals(norm, home, StringComparison.OrdinalIgnoreCase))
            return false;
        var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var allowed = new[]
        {
            Path.GetFullPath(installDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Path.GetFullPath(Path.Combine(localDir, "platform-tools")).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Path.GetFullPath(localDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Path.GetFullPath(configDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
        };
        if (!allowed.Any(a => string.Equals(a, norm, cmp))) return false;
        var leaf = Path.GetFileName(norm);
        return leaf is AppPaths.AppName or "app" or "platform-tools";
    }

    private static void TryDeleteDirectory(string path)
    {
        if (!IsAllowedUninstallDirectory(path, AppPaths.LocalDir, AppPaths.ConfigDir, AppPaths.InstallDir))
        {
            Console.WriteLine($"Caminho fora das pastas oficiais recusado por seguranca: {path}");
            return;
        }
        if (!Directory.Exists(path)) return;
        try
        {
            Directory.Delete(path, recursive: true);
            Console.WriteLine($"Pasta removida: {path}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Aviso: remova manualmente {path} se o executavel atual estiver em uso ({ex.Message}).");
        }
    }

    private static void RunQuiet(string file, string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi);
            p?.WaitForExit(5000);
        }
        catch { }
    }
}
