using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class RetiredThemesTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "nuvra-themes-" + Guid.NewGuid().ToString("N"));

    public RetiredThemesTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private DisplayConfig Load(string display)
    {
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, "{\"display\":" + display + "}");
        return new ConfigStore(path).Get().Display;
    }

    [Theory]
    [InlineData("apple-standby")]
    [InlineData("nothing-led")]
    [InlineData("espresso-gold")]
    [InlineData("solar-coral")]
    [InlineData("gaming-hud")]
    [InlineData("nest-hub")]
    [InlineData("ocean-mint")]
    [InlineData("malha-aurora")]
    [InlineData("cyber-violet")]
    [InlineData("matcha-cream")]
    public void ARetiredThemeBecomesCustom(string id)
    {
        var d = Load($"{{\"theme\":\"{id}\"}}");
        Assert.Equal("custom", d.Theme);
        Assert.NotNull(d.CustomTheme);
        Assert.Equal(d.CustomTheme!.Accent, d.Accent);
    }

    [Fact]
    public void KeepsTheColoursTheClockAndTheExtraCss()
    {
        var d = Load("{\"theme\":\"solar-coral\",\"accent\":\"#fb923c\",\"clockStyle\":\"flip\",\"customTheme\":{\"bgStart\":\"#ffffff\",\"customCss\":\"a{}\"}}");
        Assert.Equal("#140c0a", d.CustomTheme!.BgStart);
        Assert.Equal("#fb923c", d.CustomTheme.Accent);
        Assert.Equal("a{}", d.CustomTheme.CustomCss);
        Assert.Equal("flip", d.ClockStyle);
    }

    [Fact]
    public void UsesTheColourfulVersionWhenItWasOn()
    {
        var d = Load("{\"theme\":\"solar-coral\",\"accent\":\"#fb923c\",\"vibrant\":true}");
        Assert.Equal("#170a09", d.CustomTheme!.BgStart);
        Assert.Equal("#f97316", d.CustomTheme.Accent);
    }

    [Fact]
    public void KeepsAnAccentTheUserPicked() =>
        Assert.Equal("#123456", Load("{\"theme\":\"ocean-mint\",\"accent\":\"#123456\"}").CustomTheme!.Accent);

    [Theory]
    [InlineData("monochrome-ink")]
    [InlineData("brutalista-escuro")]
    [InlineData("custom")]
    public void OtherThemesStayAsTheyAre(string id)
    {
        var d = Load($"{{\"theme\":\"{id}\"}}");
        Assert.Equal(id, d.Theme);
        Assert.Null(d.CustomTheme);
    }
}
