using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class WifiPairingTests
{
    [Fact]
    public void FindsThePairingServiceOnly()
    {
        var output = "List of discovered mdns services\n"
            + "adb-R58N123ABC-AbCdEf\t_adb-tls-connect._tcp\t192.168.0.20:41235\n"
            + "adb-R58N123ABC-AbCdEf\t_adb-tls-pairing._tcp\t192.168.0.20:37123\n";
        var found = WifiPairing.ParsePairingServices(output);
        Assert.Single(found);
        Assert.Equal(("192.168.0.20", 37123), (found[0].Ip, found[0].Port));
    }

    [Fact]
    public void IgnoresPublicAndLoopbackAddresses()
    {
        var output = "x\t_adb-tls-pairing._tcp\t8.8.8.8:37123\ny\t_adb-tls-pairing._tcp\t127.0.0.1:37123\n";
        Assert.Empty(WifiPairing.ParsePairingServices(output));
    }

    [Theory]
    [InlineData("123456", true)]
    [InlineData("12345", false)]
    [InlineData("12a456", false)]
    [InlineData("1234567", false)]
    [InlineData("123456; rm", false)]
    public void CodeIsSixDigits(string code, bool ok) => Assert.Equal(ok, WifiPairing.IsCode(code));

    [Fact]
    public void ReadsTheGuidAfterPairing()
    {
        var guid = WifiPairing.PairedGuid("Successfully paired to 192.168.0.20:37123 [guid=adb-R58N123ABC-AbCdEf]", out var paired);
        Assert.True(paired);
        Assert.Equal("adb-R58N123ABC-AbCdEf", guid);
        WifiPairing.PairedGuid("Failed: Wrong password or connection was dropped.", out paired);
        Assert.False(paired);
    }

    [Theory]
    [InlineData("192.168.0.20:37123", true)]
    [InlineData("10.0.0.5:5555", true)]
    [InlineData("example.com:5555", false)]
    [InlineData("192.168.0.20", false)]
    [InlineData("192.168.0.20:70000", false)]
    public void TargetMustBeAPrivateAddressWithPort(string t, bool ok) => Assert.Equal(ok, WifiPairing.TryTarget(t, out _, out _));
}
