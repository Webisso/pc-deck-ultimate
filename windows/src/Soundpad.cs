using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace PCDeck;

/// <summary>
/// Soundpad: ses dosyasını seçilen çıkış aygıtına çalar. Sesin "mikrofondan" duyulması için hedef
/// aygıt bir sanal kablo olmalıdır (Voicemeeter Input, VB-CABLE Input vb.); karşı taraf o kablonun
/// kayıt ucunu mikrofon olarak kullanır. İstenirse aynı anda varsayılan hoparlörden de çalınır.
/// </summary>
sealed class SoundpadService
{
    static readonly HashSet<string> AudioExt = new(StringComparer.OrdinalIgnoreCase)
    { ".mp3", ".wav", ".m4a", ".aac", ".wma", ".flac", ".mp4", ".ogg", ".opus" };

    readonly Config _cfg;
    readonly object _gate = new();
    readonly List<Voice> _voices = new();

    sealed class Voice
    {
        public required WasapiOut Out;
        public required MediaFoundationReader Reader;
        public required VolumeSampleProvider Vol;
        public float Gain;
    }

    public SoundpadService(Config cfg) => _cfg = cfg;

    public object State() => new
    {
        t = "sp_cfg", device = _cfg.SoundpadDevice ?? "", monitor = _cfg.SoundpadMonitor, vol = _cfg.SoundpadVolume,
    };

    public void Configure(string? device, bool? monitor, float? vol)
    {
        if (device != null) _cfg.SoundpadDevice = device;
        if (monitor != null) _cfg.SoundpadMonitor = monitor.Value;
        if (vol != null)
        {
            _cfg.SoundpadVolume = Math.Clamp(vol.Value, 0f, 1f);
            lock (_gate) foreach (var v in _voices) v.Vol.Volume = v.Gain * _cfg.SoundpadVolume;
        }
        _cfg.Save();
    }

    public string? Play(string path, float gain)
    {
        if (!File.Exists(path)) return "Dosya bulunamadı: " + path;
        gain = Math.Clamp(gain, 0f, 2f);
        try
        {
            using var en = new MMDeviceEnumerator();
            string defId = en.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)
                ? en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia).ID : "";
            var targets = new List<string>();
            var micId = _cfg.SoundpadDevice ?? "";
            if (micId != "")
            {
                bool exists = en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active).Any(d => d.ID == micId);
                if (exists) targets.Add(micId);
            }
            // Mikrofon aygıtı seçilmemişse ya da "kendim de duyayım" açıksa hoparlörden de çal.
            if ((targets.Count == 0 || _cfg.SoundpadMonitor) && defId != "" && !targets.Contains(defId)) targets.Add(defId);
            if (targets.Count == 0) return "Çıkış aygıtı yok";

            string? error = null;
            foreach (var id in targets)
            {
                try { Start(en.GetDevice(id), path, gain); }
                catch (Exception e) { error = e.Message; Log.Write($"soundpad play ({id}): {e.Message}"); }
            }
            return error;
        }
        catch (Exception e)
        {
            Log.Write("soundpad: " + e.Message);
            return e.Message;
        }
    }

    void Start(MMDevice dev, string path, float gain)
    {
        var reader = new MediaFoundationReader(path);
        try
        {
            var vol = new VolumeSampleProvider(reader.ToSampleProvider()) { Volume = gain * _cfg.SoundpadVolume };
            var output = new WasapiOut(dev, AudioClientShareMode.Shared, true, 80);
            var voice = new Voice { Out = output, Reader = reader, Vol = vol, Gain = gain };
            output.PlaybackStopped += (_, _) =>
            {
                lock (_gate) _voices.Remove(voice);
                // Çalma iş parçacığının içinden Dispose etmek kilitlenebilir; dışarıda yap.
                Task.Run(() =>
                {
                    try { output.Dispose(); } catch { }
                    try { reader.Dispose(); } catch { }
                });
            };
            output.Init(vol);
            lock (_gate) _voices.Add(voice);
            output.Play();
        }
        catch
        {
            reader.Dispose();
            throw;
        }
    }

    public void StopAll()
    {
        List<Voice> list;
        lock (_gate) list = _voices.ToList();
        foreach (var v in list)
        {
            try { v.Out.Stop(); } catch { }
        }
    }

    /// <summary>Telefondaki dosya gezgini için klasör içeriği (yalnızca klasörler ve ses dosyaları).</summary>
    public static object List(string path)
    {
        var dirs = new List<object>();
        var files = new List<object>();
        string parent = "", error = "";
        try
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                path = "";
                void Special(string name, string p) { if (Directory.Exists(p)) dirs.Add(new { name, path = p }); }
                var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                Special("Masaüstü", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
                Special("İndirilenler", Path.Combine(home, "Downloads"));
                Special("Müzik", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));
                Special("Belgeler", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
                foreach (var d in DriveInfo.GetDrives())
                    if (d.IsReady) dirs.Add(new { name = d.Name.TrimEnd('\\') + (d.VolumeLabel != "" ? $" ({d.VolumeLabel})" : ""), path = d.Name });
            }
            else
            {
                var di = new DirectoryInfo(path);
                path = di.FullName;
                parent = di.Parent?.FullName ?? "";
                foreach (var d in di.EnumerateDirectories().OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase))
                {
                    if ((d.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                    dirs.Add(new { name = d.Name, path = d.FullName });
                }
                foreach (var f in di.EnumerateFiles().OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase))
                    if (AudioExt.Contains(f.Extension)) files.Add(new { name = f.Name, path = f.FullName });
            }
        }
        catch (Exception e) { error = e.Message; }
        return new { t = "ls", path, parent, dirs, files, error };
    }
}
