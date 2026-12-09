using System.Text.Json;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class WeatherConditionTests
{
    // Juiz de Fora, 2026-12-09 15:51 (18:51 UTC): sun through clouds. Open-Meteo said overcast with 0 mm;
    // MET.NO only forecast 0.4 mm of showers for the hour. The panel showed "Pancadas de chuva".
    [Fact]
    public void ShowerForecastWithoutRainNow_IsNotRain()
    {
        var code = WeatherService.CurrentConditionCode(omCode: 3, omPrecipNow: 0.0, omCloud: 93, metNoCode: 81, metNoPrecip1h: 0.4, metNoCloud: 25.8);
        Assert.False(WeatherService.IsPrecipCode(code));
        Assert.Equal(1, code);
    }

    [Fact]
    public void OpenMeteoRainCodeWithZeroPrecip_IsNotRain()
    {
        var code = WeatherService.CurrentConditionCode(80, 0.0, 85, null, 0, null);
        Assert.Equal(3, code);
    }

    [Fact]
    public void RainFallingNow_IsRain()
    {
        Assert.Equal(63, WeatherService.CurrentConditionCode(63, 0.8, 100, 81, 0.4, 90));
        Assert.Equal(81, WeatherService.CurrentConditionCode(3, 0.3, 100, 81, 0.4, 90));
    }

    [Fact]
    public void RealAmountForecastThisHour_IsRain()
    {
        Assert.Equal(65, WeatherService.CurrentConditionCode(3, 0.0, 100, 65, 3.0, 100));
    }

    [Fact]
    public void ThunderSymbolWithoutRain_IsNotStorm()
    {
        Assert.Equal(2, WeatherService.CurrentConditionCode(2, 0.0, 60, 95, 0.2, 60));
    }

    [Fact]
    public void MetNoStep_IsTheCurrentHourNotTheNearest()
    {
        using var doc = JsonDocument.Parse("""
            [{"time":"2026-12-09T18:00:00Z","n":0},{"time":"2026-12-09T19:00:00Z","n":1},{"time":"2026-12-09T20:00:00Z","n":2}]
            """);
        var now = new DateTimeOffset(2026, 12, 9, 18, 51, 0, TimeSpan.Zero);
        Assert.Equal(0, WeatherService.PickMetNoCurrentStep(doc.RootElement, now).GetProperty("n").GetInt32());
        // a few minutes before the hour the coming step is already the right one
        Assert.Equal(1, WeatherService.PickMetNoCurrentStep(doc.RootElement, now.AddMinutes(6)).GetProperty("n").GetInt32());
    }
}
