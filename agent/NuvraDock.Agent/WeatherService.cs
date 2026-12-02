using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PhoneBox.Agent;

/// <summary>Cached Open-Meteo weather forecast proxy and city geocoding service for StandBy &amp; Settings.</summary>
public sealed class WeatherService
{
    private static readonly HttpClient Http = CreateClient();
    private readonly ConcurrentDictionary<string, (DateTimeOffset FetchedAt, string Json)> _cache = new();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("NuvraDockAgent/" + AppPaths.Version);
        return client;
    }

    internal static string CacheKey(double lat, double lon, string model, string unit, string city) =>
        string.Create(CultureInfo.InvariantCulture, $"{lat:F4},{lon:F4},{model},{unit},{city}");

    public async Task<(int StatusCode, string Json)> GetForecastAsync(WeatherConfig cfg, bool force, CancellationToken ct)
    {
        var city = string.IsNullOrWhiteSpace(cfg.City) ? "Juiz de Fora" : cfg.City.Trim();
        var lat = cfg.Lat;
        var lon = cfg.Lon;

        // Auto-geocode exact coordinates if not set or if city was customized
        if (!double.IsFinite(lat) || !double.IsFinite(lon) || (lat == 0 && lon == 0))
        {
            lat = -21.7642;
            lon = -43.3496;
        }

        if (!string.IsNullOrWhiteSpace(city) && !string.Equals(city, "JF", StringComparison.OrdinalIgnoreCase)
            && (!string.Equals(city, "Juiz de Fora", StringComparison.OrdinalIgnoreCase) || lat != -21.7642))
        {
            var geo = await TryGeocodeAsync(city, ct);
            if (geo.HasValue)
            {
                lat = geo.Value.Lat;
                lon = geo.Value.Lon;
            }
        }

        var intervalMin = Math.Clamp(cfg.IntervalMin <= 0 ? 15 : cfg.IntervalMin, 5, 180);
        var model = WeatherModelJsonConverter.Normalize(cfg.Model);
        var unit = WeatherUnitJsonConverter.Normalize(cfg.Unit);
        var key = CacheKey(lat, lon, model, unit, city);

        if (!force && _cache.TryGetValue(key, out var cached)
            && DateTimeOffset.UtcNow - cached.FetchedAt < TimeSpan.FromMinutes(intervalMin))
        {
            return (200, cached.Json);
        }

        var baseUrl = string.Create(CultureInfo.InvariantCulture,
            $"https://api.open-meteo.com/v1/forecast?latitude={lat:F4}&longitude={lon:F4}&current=temperature_2m,relative_humidity_2m,apparent_temperature,precipitation,rain,weather_code,wind_speed_10m,wind_gusts_10m,is_day&hourly=temperature_2m,weather_code,precipitation_probability,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,uv_index_max&timezone=auto&forecast_days=7");
        if (unit == "fahrenheit")
            baseUrl += "&temperature_unit=fahrenheit";

        var url = !string.IsNullOrEmpty(model)
            ? baseUrl + "&models=" + Uri.EscapeDataString(model)
            : baseUrl;

        try
        {
            JsonObject node;
            try
            {
                string raw;
                try
                {
                    raw = await Http.GetStringAsync(url, ct);
                }
                catch (HttpRequestException)
                {
                    if (!string.IsNullOrEmpty(model))
                    {
                        try
                        {
                            raw = await Http.GetStringAsync(baseUrl, ct);
                        }
                        catch (HttpRequestException)
                        {
                            var liteUrl = string.Create(CultureInfo.InvariantCulture,
                                $"https://api.open-meteo.com/v1/forecast?latitude={lat:F4}&longitude={lon:F4}&current=temperature_2m,relative_humidity_2m,apparent_temperature,precipitation,rain,weather_code,wind_speed_10m,wind_gusts_10m,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,uv_index_max&timezone=auto&forecast_days=3")
                                + (unit == "fahrenheit" ? "&temperature_unit=fahrenheit" : "");
                            raw = await Http.GetStringAsync(liteUrl, ct);
                        }
                    }
                    else
                    {
                        var liteUrl = string.Create(CultureInfo.InvariantCulture,
                            $"https://api.open-meteo.com/v1/forecast?latitude={lat:F4}&longitude={lon:F4}&current=temperature_2m,relative_humidity_2m,apparent_temperature,precipitation,rain,weather_code,wind_speed_10m,wind_gusts_10m,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,uv_index_max&timezone=auto&forecast_days=3")
                            + (unit == "fahrenheit" ? "&temperature_unit=fahrenheit" : "");
                        raw = await Http.GetStringAsync(liteUrl, ct);
                    }
                }
                node = JsonNode.Parse(raw)?.AsObject() ?? throw new JsonException("Invalid weather payload");
                if (string.IsNullOrEmpty(model))
                {
                    var curObj = node["current"]?.AsObject();
                    var curCode = curObj?["weather_code"]?.GetValue<int>() ?? 0;
                    var curPrecip = curObj?["precipitation"]?.GetValue<double>() ?? 0.0;
                    if (curCode < 51 && curPrecip <= 0.01)
                    {
                        try
                        {
                            var iconRaw = await Http.GetStringAsync(baseUrl + "&models=icon_seamless", ct);
                            var iconNode = JsonNode.Parse(iconRaw)?.AsObject();
                            var iconCur = iconNode?["current"]?.AsObject();
                            var iconCode = iconCur?["weather_code"]?.GetValue<int>() ?? 0;
                            var iconPrecip = iconCur?["precipitation"]?.GetValue<double>() ?? 0.0;
                            if (iconNode is not null && (iconCode >= 51 || iconPrecip > 0.05))
                            {
                                node = iconNode;
                                node["model"] = "icon_seamless";
                            }
                        }
                        catch { }
                    }
                }
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                node = await FetchWttrFallbackAsync(lat, lon, unit, ct);
            }
            node["city"] = city;
            node["lat"] = lat;
            node["lon"] = lon;
            node["unit"] = unit;
            node["model"] ??= model;
            node["intervalMin"] = intervalMin;
            node["updated"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            node["stale"] = false;

            // Intelligent Meteorological Alert Detection (El Niño, Severe Storms, Heatwaves)
            var cur = node["current"]?.AsObject();
            var daily = node["daily"]?.AsObject();
            var hourly = node["hourly"]?.AsObject();

            var temp = cur?["temperature_2m"]?.GetValue<double>() ?? 25.0;
            var feels = cur?["apparent_temperature"]?.GetValue<double>() ?? temp;
            var code = cur?["weather_code"]?.GetValue<int>() ?? 0;
            var windGusts = cur?["wind_gusts_10m"]?.GetValue<double>() ?? 0.0;
            var precip = cur?["precipitation"]?.GetValue<double>() ?? 0.0;
            var humidity = cur?["relative_humidity_2m"]?.GetValue<int>() ?? 60;

            var precipProbMax = 0;
            if (daily?["precipitation_probability_max"] is JsonArray pa && pa.Count > 0)
                precipProbMax = pa[0]?.GetValue<int>() ?? 0;

            var dailyCode = 0;
            if (daily?["weather_code"] is JsonArray dCodes && dCodes.Count > 0)
                dailyCode = dCodes[0]?.GetValue<int>() ?? 0;

            var hasStormToday = code is 80 or 81 or 82 or 95 or 96 or 99 || dailyCode is 80 or 81 or 82 or 95 or 96 or 99;
            if (!hasStormToday && hourly?["weather_code"] is JsonArray ha)
            {
                for (var i = 0; i < Math.Min(ha.Count, 24); i++)
                {
                    var hc = ha[i]?.GetValue<int>() ?? 0;
                    if (hc is 80 or 81 or 82 or 95 or 96 or 99)
                    {
                        hasStormToday = true;
                        break;
                    }
                }
            }

            JsonObject? alertObj = null;
            if (hasStormToday || (precipProbMax >= 70 && (windGusts >= 28 || code >= 50)) || windGusts >= 45)
            {
                alertObj = new JsonObject
                {
                    ["level"] = "danger",
                    ["icon"] = "⚠️",
                    ["title"] = "Alerta de Tempestade Severa",
                    ["desc"] = "Risco de temporal com pancadas fortes de chuva e rajadas de vento na região."
                };
            }
            else if (precip >= 10 || code is 65 or 82 || precipProbMax >= 80)
            {
                alertObj = new JsonObject
                {
                    ["level"] = "warning",
                    ["icon"] = "🌧️",
                    ["title"] = "Alerta de Chuva Torrencial",
                    ["desc"] = "Chuva forte acumulada com risco de alagamentos."
                };
            }
            else if (feels >= 33 || temp >= 32)
            {
                alertObj = new JsonObject
                {
                    ["level"] = "warning",
                    ["icon"] = "🔥",
                    ["title"] = "Alerta de Calor Extremo (El Niño)",
                    ["desc"] = $"Sensação de {Math.Round(feels)}°C. Hidrate-se e evite exposição solar."
                };
            }
            else if (humidity <= 25)
            {
                alertObj = new JsonObject
                {
                    ["level"] = "warning",
                    ["icon"] = "💧",
                    ["title"] = "Alerta de Baixa Umidade do Ar",
                    ["desc"] = $"Umidade em nível crítico de {humidity}%. Beba bastante água."
                };
            }
            else if (temp <= 8)
            {
                alertObj = new JsonObject
                {
                    ["level"] = "info",
                    ["icon"] = "❄️",
                    ["title"] = "Alerta de Frio Intenso",
                    ["desc"] = $"Temperatura de {Math.Round(temp)}°C registrada na região."
                };
            }

            node["alert"] = alertObj;

            var json = node.ToJsonString();
            _cache[key] = (DateTimeOffset.UtcNow, json);
            return (200, json);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            if (_cache.TryGetValue(key, out var stale))
            {
                try
                {
                    var node = JsonNode.Parse(stale.Json)?.AsObject();
                    if (node is not null)
                    {
                        node["stale"] = true;
                        node["error"] = ex.Message;
                        return (200, node.ToJsonString());
                    }
                }
                catch { }
                return (200, stale.Json);
            }
            return (502, JsonSerializer.Serialize(new { ok = false, error = ex.Message }));
        }
    }

    public async Task<(int StatusCode, string Json)> SearchAsync(string? query, string? lang, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query))
            return (200, """{"results":[]}""");
        var language = string.IsNullOrWhiteSpace(lang) ? "pt" : lang.Trim();
        var url = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(query.Trim())}&count=6&language={Uri.EscapeDataString(language)}&format=json";
        try
        {
            var raw = await Http.GetStringAsync(url, ct);
            return (200, raw);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            return (502, JsonSerializer.Serialize(new { ok = false, error = ex.Message, results = Array.Empty<object>() }));
        }
    }

    public async Task<(double Lat, double Lon)?> TryGeocodeAsync(string city, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(city)) return null;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(5));
        var url = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(city.Trim())}&count=1&format=json";
        try
        {
            var raw = await Http.GetStringAsync(url, cts.Token);
            using var doc = JsonDocument.Parse(raw);
            if (!doc.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
                return null;
            foreach (var item in results.EnumerateArray())
            {
                if (item.TryGetProperty("latitude", out var latEl) && latEl.TryGetDouble(out var lat)
                    && item.TryGetProperty("longitude", out var lonEl) && lonEl.TryGetDouble(out var lon))
                    return (lat, lon);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { }
        return null;
    }

    private static async Task<JsonObject> FetchWttrFallbackAsync(double lat, double lon, string unit, CancellationToken ct)
    {
        var wttrUrl = string.Create(CultureInfo.InvariantCulture, $"https://wttr.in/{lat:F4},{lon:F4}?format=j1");
        var raw = await Http.GetStringAsync(wttrUrl, ct);
        var root = JsonNode.Parse(raw)?.AsObject() ?? throw new JsonException("Invalid wttr.in payload");
        var cur = root["current_condition"]?[0]?.AsObject() ?? throw new JsonException("Missing current_condition");
        var isF = unit == "fahrenheit";

        static double ParseD(JsonNode? n, double fallback = 0)
            => double.TryParse(n?.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : fallback;
        static int ParseI(JsonNode? n, int fallback = 0)
            => int.TryParse(n?.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : fallback;

        var temp = ParseD(cur[isF ? "temp_F" : "temp_C"], 22);
        var feels = ParseD(cur[isF ? "FeelsLikeF" : "FeelsLikeC"], temp);
        var humidity = ParseI(cur["humidity"], 60);
        var precip = ParseD(cur["precipMM"], 0);
        var wind = ParseD(cur["windspeedKmph"], 0);
        var wwoCode = ParseI(cur["weatherCode"], 113);
        var wmoCode = MapWwoCodeToWmo(wwoCode);
        var hour = DateTime.Now.Hour;
        var isDay = hour >= 6 && hour < 18 ? 1 : 0;

        var maxArr = new JsonArray();
        var minArr = new JsonArray();
        var codeArr = new JsonArray();
        var probArr = new JsonArray();
        var uvArr = new JsonArray();
        var timeArr = new JsonArray();

        if (root["weather"] is JsonArray days)
        {
            foreach (var d in days)
            {
                if (d is not JsonObject dayObj) continue;
                timeArr.Add(dayObj["date"]?.ToString() ?? DateTime.Now.ToString("yyyy-MM-dd"));
                maxArr.Add(ParseD(dayObj[isF ? "maxtempF" : "maxtempC"], temp));
                minArr.Add(ParseD(dayObj[isF ? "mintempF" : "mintempC"], temp));
                uvArr.Add(ParseD(dayObj["uvIndex"], 0));

                var dayCode = wmoCode;
                var maxRainProb = 0;
                if (dayObj["hourly"] is JsonArray hrs && hrs.Count > 0)
                {
                    foreach (var h in hrs)
                    {
                        if (h is not JsonObject hObj) continue;
                        var p = ParseI(hObj["chanceofrain"], 0);
                        if (p > maxRainProb) maxRainProb = p;
                    }
                    var mid = hrs[Math.Min(hrs.Count - 1, hrs.Count / 2)]?.AsObject();
                    if (mid is not null)
                        dayCode = MapWwoCodeToWmo(ParseI(mid["weatherCode"], wwoCode));
                }
                codeArr.Add(dayCode);
                probArr.Add(maxRainProb);
            }
        }

        return new JsonObject
        {
            ["provider"] = "wttr.in",
            ["current"] = new JsonObject
            {
                ["temperature_2m"] = temp,
                ["apparent_temperature"] = feels,
                ["relative_humidity_2m"] = humidity,
                ["precipitation"] = precip,
                ["rain"] = precip,
                ["weather_code"] = wmoCode,
                ["wind_speed_10m"] = wind,
                ["wind_gusts_10m"] = wind,
                ["is_day"] = isDay
            },
            ["daily"] = new JsonObject
            {
                ["time"] = timeArr,
                ["weather_code"] = codeArr,
                ["temperature_2m_max"] = maxArr,
                ["temperature_2m_min"] = minArr,
                ["precipitation_probability_max"] = probArr,
                ["uv_index_max"] = uvArr
            }
        };
    }

    private static int MapWwoCodeToWmo(int wwo) => wwo switch
    {
        113 => 0,
        116 => 2,
        119 or 122 => 3,
        143 or 248 or 260 => 45,
        176 or 263 or 266 or 281 or 284 => 51,
        293 or 296 or 311 or 314 => 61,
        299 or 302 => 63,
        305 or 308 or 356 or 359 => 65,
        179 or 182 or 185 or 227 or 230 or 317 or 320 or 323 or 326 or 329 or 332 or 335 or 338 or 350 or 362 or 365 or 368 or 371 or 374 or 377 => 71,
        353 => 80,
        200 or 386 or 389 or 392 or 395 => 95,
        _ => 2
    };
}
