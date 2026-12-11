namespace PhoneBox.Agent;

/// <summary>
/// Writes logs to %LOCALAPPDATA%\NuvraDock\agent.log (the agent has no console window). Past <see cref="MaxBytes"/> the
/// file moves to agent.1.log and a new one starts, at startup and while running: an agent that runs for days keeps a
/// bounded log, and what came before a crash survives the restart that follows it.
/// </summary>
public sealed class FileLoggerProvider : ILoggerProvider
{
    public static readonly string LogPath = AppPaths.LogPath;
    internal const long MaxBytes = 2 * 1024 * 1024;

    private readonly string _path;
    private readonly long _maxBytes;
    private StreamWriter? _writer;
    private readonly Lock _lock = new();
    private bool _disposed;

    public FileLoggerProvider() : this(LogPath) { }

    internal FileLoggerProvider(string logPath, long maxBytes = MaxBytes)
    {
        _path = logPath;
        _maxBytes = maxBytes;
        Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
        var fi = new FileInfo(logPath);
        if (fi.Exists && fi.Length > maxBytes) Rotate(logPath);
        _writer = Open(logPath);
    }

    /// <summary>The previous log, kept beside agent.log.</summary>
    internal static string PreviousPath(string logPath) =>
        Path.Combine(Path.GetDirectoryName(logPath)!, Path.GetFileNameWithoutExtension(logPath) + ".1" + Path.GetExtension(logPath));

    private static StreamWriter Open(string path) =>
        new(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { AutoFlush = true };

    private static void Rotate(string path)
    {
        try { File.Move(path, PreviousPath(path), overwrite: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // open elsewhere without delete sharing: start the same file over rather than let it grow
            try { using var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete); fs.SetLength(0); }
            catch (Exception ex2) when (ex2 is IOException or UnauthorizedAccessException) { }
        }
    }

    public ILogger CreateLogger(string category) => new FileLogger(this, category);

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            _writer?.Dispose();
        }
    }

    internal void Write(string line)
    {
        lock (_lock)
        {
            if (_disposed) return;
            try
            {
                if (_writer is null || _writer.BaseStream.Length > _maxBytes)
                {
                    _writer?.Dispose();
                    _writer = null;
                    Rotate(_path);
                    _writer = Open(_path);
                }
                _writer.WriteLine(line);
            }
            // a full disk or a log that cannot be reopened must never take the agent down: the line is lost, the next one tries again
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ObjectDisposedException) { }
        }
    }

    internal static string Format(LogLevel level, string category, string message, Exception? ex)
    {
        var cat = category[(category.LastIndexOf('.') + 1)..];
        var detail = ex is null ? "" : level >= LogLevel.Error ? " | " + ex : " | " + ex.Message; // errors keep where they happened
        return $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {level.ToString()[..4].ToLowerInvariant()} {cat}: {message}{detail}";
    }

    private sealed class FileLogger(FileLoggerProvider owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel level) =>
            level >= (category.StartsWith("Microsoft", StringComparison.Ordinal) ? LogLevel.Warning : LogLevel.Information);

        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? ex, Func<TState, Exception?, string> fmt)
        {
            if (!IsEnabled(level)) return;
            owner.Write(Format(level, category, fmt(state, ex), ex));
        }
    }
}

/// <summary>
/// Last words of a process that is about to die (an exception nobody caught): written straight to agent.log, without
/// the logging pipeline, which may be what failed.
/// </summary>
public static class CrashLog
{
    public static void Write(string what, object? exception, string? logPath = null)
    {
        try
        {
            var path = logPath ?? AppPaths.LogPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            using var w = new StreamWriter(fs);
            w.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} crit Crash: {what} | {exception}");
        }
        catch { } // nothing left to report it to
    }
}
