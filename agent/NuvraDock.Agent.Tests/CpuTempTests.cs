using System.Text.Json;
using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class CpuTempTests
{
    [Theory]
    [InlineData(true, false, 54.0, true, "ok")]
    [InlineData(true, false, null, true, "no-sensor")]
    [InlineData(false, true, null, true, "password")]
    [InlineData(false, false, null, true, "no-server")]
    [InlineData(false, false, null, false, "not-running")]
    public void SaysWhatIsMissing(bool answered, bool password, double? temp, bool running, string expected) =>
        Assert.Equal(new CpuTempStatus(expected, temp), SystemMonitor.CpuTempState(answered, password, temp, running));

    [Theory]
    [InlineData("""{"Text":"PC","Children":[{"Text":"Intel Core","HardwareId":"/intelcpu/0","Children":[{"Text":"CPU Package","Type":"Temperature","Value":"54,0 °C"}]}]}""", 54.0)]
    [InlineData("""{"Text":"PC","Children":[{"Text":"Intel Core","HardwareId":"/intelcpu/0","Children":[{"Text":"CPU Total","Type":"Load","Value":"12,0 %"}]}]}""", null)]
    public void ReadsTheProcessorTemperature(string json, double? expected)
    {
        using var doc = JsonDocument.Parse(json);
        Assert.Equal(expected, SystemMonitor.FindCpuTemp(doc.RootElement));
    }
}
