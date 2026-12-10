using System.Globalization;
using System.Text.Json;

namespace WebiDeck;

/// <summary>
/// Hava durumu: Open-Meteo'dan (ücretsiz, anahtarsız) alınır ve telefona "weather" mesajıyla gönderilir.
/// Konum PC'de bir kez seçilir; dışarıya yalnızca o konumun koordinatları gider.
/// </summary>
sealed class WeatherService
{
    public sealed record Place(string Name, string Region, double Lat, double Lon)
    {
        public string Label => Region.Length > 0 ? $"{Name}, {Region}" : Name;
    }

    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly CultureInfo Tr = new("tr-TR");

    readonly Config _cfg;
    DateTime _fetchedAt = DateTime.MinValue;
    string _fetchedFor = "";

    /// <summary>Son "weather" mesajı (JSON). Konum seçilmemişse ok=false.</summary>
    public string Last { get; private set; } = JsonSerializer.Serialize(new { t = "weather", ok = false, place = "", err = "" });

    public WeatherService(Config cfg) => _cfg = cfg;

    bool Configured => !string.IsNullOrWhiteSpace(_cfg.WeatherPlace);
    string Key => $"{_cfg.WeatherLat.ToString(Inv)},{_cfg.WeatherLon.ToString(Inv)},{_cfg.WeatherFahrenheit}";

    /// <summary>Şehir adından konum arar.</summary>
    public static async Task<List<Place>> Search(string query)
    {
        var list = new List<Place>();
        var url = "https://geocoding-api.open-meteo.com/v1/search?count=8&language=tr&format=json&name=" + Uri.EscapeDataString(query.Trim());
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
        if (!doc.RootElement.TryGetProperty("results", out var results)) return list;
        foreach (var r in results.EnumerateArray())
        {
            string S(string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
            var region = string.Join(", ", new[] { S("admin1"), S("country") }.Where(s => s.Length > 0 && s != S("name")));
            list.Add(new Place(S("name"), region, r.GetProperty("latitude").GetDouble(), r.GetProperty("longitude").GetDouble()));
        }
        return list;
    }

    /// <summary>Gerekiyorsa (15 dakikada bir ya da konum değişince) yeniler. Mesaj değiştiyse true döner.</summary>
    public async Task<bool> Refresh()
    {
        if (!Configured)
        {
            var empty = JsonSerializer.Serialize(new { t = "weather", ok = false, place = "", err = "" });
            _fetchedFor = "";
            if (empty == Last) return false;
            Last = empty;
            return true;
        }
        bool due = Key != _fetchedFor || DateTime.UtcNow - _fetchedAt > TimeSpan.FromMinutes(15);
        if (!due) return false;
        string before = Last;
        try
        {
            Last = await Fetch();
            _fetchedAt = DateTime.UtcNow;
            _fetchedFor = Key;
        }
        catch (Exception e)
        {
            Log.Write("weather: " + e.Message);
            // Eski veri varsa o kalır; hiç yoksa hata gösterilir. Bir dakika sonra yeniden denenir.
            _fetchedAt = DateTime.UtcNow - TimeSpan.FromMinutes(14);
            if (_fetchedFor != Key)
                Last = JsonSerializer.Serialize(new { t = "weather", ok = false, place = _cfg.WeatherPlace ?? "", err = "Hava durumu alınamadı" });
        }
        return Last != before;
    }

    async Task<string> Fetch()
    {
        var url = "https://api.open-meteo.com/v1/forecast" +
                  $"?latitude={_cfg.WeatherLat.ToString(Inv)}&longitude={_cfg.WeatherLon.ToString(Inv)}" +
                  "&current=temperature_2m,relative_humidity_2m,apparent_temperature,is_day,weather_code,wind_speed_10m" +
                  "&hourly=temperature_2m,weather_code,precipitation_probability" +
                  "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max" +
                  "&timezone=auto&forecast_days=7&forecast_hours=24" +
                  (_cfg.WeatherFahrenheit ? "&temperature_unit=fahrenheit" : "");
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
        var root = doc.RootElement;
        var cur = root.GetProperty("current");
        var hourly = root.GetProperty("hourly");
        var daily = root.GetProperty("daily");

        static double D(JsonElement e) => e.ValueKind == JsonValueKind.Number ? Math.Round(e.GetDouble()) : 0;
        static JsonElement At(JsonElement obj, string key, int i) => obj.GetProperty(key)[i];

        var hours = new List<object>();
        int hn = hourly.GetProperty("time").GetArrayLength();
        for (int i = 0; i < hn && hours.Count < 12; i++)
        {
            var time = DateTime.Parse(At(hourly, "time", i).GetString()!, Inv);
            hours.Add(new
            {
                h = time.ToString("HH:mm", Inv), temp = D(At(hourly, "temperature_2m", i)),
                code = (int)D(At(hourly, "weather_code", i)), pop = D(At(hourly, "precipitation_probability", i)),
                night = time.Hour < 6 || time.Hour >= 20,
            });
        }
        var days = new List<object>();
        int dn = daily.GetProperty("time").GetArrayLength();
        for (int i = 0; i < dn; i++)
        {
            var date = DateTime.Parse(At(daily, "time", i).GetString()!, Inv);
            days.Add(new
            {
                d = i == 0 ? "Bugün" : Tr.DateTimeFormat.GetAbbreviatedDayName(date.DayOfWeek),
                hi = D(At(daily, "temperature_2m_max", i)), lo = D(At(daily, "temperature_2m_min", i)),
                code = (int)D(At(daily, "weather_code", i)), pop = D(At(daily, "precipitation_probability_max", i)),
            });
        }
        return JsonSerializer.Serialize(new
        {
            t = "weather", ok = true, place = _cfg.WeatherPlace ?? "", unit = _cfg.WeatherFahrenheit ? "F" : "C",
            temp = D(cur.GetProperty("temperature_2m")), feels = D(cur.GetProperty("apparent_temperature")),
            hum = D(cur.GetProperty("relative_humidity_2m")), wind = D(cur.GetProperty("wind_speed_10m")),
            code = (int)D(cur.GetProperty("weather_code")), day = D(cur.GetProperty("is_day")) > 0,
            hi = dn > 0 ? D(At(daily, "temperature_2m_max", 0)) : 0, lo = dn > 0 ? D(At(daily, "temperature_2m_min", 0)) : 0,
            hourly = hours, daily = days,
        });
    }

    /// <summary>WMO hava kodunun Türkçe karşılığı (telefondaki Weather.kt ile aynı).</summary>
    public static string Describe(int code) => code switch
    {
        0 => "Açık", 1 => "Az bulutlu", 2 => "Parçalı bulutlu", 3 => "Kapalı",
        45 or 48 => "Sisli", 51 or 53 or 55 => "Çisenti", 56 or 57 => "Dondurucu çisenti",
        61 => "Hafif yağmur", 63 => "Yağmur", 65 => "Kuvvetli yağmur", 66 or 67 => "Dondurucu yağmur",
        71 => "Hafif kar", 73 => "Kar", 75 => "Yoğun kar", 77 => "Kar taneleri",
        80 or 81 => "Sağanak", 82 => "Şiddetli sağanak", 85 or 86 => "Kar sağanağı",
        95 => "Gök gürültülü fırtına", 96 or 99 => "Dolu ve fırtına", _ => "—",
    };
}
