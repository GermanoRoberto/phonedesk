namespace PhoneBox.Agent;

/// <summary>
/// Windows: a "Nuvra Dock" shortcut in the Start menu (put back on every start of the installed agent, like any
/// installed program) and one on the Desktop (made once: deleting it is the user's choice and is respected).
/// The installer (install.ps1) makes the same two; this covers agents installed before it did, after an update.
/// Also "Start with Windows" (the Startup-folder shortcut), made once: without it the phone stays disconnected after
/// every restart of the computer. Turning it off in the tray menu afterwards is respected.
/// </summary>
public static class AppShortcuts
{
    public const string Name = "Nuvra Dock.lnk";

    public static string? StartMenuShortcut =>
        OperatingSystem.IsWindows() && Environment.GetFolderPath(Environment.SpecialFolder.Programs) is { Length: > 0 } dir ? Path.Combine(dir, Name) : null;

    public static string? DesktopShortcut =>
        OperatingSystem.IsWindows() && Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) is { Length: > 0 } dir ? Path.Combine(dir, Name) : null;

    private static string DesktopMarker => Path.Combine(AppPaths.LocalDir, "desktop-shortcut.done");
    private static string AutostartMarker => Path.Combine(AppPaths.LocalDir, "autostart.done");

    public static void Ensure(ILogger log)
    {
        if (!OperatingSystem.IsWindows() || Environment.ProcessPath is not { Length: > 0 } exe) return;
        try
        {
            if (StartMenuShortcut is { } start && !File.Exists(start)) Create(start, exe);
            if (DesktopShortcut is { } desk && !File.Exists(DesktopMarker))
            {
                if (!File.Exists(desk)) Create(desk, exe);
                Directory.CreateDirectory(AppPaths.LocalDir);
                File.WriteAllText(DesktopMarker, DateTime.UtcNow.ToString("O"));
            }
            if (!File.Exists(AutostartMarker))
            {
                if (!File.Exists(AppPaths.StartupShortcut))
                {
                    Create(AppPaths.StartupShortcut, exe);
                    log.LogInformation("start with Windows: on (the tray menu turns it off)");
                }
                Directory.CreateDirectory(AppPaths.LocalDir);
                File.WriteAllText(AutostartMarker, DateTime.UtcNow.ToString("O"));
            }
        }
        catch (Exception ex) { log.LogInformation("shortcuts: {Msg}", ex.Message); }
    }

    public static void Remove()
    {
        foreach (var p in new[] { StartMenuShortcut, DesktopShortcut })
        {
            if (p is null || !File.Exists(p)) continue;
            try { File.Delete(p); Console.WriteLine($"Atalho removido: {p}"); }
            catch (Exception ex) { Console.WriteLine($"Aviso ao remover {p}: {ex.Message}"); }
        }
        try { if (File.Exists(DesktopMarker)) File.Delete(DesktopMarker); } catch { }
        try { if (File.Exists(AutostartMarker)) File.Delete(AutostartMarker); } catch { }
    }

    private static void Create(string path, string exe)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("WScript.Shell is not available");
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic lnk = shell.CreateShortcut(path);
        lnk.TargetPath = exe;
        lnk.WorkingDirectory = Path.GetDirectoryName(exe);
        lnk.IconLocation = exe + ",0";
        lnk.Description = "Nuvra Dock";
        lnk.Save();
    }
}
