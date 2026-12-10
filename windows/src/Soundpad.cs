using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace WebiDeck;

/// <summary>
/// Soundpad: ses dosyasını seçilen çıkış aygıtına çalar. Windows, kullanıcı kipindeki bir programın
/// gerçek bir mikrofona ses vermesine ya da yeni bir giriş aygıtı oluşturmasına izin vermez (çekirdek
/// sürücüsü gerekir). Bu yüzden hedef bir sanal kablodur (VB-CABLE Input, Voicemeeter Input vb.);
/// karşı taraf kablonun kayıt ucunu mikrofon olarak kullanır. Kullanıcının gerçek mikrofonu da aynı
/// kabloya aktarılabilir; böylece tek bir giriş aygıtından hem ses hem soundpad duyulur.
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

    // Mikrofon aktarımı: gerçek mikrofon -> sanal kablo
    readonly object _micGate = new();
    readonly System.Threading.Timer _micTimer;
    WasapiCapture? _micIn;
    WasapiOut? _micOut;
    VolumeSampleProvider? _micVol;
    string _micKey = "";
    bool _cableChecked;

    /// <summary>Yeni kurulan bir sanal kablo kendiliğinden seçildiğinde tetiklenir.</summary>
    public event Action? CableFound;

    /// <summary>Mikrofon aktarımı başlatılamadıysa nedeni; sorun yoksa boş.</summary>
    public string MicError { get; private set; } = "";

    public SoundpadService(Config cfg)
    {
        _cfg = cfg;
        if (string.IsNullOrEmpty(_cfg.SoundpadDevice))
        {
            var cable = FindCable();
            if (cable != null) { _cfg.SoundpadDevice = cable; _cfg.Save(); }
        }
        else _cableChecked = true;
        // Aygıt sonradan takılırsa ya da aktarım koparsa yeniden dener.
        _micTimer = new System.Threading.Timer(_ => RefreshMic(), null, 500, 5000);
    }

    /// <summary>Kurulu bir sanal kablonun çalma ucu (VB-CABLE ya da Voicemeeter); yoksa null.</summary>
    public static string? FindCable()
    {
        try
        {
            using var en = new MMDeviceEnumerator();
            var all = en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active).ToList();
            var hit = all.FirstOrDefault(d => d.FriendlyName.Contains("CABLE Input", StringComparison.OrdinalIgnoreCase))
                      ?? all.FirstOrDefault(d => d.FriendlyName.Contains("Voicemeeter Input", StringComparison.OrdinalIgnoreCase))
                      ?? all.FirstOrDefault(d => d.FriendlyName.Contains("Voicemeeter", StringComparison.OrdinalIgnoreCase));
            return hit?.ID;
        }
        catch { return null; }
    }

    /// <summary>Seçili kablonun, sohbet uygulamasında mikrofon olarak seçilecek ucunun adı.</summary>
    public static string CableMicName(string cableName)
    {
        if (cableName.Contains("CABLE", StringComparison.OrdinalIgnoreCase)) return "CABLE Output";
        if (cableName.Contains("AUX", StringComparison.OrdinalIgnoreCase)) return "Voicemeeter Out B2";
        if (cableName.Contains("VAIO3", StringComparison.OrdinalIgnoreCase)) return "Voicemeeter Out B3";
        if (cableName.Contains("Voicemeeter", StringComparison.OrdinalIgnoreCase)) return "Voicemeeter Out B1";
        return "kablonun kayıt ucu";
    }

    public object State() => new
    {
        t = "sp_cfg", device = _cfg.SoundpadDevice ?? "", monitor = _cfg.SoundpadMonitor, vol = _cfg.SoundpadVolume,
        mic = _cfg.SoundpadMic ?? "", micVol = _cfg.SoundpadMicVolume, micErr = MicError,
    };

    public void Configure(string? device, bool? monitor, float? vol, string? mic = null, float? micVol = null)
    {
        if (device != null) { _cfg.SoundpadDevice = device; _cableChecked = true; }
        if (monitor != null) _cfg.SoundpadMonitor = monitor.Value;
        if (vol != null)
        {
            _cfg.SoundpadVolume = Math.Clamp(vol.Value, 0f, 1f);
            lock (_gate) foreach (var v in _voices) v.Vol.Volume = v.Gain * _cfg.SoundpadVolume;
        }
        if (mic != null) _cfg.SoundpadMic = mic;
        if (micVol != null)
        {
            _cfg.SoundpadMicVolume = Math.Clamp(micVol.Value, 0f, 2f);
            lock (_micGate) if (_micVol != null) _micVol.Volume = _cfg.SoundpadMicVolume;
        }
        _cfg.Save();
        if (device != null || mic != null) RefreshMic();
    }

    /// <summary>Ayarlara göre mikrofon aktarımını başlatır, değiştirir ya da durdurur.</summary>
    void RefreshMic()
    {
        lock (_micGate)
        {
            // Uygulama açıkken kablo kurulduysa kendiliğinden seç.
            if (string.IsNullOrEmpty(_cfg.SoundpadDevice) && !_cableChecked)
            {
                var found = FindCable();
                if (found != null) { _cableChecked = true; _cfg.SoundpadDevice = found; _cfg.Save(); CableFound?.Invoke(); }
            }
            string cable = _cfg.SoundpadDevice ?? "", mic = _cfg.SoundpadMic ?? "";
            string key = cable + "|" + mic;
            bool wanted = cable != "" && mic != "" && cable != DefaultRenderId();
            if (key == _micKey && (_micIn != null) == wanted) return;
            StopMic();
            _micKey = key;
            MicError = "";
            if (!wanted) return;
            try
            {
                using var en = new MMDeviceEnumerator();
                var micDev = en.GetDevice(mic);
                var cableDev = en.GetDevice(cable);
                if (micDev.State != DeviceState.Active) { MicError = "Mikrofon bağlı değil"; return; }
                if (cableDev.State != DeviceState.Active) { MicError = "Sanal mikrofon aygıtı bağlı değil"; return; }

                var input = new WasapiCapture(micDev, true, 20);
                var format = input.WaveFormat is WaveFormatExtensible ext ? ext.ToStandardWaveFormat() : input.WaveFormat;
                var buffer = new BufferedWaveProvider(format)
                {
                    DiscardOnBufferOverflow = true, BufferDuration = TimeSpan.FromMilliseconds(200), ReadFully = true,
                };
                ISampleProvider samples = buffer.ToSampleProvider();
                if (format.Channels == 1) samples = new MonoToStereoSampleProvider(samples);
                var vol = new VolumeSampleProvider(samples) { Volume = _cfg.SoundpadMicVolume };
                var output = new WasapiOut(cableDev, AudioClientShareMode.Shared, true, 30);
                input.DataAvailable += (_, e) => buffer.AddSamples(e.Buffer, 0, e.BytesRecorded);
                input.RecordingStopped += (_, e) =>
                {
                    if (e.Exception != null) Log.Write("soundpad mic: " + e.Exception.Message);
                    // Aygıt çıkarıldıysa zamanlayıcı yeniden kurar.
                    Task.Run(() => { lock (_micGate) if (ReferenceEquals(_micIn, input)) StopMic(); });
                };
                output.Init(vol);
                _micIn = input;
                _micOut = output;
                _micVol = vol;
                input.StartRecording();
                output.Play();
            }
            catch (Exception e)
            {
                MicError = e.Message;
                Log.Write("soundpad mic: " + e.Message);
                StopMic();
            }
        }
    }

    static string DefaultRenderId()
    {
        try
        {
            using var en = new MMDeviceEnumerator();
            return en.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)
                ? en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia).ID : "";
        }
        catch { return ""; }
    }

    void StopMic()
    {
        var input = _micIn;
        var output = _micOut;
        _micIn = null;
        _micOut = null;
        _micVol = null;
        if (input == null && output == null) return;
        Task.Run(() =>
        {
            try { input?.StopRecording(); } catch { }
            try { output?.Stop(); } catch { }
            try { input?.Dispose(); } catch { }
            try { output?.Dispose(); } catch { }
        });
    }

    /// <summary>Çalan sesleri durdurur ve dosyayı baştan çalar (sesler üst üste binmez).</summary>
    public string? Play(string path, float gain)
    {
        if (!File.Exists(path)) return "Dosya bulunamadı: " + path;
        StopAll();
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
        lock (_gate) { list = _voices.ToList(); _voices.Clear(); }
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
