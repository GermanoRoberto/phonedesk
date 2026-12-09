using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class IntegrationKeysTests
{
    private static ObsSnapshot Obs(bool rec = false, bool stream = false, bool? micMuted = false, string? scene = "Jogo") =>
        new(true, null, stream, 0, rec, false, 0, scene, ["Jogo", "Pausa"], micMuted, "Mic");

    [Fact]
    public void ObsKeysFollowObs()
    {
        Assert.True(Shortcuts.ObsKeyOn("record", Obs(rec: true)));
        Assert.False(Shortcuts.ObsKeyOn("stream", Obs()));
        Assert.True(Shortcuts.ObsKeyOn("mic", Obs(micMuted: false)));
        Assert.False(Shortcuts.ObsKeyOn("mic", Obs(micMuted: true)));
        Assert.True(Shortcuts.ObsKeyOn("scene:Jogo", Obs()));
        Assert.False(Shortcuts.ObsKeyOn("scene:Pausa", Obs()));
    }

    [Fact]
    public void ObsKeysAreDarkWithoutObs()
    {
        Assert.Null(Shortcuts.ObsKeyOn("record", null));
        Assert.Null(Shortcuts.ObsKeyOn("record", Obs() with { Connected = false }));
    }

    [Theory]
    [InlineData(null, 4455)]
    [InlineData("ws://127.0.0.1:4455", 4455)]
    [InlineData("ws://localhost:4460", 4460)]
    [InlineData("ws://192.168.0.9:4455", null)]
    public void ObsPortOnlyWhenLocal(string? url, int? port) => Assert.Equal(port, Integrations.LocalPort(url));
}
