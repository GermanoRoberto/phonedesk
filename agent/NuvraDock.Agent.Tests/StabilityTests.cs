using Microsoft.Extensions.Logging;
using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class StabilityTests
{
    [Theory]
    [InlineData(0, "12345", "", true)]
    [InlineData(0, "12345 6789\n", "", true)]
    [InlineData(1, "", "", false)]
    [InlineData(127, "", "/system/bin/sh: pidof: not found", null)]
    [InlineData(1, "", "error: device offline", null)]
    [InlineData(0, "", "", null)]
    public void ReadsWhetherTheAppRuns(int exit, string output, string error, bool? expected) =>
        Assert.Equal(expected, AdbReverse.AppRunning(new ToolProcess.Result(exit, output, error)));

    [Fact]
    public void LogRotatesWhileRunningAndKeepsThePreviousOne()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var path = Path.Combine(dir, "agent.log");
            using (var provider = new FileLoggerProvider(path, maxBytes: 1000))
            {
                var log = provider.CreateLogger("Test");
                for (var i = 0; i < 100; i++) log.LogInformation("line {N} with some padding to fill the file", i);
            }
            Assert.True(new FileInfo(path).Length <= 1200);
            var previous = FileLoggerProvider.PreviousPath(path);
            Assert.True(File.Exists(previous));
            Assert.Contains("line 99", File.ReadAllText(path));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void ErrorsKeepTheStackTrace()
    {
        Exception ex;
        try { throw new InvalidOperationException("boom"); } catch (Exception e) { ex = e; }
        Assert.Contains("StabilityTests", FileLoggerProvider.Format(LogLevel.Error, "Host", "failed", ex));
        Assert.DoesNotContain("StabilityTests", FileLoggerProvider.Format(LogLevel.Warning, "Host", "failed", ex));
    }

    [Fact]
    public void CrashLogAppendsNextToAnOpenLog()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var path = Path.Combine(dir, "agent.log");
            using (var provider = new FileLoggerProvider(path))
            {
                provider.CreateLogger("Test").LogInformation("before");
                CrashLog.Write("unhandled exception", new InvalidOperationException("boom"), path);
            }
            Assert.Contains("boom", File.ReadAllText(path));
        }
        finally { Directory.Delete(dir, true); }
    }
}
