using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace PhoneBox.Agent;

/// <summary>
/// The Studio key: the local settings port (127.0.0.1:8765) is reachable by every account on this computer, and a client
/// that is not a browser sends no Origin or Sec-Fetch-* headers, so those checks alone let another account change the
/// settings or run commands as this user. The Studio therefore needs a secret that only this user can read: a random key
/// in <c>studio.key</c> next to config.json (0600 on macOS/Linux, the profile ACL on Windows), carried by the browser in
/// an HttpOnly cookie. The tray, the menu bar and a second launch open the Studio through a one-time code, so the key
/// itself never appears in a URL or a command line.
/// </summary>
public static class StudioAuth
{
    public const string CookieName = "nd_studio";
    public const string HeaderName = "X-NuvraDock-Studio";
    public const string LoginPath = "/studio/login";
    public const string LaunchPath = "/studio/launch";
    private const string KeyFileName = "studio.key";
    private static readonly TimeSpan LaunchCodeLifetime = TimeSpan.FromMinutes(2);
    private static readonly ConcurrentDictionary<string, long> LaunchCodes = new(StringComparer.Ordinal);
    private static byte[] _key = [];

    public static string KeyPath { get; private set; } = "";

    /// <summary>Loads the key from <c>studio.key</c>, or makes a new one. Call once at startup.</summary>
    public static void Init(string configDir)
    {
        KeyPath = Path.Combine(configDir, KeyFileName);
        var existing = ReadKeyFile(configDir);
        if (existing is null)
        {
            existing = Base64Url(RandomNumberGenerator.GetBytes(32));
            AppPaths.WriteAllTextPrivate(KeyPath, existing);
        }
        else AppPaths.RestrictToOwner(KeyPath);
        _key = Encoding.ASCII.GetBytes(existing);
    }

    /// <summary>The key in <c>studio.key</c>, or null when it is missing or malformed (a second launch reads it too).</summary>
    public static string? ReadKeyFile(string configDir)
    {
        try
        {
            var text = File.ReadAllText(Path.Combine(configDir, KeyFileName)).Trim();
            return text.Length is >= 32 and <= 128 && text.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') ? text : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    public static bool MatchesKey(string? given) =>
        _key.Length > 0 && !string.IsNullOrEmpty(given)
        && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(given), _key);

    /// <summary>The Studio cookie or header carries the key.</summary>
    public static bool IsAuthenticated(HttpRequest request) =>
        MatchesKey(request.Cookies[CookieName]) || MatchesKey(request.Headers[HeaderName].ToString());

    /// <summary>
    /// Paths the Studio check does not cover: signing in, and the coding-agent hooks. The hooks are small curl commands
    /// that the agent writes into Claude Code / Codex / Cursor settings; they only post a permission prompt and wait for the
    /// answer, and they are still subject to the same-user check (<see cref="LoopbackPeer"/>).
    /// </summary>
    public static bool IsExempt(HttpRequest request)
    {
        var path = request.Path;
        if (path == LoginPath || path == "/favicon.ico") return true;
        if (HttpMethods.IsPost(request.Method)
            && (path == ClaudeHook.Endpoint || path == CodexHook.Endpoint || path == CursorHook.Endpoint)) return true;
        return false;
    }

    /// <summary>A one-time address that signs the browser in and shows the Studio (valid for two minutes, single use).</summary>
    public static string LaunchUrl(int port)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        foreach (var (code, expires) in LaunchCodes)
            if (expires < now) LaunchCodes.TryRemove(code, out _);
        var fresh = Base64Url(RandomNumberGenerator.GetBytes(24));
        LaunchCodes[fresh] = now + (long)LaunchCodeLifetime.TotalMilliseconds;
        return $"http://127.0.0.1:{port}{LoginPath}?code={fresh}";
    }

    /// <summary>True once for a valid, unexpired launch code.</summary>
    public static bool ConsumeLaunchCode(string? code)
    {
        if (string.IsNullOrEmpty(code) || code.Length > 64) return false;
        if (!LaunchCodes.TryRemove(code, out var expires)) return false;
        return expires >= DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    }

    public static void SetCookie(HttpResponse response) =>
        response.Cookies.Append(CookieName, Encoding.ASCII.GetString(_key), new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            MaxAge = TimeSpan.FromDays(400),
            IsEssential = true,
        });

    /// <summary>
    /// Opens the Studio of an agent that is already running (a second launch: the Start menu or desktop shortcut, or the
    /// install script right after starting the agent). It asks the running agent, with the key from <c>studio.key</c>,
    /// for a one-time signed-in address and opens it. The running agent may still be starting (the install script launches
    /// it a moment earlier), so a refused connection is tried again for a few seconds. Falls back to the plain address
    /// (sign-in page).
    /// </summary>
    public static void OpenRunningStudio(int port, string configDir)
    {
        // right after a first install the running agent may not have written studio.key yet
        var key = ReadKeyFile(configDir);
        for (var wait = 0; key is null && wait < 10; wait++)
        {
            Thread.Sleep(500);
            key = ReadKeyFile(configDir);
        }
        if (key is not null)
        {
            using var http = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(5) };
            for (var attempt = 0; attempt < 15; attempt++)
            {
                try
                {
                    using var req = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{port}{LaunchPath}");
                    req.Headers.Add(HeaderName, key);
                    using var res = http.Send(req);
                    if (!res.IsSuccessStatusCode) break;
                    using var body = res.Content.ReadAsStream();
                    var url = System.Text.Json.JsonDocument.Parse(body).RootElement.GetProperty("url").GetString();
                    var prefix = $"http://127.0.0.1:{port}{LoginPath}?code=";
                    if (url is not null && url.StartsWith(prefix, StringComparison.Ordinal)) { OpenBrowser(url); return; }
                    break;
                }
                catch (HttpRequestException) { Thread.Sleep(1000); } // not listening yet
                catch { break; }
            }
        }
        OpenBrowser($"http://127.0.0.1:{port}/");
    }

    public static void OpenBrowser(string url)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    /// <summary>The sign-in page: paste the key from studio.key (shown when the Studio is opened without the cookie).</summary>
    public static string LoginPage(bool failed)
    {
        var path = WebUtility.HtmlEncode(KeyPath);
        var error = failed ? "<p class=\"err\">Chave inválida. / Invalid key.</p>" : "";
        return $$"""
            <!DOCTYPE html>
            <html lang="pt-BR"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
            <title>Nuvra Dock Studio</title>
            <style>
              body{font-family:system-ui,sans-serif;background:#0b0b0f;color:#e5e5ea;display:flex;min-height:100vh;align-items:center;justify-content:center;margin:0}
              main{max-width:460px;padding:28px;background:#16161d;border-radius:14px}
              h1{font-size:20px;margin:0 0 12px} p{line-height:1.5;color:#b0b0b8;font-size:14px}
              code{word-break:break-all;color:#e5e5ea} input{width:100%;box-sizing:border-box;padding:10px;border-radius:8px;border:1px solid #333;background:#0b0b0f;color:#e5e5ea;margin:8px 0}
              button{padding:10px 16px;border:0;border-radius:8px;background:#0a84ff;color:#fff;font-size:14px;cursor:pointer} .err{color:#ff6b6b}
            </style></head>
            <body><main>
              <h1>Nuvra Dock Studio</h1>
              <p>Abra o Studio pelo ícone do Nuvra Dock (bandeja ou barra de menus), ou cole a chave do arquivo abaixo.<br>
              Open the Studio from the Nuvra Dock icon (tray or menu bar), or paste the key from this file:</p>
              <p><code>{{path}}</code></p>
              {{error}}
              <form method="post" action="{{LoginPath}}">
                <input type="password" name="key" autocomplete="off" placeholder="Chave do Studio / Studio key" required>
                <button type="submit">Entrar / Sign in</button>
              </form>
            </main></body></html>
            """;
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
