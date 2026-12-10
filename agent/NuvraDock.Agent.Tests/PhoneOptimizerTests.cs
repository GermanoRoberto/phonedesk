using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class PhoneOptimizerTests
{
    [Fact]
    public void ReadsPackageList()
    {
        var p = PhoneOptimizer.ParsePackages("package:com.samsung.android.app.tips\r\npackage:com.android.settings\nWARNING: x\n");
        Assert.Equal(2, p.Count);
        Assert.Contains("com.samsung.android.app.tips", p);
    }

    [Theory]
    [InlineData("com.android.settings")]
    [InlineData("com.android.phone")]
    [InlineData("com.google.android.webview")]
    [InlineData("com.android.vending")]
    [InlineData("com.nuvradock.app")]
    [InlineData("com.sec.android.app.launcher")]
    [InlineData("com.samsung.android.honeyboard")]
    [InlineData("com.samsung.android.app.tips; reboot")]
    public void NeverTouchesSystemOrPanelApps(string pkg) => Assert.False(PhoneOptimizer.Known(pkg));

    [Fact]
    public void ListHasNoDuplicatesAndValidNames()
    {
        Assert.Equal(PhoneOptimizer.List.Length, PhoneOptimizer.List.Select(i => i.Package).Distinct().Count());
        Assert.All(PhoneOptimizer.List, i => Assert.Matches(@"\A[a-zA-Z][a-zA-Z0-9_]*(\.[a-zA-Z0-9_]+)+\z", i.Package));
        Assert.All(PhoneOptimizer.List, i => Assert.Contains(i.Group, new[] { "ads", "junk", "ask" }));
    }
}
