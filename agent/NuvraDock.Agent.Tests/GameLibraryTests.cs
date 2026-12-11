using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class GameLibraryTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "nuvra-games-" + Guid.NewGuid().ToString("N"));

    public GameLibraryTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private ConfigStore Config(string display)
    {
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, "{\"display\":" + display + "}");
        return new ConfigStore(path);
    }

    private (GameLibrary Lib, List<ProcessStartInfo> Started) Library(ConfigStore cfg, params GameLibrary.Entry[] others)
    {
        var started = new List<ProcessStartInfo>();
        var steam = new SteamLibrary(cfg, NullLogger<SteamLibrary>.Instance) { FindRoot = () => null };
        var lib = new GameLibrary(cfg, steam, NullLogger<GameLibrary>.Instance)
        {
            ReadOthers = () => others,
            StartProcess = started.Add,
            CoverDir = Path.Combine(_dir, "covers"),
        };
        return (lib, started);
    }

    private static GameLibrary.Entry Ubi(string id, string name) =>
        new("ubisoft", id, name, new GameLibrary.Launcher($"uplay://launch/{id}/0", null, [], null), null);

    [Fact]
    public void NothingIsReadWithoutTheGamesScreen()
    {
        var (lib, _) = Library(Config("{\"deckScreen\":\"deck\",\"gamesCoverSearch\":false}"), Ubi("635", "Far Cry 5"));
        var v = lib.View();
        Assert.False(v.Enabled);
        Assert.Empty(v.Games);
    }

    [Fact]
    public void ListsOtherLaunchersByName()
    {
        var (lib, _) = Library(Config("{\"deckScreen\":\"games\",\"gamesCoverSearch\":false}"), Ubi("635", "Far Cry 5"), Ubi("1", "Anno 1800"));
        var v = lib.View();
        Assert.True(v.Enabled);
        Assert.Equal(["Anno 1800", "Far Cry 5"], v.Games.Select(g => g.Name));
        Assert.Equal("ubisoft:1", v.Games[0].Id);
    }

    [Fact]
    public void StartingIsOffByDefault()
    {
        var (lib, started) = Library(Config("{\"deckScreen\":\"games\",\"gamesCoverSearch\":false}"), Ubi("635", "Far Cry 5"));
        Assert.Equal("off", lib.Launch(null, "ubisoft:635")?.Code);
        Assert.Empty(started);
    }

    [Fact]
    public void StartsOnlyAGameFromTheList()
    {
        var (lib, started) = Library(Config("{\"deckScreen\":\"games\",\"gamesLaunch\":true,\"gamesCoverSearch\":false}"), Ubi("635", "Far Cry 5"));
        Assert.Null(lib.Launch(null, "ubisoft:635"));
        Assert.Equal("uplay://launch/635/0", Assert.Single(started).FileName);
        Assert.Equal("notinstalled", lib.Launch(null, "ubisoft:999")?.Code);
        Assert.Equal("notinstalled", lib.Launch(null, "gog:635")?.Code);
        Assert.Single(started);
    }

    [Fact]
    public void PublisherIdMatchesWindows() =>
        Assert.Equal("8wekyb3d8bbwe", GameLibrary.PublisherId("CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US"));

    [Fact]
    public void StoreSearchNeedsTheExactName()
    {
        const string json = "{\"total\":2,\"items\":[{\"type\":\"app\",\"name\":\"Far Cry® 5 Gold Edition\",\"id\":1},{\"type\":\"app\",\"name\":\"Far Cry® 5\",\"id\":552520}]}";
        Assert.Equal(552520, GameLibrary.MatchStoreSearch(json, "Far Cry 5"));
        Assert.Null(GameLibrary.MatchStoreSearch(json, "Far Cry 6"));
        Assert.Equal("assassins creed valhalla", GameLibrary.Normalize("Assassin's Creed® Valhalla"));
        Assert.Equal(GameLibrary.Normalize("Pokémon: Edição"), GameLibrary.Normalize("pokemon edicao"));
    }

    [Fact]
    public void ReadsRiotAndBattleNetFromUninstall()
    {
        var riotDir = Path.Combine(_dir, "Riot Client");
        Directory.CreateDirectory(riotDir);
        var riotExe = Path.Combine(riotDir, "RiotClientServices.exe");
        File.WriteAllText(riotExe, "");
        var apps = new[]
        {
            new GameLibrary.Installed("Riot Game valorant.live", "VALORANT", $"\"{riotExe}\" --uninstall-product=valorant --uninstall-patchline=live", null, null),
            new GameLibrary.Installed("Overwatch", "Overwatch", "\"C:\\ProgramData\\Battle.net\\Agent\\Blizzard Uninstaller.exe\" --lang=enUS --uid=prometheus --displayname=\"Overwatch\"", null, null),
            new GameLibrary.Installed("Riot Game bad", "Bad", $"\"{riotExe}\" --uninstall-product=\"a&b\" --uninstall-patchline=live", null, null),
            new GameLibrary.Installed("Steam App 620", "Portal 2", "\"C:\\Steam\\steam.exe\" steam://uninstall/620", null, null),
        };
        var found = GameLibrary.FromUninstall(apps).ToList();
        Assert.Equal(2, found.Count);
        var riot = found[0];
        Assert.Equal(("riot", "valorant.live", "VALORANT"), (riot.Source, riot.Key, riot.Name));
        Assert.Equal(riotExe, riot.Launch!.Exe);
        Assert.Equal(["--launch-product=valorant", "--launch-patchline=live"], riot.Launch.Args);
        Assert.Equal("battlenet://Pro", found[1].Launch!.Url);
    }

    [Fact]
    public void EpicStartsThroughTheLauncher()
    {
        var folder = Path.Combine(_dir, "Epic", "Game").Replace('/', '\\');
        const string json = "{\"DisplayName\":\"Alan Wake 2\",\"AppName\":\"Dodo\",\"CatalogNamespace\":\"dc9d2e595d0e4650b35d659f90d41059\",\"CatalogItemId\":\"4d5e1b9a\",\"InstallLocation\":\"D:/Games/AlanWake2\",\"AppCategories\":[\"public\",\"games\"]}";
        var e = GameLibrary.ParseEpic(json);
        Assert.NotNull(e);
        Assert.Equal("com.epicgames.launcher://apps/dc9d2e595d0e4650b35d659f90d41059%3A4d5e1b9a%3ADodo?action=launch&silent=true", e!.Launch!.Url);
        Assert.Null(GameLibrary.ParseEpic(json.Replace("\"Dodo\"", "\"Do do&x\"")));
    }

    [Fact]
    public void XboxStartsAsTheInstalledApp()
    {
        const string xml = "<Game configVersion=\"1\"><Identity Name=\"Microsoft.Forza5\" Publisher=\"CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US\" Version=\"1.0.0.0\"/><ExecutableList><Executable Name=\"ForzaHorizon5.exe\" Id=\"Game\"/></ExecutableList><ShellVisuals DefaultDisplayName=\"Forza Horizon 5\"/></Game>";
        var e = GameLibrary.ParseXbox(xml, "Forza Horizon 5", _dir);
        Assert.NotNull(e);
        Assert.Equal("Forza Horizon 5", e!.Name);
        Assert.Equal(["shell:AppsFolder\\Microsoft.Forza5_8wekyb3d8bbwe!Game"], e.Launch!.Args);
    }

    [Fact]
    public void GamesScreenIsReachableOverWifi()
    {
        Assert.True(Lan.AllowedOverLan(new PathString("/api/games/library")));
        Assert.True(Lan.AllowedOverLan(new PathString("/api/games/cover")));
        Assert.True(Lan.AllowedOverLan(new PathString("/api/games/launch")));
        Assert.False(Lan.AllowedOverLan(new PathString("/api/steam/games")));
        Assert.False(Lan.AllowedOverLan(new PathString("/api/steam")));
    }
}
