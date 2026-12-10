using System.Security.Cryptography;
using System.Text.Json;

namespace WebiDeck;

/// <summary>Kalıcı ayarlar: %APPDATA%\WebiDeck\config.json</summary>
sealed class Config
{
    public string Pin { get; set; } = "";
    public int Port { get; set; } = 8765;
    public string? AdbPath { get; set; }

    /// <summary>Soundpad'in "mikrofon" olarak çaldığı çıkış aygıtı (sanal kablo). Boşsa yalnızca hoparlör.</summary>
    public string? SoundpadDevice { get; set; }
    public bool SoundpadMonitor { get; set; } = true;
    public float SoundpadVolume { get; set; } = 1f;

    /// <summary>Sanal kabloya aktarılan gerçek mikrofon (kayıt aygıtı). Boşsa aktarım yok.</summary>
    public string? SoundpadMic { get; set; }
    public float SoundpadMicVolume { get; set; } = 1f;

    /// <summary>Hava durumu konumu (PC'de seçilir). Boşsa hava durumu kapalıdır.</summary>
    public string? WeatherPlace { get; set; }
    public double WeatherLat { get; set; }
    public double WeatherLon { get; set; }
    public bool WeatherFahrenheit { get; set; }

    static string? _dir;

    /// <summary>
    /// Veri klasörü. Uygulamanın eski adıyla (PC Deck) oluşturulmuş bir klasör varsa içeriği
    /// ilk çalıştırmada yeni klasöre kopyalanır; eski klasör yedek olarak yerinde kalır.
    /// </summary>
    public static string Dir
    {
        get
        {
            if (_dir != null) return _dir;
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var d = Path.Combine(appData, "WebiDeck");
            var old = Path.Combine(appData, "PCDeck");
            if (!Directory.Exists(d) && Directory.Exists(old))
            {
                try
                {
                    Directory.CreateDirectory(d);
                    foreach (var f in Directory.GetFiles(old))
                        if (Path.GetFileName(f) != "log.txt") File.Copy(f, Path.Combine(d, Path.GetFileName(f)), false);
                }
                catch { }
            }
            Directory.CreateDirectory(d);
            return _dir = d;
        }
    }

    static string FilePath => Path.Combine(Dir, "config.json");

    public static Config Load()
    {
        Config cfg;
        try { cfg = JsonSerializer.Deserialize<Config>(File.ReadAllText(FilePath)) ?? new Config(); }
        catch { cfg = new Config(); }
        if (cfg.Pin.Length != 6) { cfg.NewPin(); }
        return cfg;
    }

    public void NewPin()
    {
        Pin = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        Save();
    }

    public void Save()
    {
        try { File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception e) { Log.Write("config save: " + e.Message); }
    }
}

static class Log
{
    static readonly object Gate = new();
    static string FilePath => Path.Combine(Config.Dir, "log.txt");

    public static void Write(string msg)
    {
        try
        {
            lock (Gate)
            {
                var fi = new FileInfo(FilePath);
                if (fi.Exists && fi.Length > 512 * 1024) fi.Delete();
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {msg}{Environment.NewLine}");
            }
        }
        catch { }
    }
}
