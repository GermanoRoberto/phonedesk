using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PhoneBox.Agent;

/// <summary>Cached multi-source weather service (MET.NO / Yr.no + Open-Meteo + wttr.in fallback) and city geocoding for StandBy &amp; Settings.</summary>
public sealed class WeatherService
{
    private static readonly HttpClient Http = CreateClient();
    private readonly ConcurrentDictionary<string, (DateTimeOffset FetchedAt, string Json)> _cache = new();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"NuvraDockAgent/{AppPaths.Version} (+https://github.com/GermanoRoberto/phonedesk)");
        return client;
    }

    internal static string CacheKey(double lat, double lon, string model, string unit, string city) =>
        string.Create(CultureInfo.InvariantCulture, $"{lat:F4},{lon:F4},{model},{unit},{city}");

    internal const double LegacyDefaultLat = -21.7642;
    internal const double LegacyDefaultLon = -43.3496;

    public async Task<(int StatusCode, string Json)> GetForecastAsync(WeatherConfig cfg, bool force, CancellationToken ct)
    {
        var city = (cfg.City ?? "").Trim();
        var lat = cfg.Lat;
        var lon = cfg.Lon;
        var hasCoords = double.IsFinite(lat) && double.IsFinite(lon) && !(lat == 0 && lon == 0);
        // Coordinates chosen in the Studio's city search win. Before 1.0.9 the defaults were Juiz de Fora's, so a city
        // typed by hand over those default coordinates is still looked up by name.
        var legacyDefaultCoords = lat == LegacyDefaultLat && lon == LegacyDefaultLon;
        if (string.Equals(city, "JF", StringComparison.OrdinalIgnoreCase)) city = "Juiz de Fora";
        var cityIsLegacyDefault = string.Equals(city, "Juiz de Fora", StringComparison.OrdinalIgnoreCase);

        if (!hasCoords || (legacyDefaultCoords && city.Length > 0 && !cityIsLegacyDefault))
        {
            if (city.Length == 0)
                return (404, JsonSerializer.Serialize(new { ok = false, error = "no-city" }));
            var geo = await TryGeocodeAsync(city, ct);
            if (geo.HasValue)
            {
                lat = geo.Value.Lat;
                lon = geo.Value.Lon;
            }
            else if (!hasCoords)
            {
                // a misspelt city used to silently show Juiz de Fora's weather under the typed name
                return (404, JsonSerializer.Serialize(new { ok = false, error = "city-not-found" }));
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
            $"https://api.open-meteo.com/v1/forecast?latitude={lat:F4}&longitude={lon:F4}&current=temperature_2m,relative_humidity_2m,apparent_temperature,precipitation,rain,weather_code,cloud_cover,wind_speed_10m,wind_gusts_10m,is_day&hourly=temperature_2m,weather_code,precipitation_probability,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,uv_index_max&timezone=auto&forecast_days=7");
        if (unit == "fahrenheit")
            baseUrl += "&temperature_unit=fahrenheit";

        var url = !string.IsNullOrEmpty(model)
            ? baseUrl + "&models=" + Uri.EscapeDataString(model)
            : baseUrl;

        try
        {
            // Em modo Auto (sem modelo fixo), consulta MET.NO (Yr.no) em paralelo para evitar o falso "Chuvisco"
            // por ruído numérico (ex.: 0.03 mm) do Open-Meteo best_match e melhorar a precisão da condição atual.
            Task<MetNoObservation?>? metNoTask = string.IsNullOrEmpty(model)
                ? TryFetchMetNoCurrentAsync(lat, lon, unit, ct)
                : null;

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
                                $"https://api.open-meteo.com/v1/forecast?latitude={lat:F4}&longitude={lon:F4}&current=temperature_2m,relative_humidity_2m,apparent_temperature,precipitation,rain,weather_code,cloud_cover,wind_speed_10m,wind_gusts_10m,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,uv_index_max&timezone=auto&forecast_days=3")
                                + (unit == "fahrenheit" ? "&temperature_unit=fahrenheit" : "");
                            raw = await Http.GetStringAsync(liteUrl, ct);
                        }
                    }
                    else
                    {
                        var liteUrl = string.Create(CultureInfo.InvariantCulture,
                            $"https://api.open-meteo.com/v1/forecast?latitude={lat:F4}&longitude={lon:F4}&current=temperature_2m,relative_humidity_2m,apparent_temperature,precipitation,rain,weather_code,cloud_cover,wind_speed_10m,wind_gusts_10m,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,uv_index_max&timezone=auto&forecast_days=3")
                            + (unit == "fahrenheit" ? "&temperature_unit=fahrenheit" : "");
                        raw = await Http.GetStringAsync(liteUrl, ct);
                    }
                }
                node = JsonNode.Parse(raw)?.AsObject() ?? throw new JsonException("Invalid weather payload");
                node["provider"] = string.IsNullOrEmpty(model) ? "open-meteo" : $"open-meteo:{model}";

                var metNo = metNoTask is not null ? await metNoTask : null;
                var curObj = node["current"]?.AsObject();
                if (curObj is not null)
                {
                    var omCode = curObj["weather_code"]?.GetValue<int>() ?? 0;
                    var omPrecip = Math.Max(curObj["precipitation"]?.GetValue<double>() ?? 0.0, curObj["rain"]?.GetValue<double>() ?? 0.0);
                    var omCloud = curObj["cloud_cover"]?.GetValue<double>() ?? 50.0;
                    if (metNo is not null)
                    {
                        var omTemp = curObj["temperature_2m"]?.GetValue<double>() ?? metNo.Temp;
                        var omFeels = curObj["apparent_temperature"]?.GetValue<double>() ?? omTemp;
                        var feelsDelta = Math.Clamp(omFeels - omTemp, -6.0, 8.0);
                        curObj["temperature_2m"] = Math.Round(metNo.Temp, 1);
                        curObj["apparent_temperature"] = Math.Round(metNo.Temp + feelsDelta, 1);
                        curObj["relative_humidity_2m"] = (int)Math.Round(metNo.Humidity);
                        curObj["wind_speed_10m"] = Math.Round(metNo.WindKmh, 1);
                        curObj["precipitation"] = Math.Round(metNo.Precip1h, 2);
                        curObj["cloud_cover"] = (int)Math.Round(metNo.CloudFraction);
                        node["provider"] = "met.no+open-meteo";
                    }
                    curObj["weather_code"] = CurrentConditionCode(omCode, omPrecip, omCloud, metNo?.WmoCode, metNo?.Precip1h ?? 0.0, metNo?.CloudFraction);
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

            // Alertas meteorológicos realistas (sem falsos positivos por pancada leve/isolada)
            var cur = node["current"]?.AsObject();
            var hourly = node["hourly"]?.AsObject();

            var temp = cur?["temperature_2m"]?.GetValue<double>() ?? 25.0;
            var feels = cur?["apparent_temperature"]?.GetValue<double>() ?? temp;
            var tempC = unit == "fahrenheit" ? (temp - 32.0) * 5.0 / 9.0 : temp;
            var feelsC = unit == "fahrenheit" ? (feels - 32.0) * 5.0 / 9.0 : feels;
            var code = cur?["weather_code"]?.GetValue<int>() ?? 0;
            var windGusts = cur?["wind_gusts_10m"]?.GetValue<double>() ?? 0.0;
            var precip = cur?["precipitation"]?.GetValue<double>() ?? 0.0;
            var humidity = cur?["relative_humidity_2m"]?.GetValue<int>() ?? 60;

            var next3hThunder = false;
            var next3hHeavyRain = false;
            if (hourly?["weather_code"] is JsonArray ha && ha.Count > 0)
            {
                var startIdx = 0;
                if (hourly["time"] is JsonArray ht && ht.Count == ha.Count)
                {
                    var nowPrefix = DateTime.Now.ToString("yyyy-MM-dd'T'HH", CultureInfo.InvariantCulture);
                    for (var i = 0; i < ht.Count; i++)
                    {
                        var ts = ht[i]?.ToString() ?? "";
                        if (string.CompareOrdinal(ts, nowPrefix) >= 0) { startIdx = i; break; }
                    }
                }
                var endIdx = Math.Min(ha.Count, startIdx + 3);
                for (var i = startIdx; i < endIdx; i++)
                {
                    var hc = ha[i]?.GetValue<int>() ?? 0;
                    if (hc is 95 or 96 or 99) next3hThunder = true;
                    if (hc is 65 or 82) next3hHeavyRain = true;
                }
            }

            JsonObject? alertObj = null;
            if (code is 95 or 96 or 99 || next3hThunder || windGusts >= 65 || precip >= 20)
            {
                alertObj = new JsonObject
                {
                    ["level"] = "danger",
                    ["icon"] = "⚠️",
                    ["title"] = "Alerta de Tempestade",
                    ["desc"] = "Tempestade com trovoadas, chuva intensa ou rajadas fortes nas próximas horas."
                };
            }
            else if (precip >= 8 || code is 65 or 82 || next3hHeavyRain)
            {
                alertObj = new JsonObject
                {
                    ["level"] = "warning",
                    ["icon"] = "🌧️",
                    ["title"] = "Alerta de Chuva Forte",
                    ["desc"] = "Previsão de chuva forte nas próximas horas na região."
                };
            }
            else if (feelsC >= 37 || tempC >= 35)
            {
                alertObj = new JsonObject
                {
                    ["level"] = "warning",
                    ["icon"] = "🔥",
                    ["title"] = "Alerta de Calor Intenso",
                    ["desc"] = $"Sensação térmica de {Math.Round(feels)}°{(unit == "fahrenheit" ? "F" : "C")}. Hidrate-se e evite exposição solar."
                };
            }
            else if (humidity <= 22)
            {
                alertObj = new JsonObject
                {
                    ["level"] = "warning",
                    ["icon"] = "💧",
                    ["title"] = "Baixa Umidade do Ar",
                    ["desc"] = $"Umidade em nível de atenção ({humidity}%). Beba bastante água."
                };
            }
            else if (tempC <= 6)
            {
                alertObj = new JsonObject
                {
                    ["level"] = "info",
                    ["icon"] = "❄️",
                    ["title"] = "Frio Intenso",
                    ["desc"] = $"Temperatura de {Math.Round(temp)}°{(unit == "fahrenheit" ? "F" : "C")} registrada na região."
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

    private sealed record MetNoObservation(double Temp, double Humidity, double WindKmh, double CloudFraction, double Precip1h, int WmoCode);

    private static async Task<MetNoObservation?> TryFetchMetNoCurrentAsync(double lat, double lon, string unit, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(4));
        var url = string.Create(CultureInfo.InvariantCulture,
            $"https://api.met.no/weatherapi/locationforecast/2.0/compact?lat={lat:F4}&lon={lon:F4}");
        try
        {
            var raw = await Http.GetStringAsync(url, cts.Token);
            using var doc = JsonDocument.Parse(raw);
            if (!doc.RootElement.TryGetProperty("properties", out var props)
                || !props.TryGetProperty("timeseries", out var series)
                || series.ValueKind != JsonValueKind.Array
                || series.GetArrayLength() == 0)
                return null;

            var best = PickMetNoCurrentStep(series, DateTimeOffset.UtcNow);

            if (!best.TryGetProperty("data", out var data)
                || !data.TryGetProperty("instant", out var instant)
                || !instant.TryGetProperty("details", out var det))
                return null;

            if (!det.TryGetProperty("air_temperature", out var tempEl)) return null;
            var tempC = tempEl.GetDouble();
            var temp = unit == "fahrenheit" ? (tempC * 9.0 / 5.0) + 32.0 : tempC;
            var humidity = det.TryGetProperty("relative_humidity", out var humEl) ? humEl.GetDouble() : 60.0;
            var windMs = det.TryGetProperty("wind_speed", out var wsEl) ? wsEl.GetDouble() : 0.0;
            var cloud = det.TryGetProperty("cloud_area_fraction", out var clEl) ? clEl.GetDouble() : 50.0;

            string? symbol = null;
            var precip1h = 0.0;
            if (data.TryGetProperty("next_1_hours", out var n1))
            {
                if (n1.TryGetProperty("summary", out var sum) && sum.TryGetProperty("symbol_code", out var symEl))
                    symbol = symEl.GetString();
                if (n1.TryGetProperty("details", out var n1d) && n1d.TryGetProperty("precipitation_amount", out var pEl))
                    precip1h = pEl.GetDouble();
            }

            var wmo = MapMetNoSymbolToWmo(symbol, cloud, precip1h);
            return new MetNoObservation(temp, humidity, windMs * 3.6, cloud, precip1h, wmo);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return null; }
    }

    /// <summary>
    /// The MET.NO step whose hour we are in: the last step that started at or before now. The nearest step is the next
    /// hour as soon as the clock passes :30, and its next_1_hours block is then a forecast for the hour after.
    /// </summary>
    internal static JsonElement PickMetNoCurrentStep(JsonElement series, DateTimeOffset nowUtc)
    {
        var best = series[0];
        var limit = Math.Min(series.GetArrayLength(), 4);
        for (var i = 0; i < limit; i++)
        {
            var item = series[i];
            if (item.TryGetProperty("time", out var tEl) && DateTimeOffset.TryParse(tEl.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dt)
                && dt <= nowUtc.AddMinutes(5))
                best = item;
        }
        return best;
    }

    /// <summary>Rain we can actually see now: Open-Meteo's current 15-minute precipitation.</summary>
    internal const double RainingNowMm = 0.1;
    /// <summary>MET.NO only gives a forecast for the coming hour; below this amount it is an isolated shower, not rain where you are.</summary>
    internal const double MetNoRainHourMm = 1.0;

    internal static bool IsPrecipCode(int code) => code is (>= 51 and <= 67) or (>= 71 and <= 77) or (>= 80 and <= 86) or >= 95;

    /// <summary>
    /// The "now" condition shown on the panel. Rain or storm only when it is falling now (Open-Meteo current precipitation)
    /// or MET.NO expects a real amount this hour; otherwise fog or the sky's cloudiness. A forecast of 0.2 mm in showers
    /// used to show "Pancadas de chuva" under the sun.
    /// </summary>
    internal static int CurrentConditionCode(int omCode, double omPrecipNow, double omCloud, int? metNoCode, double metNoPrecip1h, double? metNoCloud)
    {
        if (IsPrecipCode(omCode) && omPrecipNow >= RainingNowMm) return omCode;
        if (metNoCode is { } mc && IsPrecipCode(mc) && metNoPrecip1h >= MetNoRainHourMm) return mc;
        if (omPrecipNow >= RainingNowMm && metNoCode is { } mc2 && IsPrecipCode(mc2)) return mc2;
        if (omPrecipNow >= RainingNowMm) return 61;
        if (metNoCode is 45 || (metNoCode is null && omCode is 45 or 48)) return 45;
        return CloudFractionToWmo(metNoCloud ?? omCloud);
    }

    private static int CloudFractionToWmo(double cloudPct) => cloudPct switch
    {
        < 20 => 0,
        < 45 => 1,
        < 75 => 2,
        _ => 3
    };

    private static int MapMetNoSymbolToWmo(string? symbol, double cloudPct, double precip1h)
    {
        if (string.IsNullOrWhiteSpace(symbol)) return CloudFractionToWmo(cloudPct);
        var s = symbol.ToLowerInvariant();
        if (s.Contains("thunder")) return 95;
        if (s.Contains("snow") || s.Contains("sleet")) return 71;
        if (s.Contains("fog")) return 45;
        if (s.Contains("heavyrainshowers")) return 82;
        if (s.Contains("lightrainshowers")) return precip1h < 0.1 ? CloudFractionToWmo(cloudPct) : 80;
        if (s.Contains("rainshowers")) return precip1h < 0.1 ? CloudFractionToWmo(cloudPct) : 81;
        if (s.Contains("heavyrain")) return 65;
        if (s.Contains("lightrain")) return precip1h < 0.1 ? CloudFractionToWmo(cloudPct) : 51;
        if (s.Contains("rain")) return precip1h < 0.1 ? CloudFractionToWmo(cloudPct) : 63;
        if (s.StartsWith("clearsky")) return 0;
        if (s.StartsWith("fair")) return 1;
        if (s.StartsWith("partlycloudy")) return 2;
        if (s.StartsWith("cloudy")) return 3;
        return CloudFractionToWmo(cloudPct);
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
