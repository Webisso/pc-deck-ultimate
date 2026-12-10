using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WebiDeck;

sealed class Client
{
    public required WebSocket Ws;
    public required IPEndPoint Remote;
    public bool Authed;
    public string Name = "";
    readonly SemaphoreSlim _lock = new(1, 1);

    public bool IsLocal => IPAddress.IsLoopback(Remote.Address);

    public async Task Send(string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        await _lock.WaitAsync();
        try
        {
            if (Ws.State == WebSocketState.Open)
                await Ws.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
        }
        catch { }
        finally { _lock.Release(); }
    }
}

/// <summary>WebSocket sunucusu + periyodik durum yayını. Protokol: JSON metin mesajları ("t" alanı tür).</summary>
sealed class Server
{
    public const int DiscoveryPort = 8766;

    readonly Config _cfg;
    readonly List<Client> _clients = new();
    readonly StatsService _stats = new();
    readonly AudioService _audio = new();
    readonly MediaService _media = new();
    readonly ProcessService _procs = new();
    readonly WeatherService _weather;
    readonly SoundpadService _sound;
    public AdbBridge Adb { get; }
    public SyncStore Store { get; } = new();
    public SoundpadService Sound => _sound;
    public Config Cfg => _cfg;

    /// <summary>Soundpad ayarları (aygıt, dinleme, genel ses) telefondan ya da PC'den değişince.</summary>
    public event Action? SoundpadChanged;

    string _lastStats = "", _lastAudio = "", _lastMedia = "", _lastArtKey = "", _lastProcs = "", _lastDisplays = "";
    string? _lastArtMsg;
    volatile bool _audioDirty;

    public string? ListenError { get; private set; }

    // --- PC penceresindeki Ses sayfası için: telefonlara giden aynı durum ve aynı komutlar.

    /// <summary>PC penceresi ses sayfasını gösteriyor; telefon bağlı olmasa da ses ve medya durumu güncel tutulur.</summary>
    public volatile bool UiWatching;
    public string LastAudio => _lastAudio;
    public string LastMedia => _lastMedia;
    public string LastStats => _lastStats;
    public string LastProcs => _lastProcs;
    public string LastWeather => _weather.Last;
    /// <summary>PC penceresi İşlemler sayfasını gösteriyor.</summary>
    public volatile bool UiWatchingProcs;
    /// <summary>Hava durumu verisi değişince (herhangi bir iş parçacığından).</summary>
    public event Action? WeatherChanged;
    volatile bool _weatherDirty = true;

    /// <summary>Hava durumu konumunu ya da birimini değiştirir; veri hemen yenilenir. place null ise konum aynı kalır.</summary>
    public void SetWeather(WeatherService.Place? place, bool fahrenheit, bool clear = false)
    {
        if (clear) _cfg.WeatherPlace = null;
        else if (place != null) { _cfg.WeatherPlace = place.Label; _cfg.WeatherLat = place.Lat; _cfg.WeatherLon = place.Lon; }
        _cfg.WeatherFahrenheit = fahrenheit;
        _cfg.Save();
        _weatherDirty = true;
    }

    /// <summary>İçe aktarma sonrası: ayarlar değişti, telefonlara ve pencereye duyur.</summary>
    public void SettingsImported()
    {
        _sound.Configure(_cfg.SoundpadDevice ?? "", _cfg.SoundpadMonitor, _cfg.SoundpadVolume, _cfg.SoundpadMic ?? "", _cfg.SoundpadMicVolume);
        Broadcast(J(_sound.State()));
        SoundpadChanged?.Invoke();
        _weatherDirty = true;
    }
    public string ArtKey => _media.ArtKey;
    public string? ArtBase64 => _media.ArtBase64;

    public void SetVolume(string target, string id, float v) { _audio.SetVolume(target, id, v); _audioDirty = true; }
    public void SetMute(string target, string id, bool m) { _audio.SetMute(target, id, m); _audioDirty = true; }
    public void SetDefaultDevice(string id) { _audio.SetDefaultDevice(id); _audioDirty = true; }
    public void MediaCommand(string cmd) => Task.Run(() => _media.Command(cmd));

    public Server(Config cfg)
    {
        _cfg = cfg;
        _sound = new SoundpadService(cfg);
        _weather = new WeatherService(cfg);
        Adb = new AdbBridge(cfg);
        _sound.CableFound += OnCableFound;
        Store.Changed += (kind, source) =>
        {
            var msg = SyncMessage(kind);
            List<Client> targets;
            lock (_clients) targets = _clients.Where(c => c.Authed && !ReferenceEquals(c, source)).ToList();
            foreach (var c in targets) _ = c.Send(msg);
        };
    }

    void OnCableFound()
    {
        Broadcast(J(_sound.State()));
        SoundpadChanged?.Invoke();
    }

    string SyncMessage(string kind) => $"{{\"t\":\"sync\",\"kind\":\"{kind}\",\"data\":{Store.Get(kind) ?? "null"}}}";

    /// <summary>Bağlı telefonları bir sayfaya (türüyle: "deck", "soundpad"… ya da kimliğiyle) ve isteğe bağlı bir profile, slayta yönlendirir.</summary>
    public void Navigate(string kind, string? profile = null, string? pageId = null, int slide = 0) =>
        Broadcast(J(new { t = "nav", kind, id = pageId ?? "", slide, profile = profile ?? "" }));

    public void ConfigureSoundpad(string? device, bool? monitor, float? vol, string? mic = null, float? micVol = null)
    {
        _sound.Configure(device, monitor, vol, mic, micVol);
        Broadcast(J(_sound.State()));
        SoundpadChanged?.Invoke();
    }

    public List<string> ClientNames()
    {
        lock (_clients)
            return _clients.Where(c => c.Authed).Select(c => $"{c.Name} ({(c.IsLocal ? "USB" : c.Remote.Address.ToString())})").ToList();
    }

    bool AnyClients() { lock (_clients) return _clients.Any(c => c.Authed); }

    public void Start()
    {
        Task.Run(AcceptLoop);
        Task.Run(DiscoveryLoop);
        Task.Run(StatsLoop);
        Task.Run(AudioLoop);
        Task.Run(MediaLoop);
        Task.Run(ProcsLoop);
        Task.Run(WeatherLoop);
        Task.Run(DisplayLoop);
        Adb.Start();
    }

    public void Stop() => _stats.Dispose();

    // ------------------------------------------------------------------ ağ

    async Task AcceptLoop()
    {
        TcpListener listener;
        try
        {
            listener = new TcpListener(IPAddress.Any, _cfg.Port);
            listener.Start();
        }
        catch (Exception e)
        {
            ListenError = $"Port {_cfg.Port} açılamadı: {e.Message}";
            Log.Write(ListenError);
            return;
        }
        Log.Write($"listening on {_cfg.Port}");
        while (true)
        {
            try
            {
                var tcp = await listener.AcceptTcpClientAsync();
                _ = Task.Run(() => Handle(tcp));
            }
            catch (Exception e) { Log.Write("accept: " + e.Message); await Task.Delay(500); }
        }
    }

    async Task Handle(TcpClient tcp)
    {
        Client? client = null;
        try
        {
            tcp.NoDelay = true;
            var stream = tcp.GetStream();
            var buf = new byte[8192];
            int n = 0;
            using (var cts = new CancellationTokenSource(5000))
            {
                while (true)
                {
                    int r = await stream.ReadAsync(buf.AsMemory(n), cts.Token);
                    if (r <= 0) return;
                    n += r;
                    if (Encoding.ASCII.GetString(buf, 0, n).Contains("\r\n\r\n")) break;
                    if (n == buf.Length) return;
                }
            }
            var req = Encoding.ASCII.GetString(buf, 0, n);
            var key = Regex.Match(req, @"^Sec-WebSocket-Key:\s*(\S+)", RegexOptions.IgnoreCase | RegexOptions.Multiline);
            // Tarayıcılar Origin gönderir; bir web sayfasının yerel sunucuya bağlanıp komut çalıştırmasını engelle.
            bool hasOrigin = Regex.IsMatch(req, @"^Origin:", RegexOptions.IgnoreCase | RegexOptions.Multiline);
            if (!key.Success || hasOrigin)
            {
                var body = "WebiDeck";
                var resp = $"HTTP/1.1 {(hasOrigin ? "403 Forbidden" : "200 OK")}\r\nContent-Type: text/plain\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n{body}";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(resp));
                return;
            }
            var accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key.Groups[1].Value + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            await stream.WriteAsync(Encoding.ASCII.GetBytes(
                $"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accept}\r\n\r\n"));

            var ws = WebSocket.CreateFromStream(stream, isServer: true, subProtocol: null, keepAliveInterval: TimeSpan.FromSeconds(15));
            client = new Client { Ws = ws, Remote = (IPEndPoint)tcp.Client.RemoteEndPoint! };
            lock (_clients) _clients.Add(client);

            var rbuf = new byte[16 * 1024];
            using var msg = new MemoryStream();
            while (ws.State == WebSocketState.Open)
            {
                var res = await ws.ReceiveAsync(rbuf, CancellationToken.None);
                if (res.MessageType == WebSocketMessageType.Close) break;
                msg.Write(rbuf, 0, res.Count);
                if (msg.Length > 1024 * 1024) break;
                if (!res.EndOfMessage) continue;
                var text = Encoding.UTF8.GetString(msg.GetBuffer(), 0, (int)msg.Length);
                msg.SetLength(0);
                try { await Dispatch(client, text); }
                catch (Exception e) { Log.Write("dispatch: " + e.Message); }
            }
        }
        catch { }
        finally
        {
            if (client != null)
            {
                lock (_clients) _clients.Remove(client);
                if (client.Authed) Log.Write($"disconnected: {client.Name}");
                try { client.Ws.Dispose(); } catch { }
            }
            try { tcp.Close(); } catch { }
        }
    }

    void Broadcast(string json)
    {
        List<Client> targets;
        lock (_clients) targets = _clients.Where(c => c.Authed).ToList();
        foreach (var c in targets) _ = c.Send(json);
    }

    static string J(object o) => JsonSerializer.Serialize(o);

    static string S(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    async Task Dispatch(Client c, string text)
    {
        using var doc = JsonDocument.Parse(text);
        var m = doc.RootElement;
        string t = S(m, "t");

        if (t == "hello")
        {
            // USB (adb reverse) bağlantıları yerel döngüden gelir ve PIN gerektirmez.
            bool ok = c.IsLocal || CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(S(m, "pin").PadRight(6)[..6]), Encoding.UTF8.GetBytes(_cfg.Pin));
            if (!ok)
            {
                await Task.Delay(800);
                await c.Send(J(new { t = "denied" }));
                return;
            }
            c.Name = S(m, "name") is { Length: > 0 } nm ? nm : "Telefon";
            c.Authed = true;
            Log.Write($"connected: {c.Name} from {c.Remote.Address}");
            await c.Send(J(new { t = "welcome", name = Environment.MachineName, ver = 1 }));
            if (_lastStats != "") await c.Send(_lastStats);
            if (_lastAudio != "") await c.Send(_lastAudio);
            if (_lastMedia != "") await c.Send(_lastMedia);
            if (_lastArtMsg != null) await c.Send(_lastArtMsg);
            if (_lastProcs != "") await c.Send(_lastProcs);
            try { _lastDisplays = J(DisplayService.Snapshot()); } catch { }
            if (_lastDisplays != "") await c.Send(_lastDisplays);
            await c.Send(_weather.Last);
            await c.Send(J(_sound.State()));
            foreach (var kind in SyncStore.Kinds) await c.Send(SyncMessage(kind));
            _audioDirty = true;
            return;
        }
        if (!c.Authed) return;

        switch (t)
        {
            case "vol":
                _audio.SetVolume(S(m, "target"), S(m, "id"), (float)m.GetProperty("v").GetDouble());
                _audioDirty = true;
                break;
            case "mute":
                _audio.SetMute(S(m, "target"), S(m, "id"), m.GetProperty("m").GetBoolean());
                _audioDirty = true;
                break;
            case "setDevice":
                _audio.SetDefaultDevice(S(m, "id"));
                _audioDirty = true;
                break;
            case "media":
                await _media.Command(S(m, "cmd"));
                break;
            case "action":
                if (m.TryGetProperty("a", out var a)) Input.RunAction(a.Clone(), _media);
                break;
            case "ls":
            {
                var path = S(m, "path");
                await c.Send(J(await Task.Run(() => SoundpadService.List(path))));
                break;
            }
            case "sp_play":
            {
                var path = S(m, "path");
                float gain = m.TryGetProperty("vol", out var gv) ? (float)gv.GetDouble() : 1f;
                var err = await Task.Run(() => _sound.Play(path, gain));
                if (err != null) await c.Send(J(new { t = "sp_err", msg = err }));
                break;
            }
            case "display_set":
            {
                string id = S(m, "id");
                int w = m.TryGetProperty("w", out var dw) && dw.ValueKind == JsonValueKind.Number ? dw.GetInt32() : 0;
                int h = m.TryGetProperty("h", out var dh) && dh.ValueKind == JsonValueKind.Number ? dh.GetInt32() : 0;
                var err = await Task.Run(() => DisplayService.Set(id, w, h));
                if (err != null) await c.Send(J(new { t = "display_err", msg = err }));
                _displaysDirty = true;
                break;
            }
            case "sp_stop":
                _sound.StopAll();
                break;
            case "sp_set":
                ConfigureSoundpad(
                    m.TryGetProperty("device", out var dv) && dv.ValueKind == JsonValueKind.String ? dv.GetString() : null,
                    m.TryGetProperty("monitor", out var mv) && mv.ValueKind is JsonValueKind.True or JsonValueKind.False ? mv.GetBoolean() : null,
                    m.TryGetProperty("vol", out var vv) && vv.ValueKind == JsonValueKind.Number ? (float)vv.GetDouble() : null,
                    m.TryGetProperty("mic", out var mc) && mc.ValueKind == JsonValueKind.String ? mc.GetString() : null,
                    m.TryGetProperty("micVol", out var mcv) && mcv.ValueKind == JsonValueKind.Number ? (float)mcv.GetDouble() : null);
                break;
            case "sync_set":
                if (m.TryGetProperty("data", out var sd) && sd.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                    Store.Set(S(m, "kind"), sd.GetRawText(), c);
                break;
            case "apps":
                await c.Send(J(new { t = "apps", list = await Task.Run(Shell.Apps) }));
                break;
            case "icon":
            {
                var path = S(m, "path");
                var png = await Task.Run(() => Shell.IconPng(path));
                await c.Send(J(new { t = "icon", path, png }));
                break;
            }
        }
    }

    // --------------------------------------------------------------- yayın

    async Task StatsLoop()
    {
        try { _stats.Init(); } catch (Exception e) { Log.Write("stats init: " + e.Message); }
        while (true)
        {
            await Task.Delay(1000);
            try
            {
                var s = _stats.Sample(); // sayaçlar düzenli örneklenmeli, istemci olmasa da
                if (s == null) continue;
                _lastStats = J(s);
                if (AnyClients()) Broadcast(_lastStats);
            }
            catch (Exception e) { Log.Write("stats: " + e.Message); }
        }
    }

    async Task AudioLoop()
    {
        int idle = 0;
        while (true)
        {
            await Task.Delay(_audioDirty ? 60 : 400);
            if (!AnyClients() && !UiWatching) { if (++idle < 10) continue; }
            idle = 0;
            try
            {
                _audioDirty = false;
                var json = J(_audio.Snapshot());
                if (json == _lastAudio) continue;
                _lastAudio = json;
                Broadcast(json);
            }
            catch (Exception e) { Log.Write("audio: " + e.Message); }
        }
    }

    async Task MediaLoop()
    {
        while (true)
        {
            await Task.Delay(1000);
            if (!AnyClients() && !UiWatching) continue;
            try
            {
                var json = J(await _media.Poll());
                if (_media.ArtKey != _lastArtKey)
                {
                    _lastArtKey = _media.ArtKey;
                    _lastArtMsg = J(new { t = "art", key = _media.ArtKey, jpg = _media.ArtBase64 ?? "" });
                    Broadcast(_lastArtMsg);
                }
                if (json == _lastMedia) continue;
                _lastMedia = json;
                Broadcast(json);
            }
            catch (Exception e) { Log.Write("media: " + e.Message); }
        }
    }

    volatile bool _displaysDirty;

    /// <summary>Ekran listesi ve çözünürlükler: değiştikçe (ekran takılıp çıkınca, çözünürlük değişince) yayınlanır.</summary>
    async Task DisplayLoop()
    {
        while (true)
        {
            for (int i = 0; i < 30 && !_displaysDirty; i++) await Task.Delay(100);
            // Mod değişikliği birkaç yüz ms sürebilir; hemen ve biraz sonra yeniden bakılır.
            bool again = _displaysDirty;
            _displaysDirty = false;
            if (!AnyClients()) continue;
            try
            {
                if (again) await Task.Delay(400);
                var json = J(DisplayService.Snapshot());
                if (json == _lastDisplays) continue;
                _lastDisplays = json;
                Broadcast(json);
            }
            catch (Exception e) { Log.Write("displays: " + e.Message); }
        }
    }

    async Task ProcsLoop()
    {
        while (true)
        {
            await Task.Delay(2000);
            if (!AnyClients() && !UiWatchingProcs) continue;
            try
            {
                _lastProcs = J(_procs.Sample());
                Broadcast(_lastProcs);
            }
            catch (Exception e) { Log.Write("procs: " + e.Message); }
        }
    }

    async Task WeatherLoop()
    {
        while (true)
        {
            try
            {
                _weatherDirty = false;
                if (await _weather.Refresh())
                {
                    Broadcast(_weather.Last);
                    WeatherChanged?.Invoke();
                }
            }
            catch (Exception e) { Log.Write("weather loop: " + e.Message); }
            for (int i = 0; i < 60 && !_weatherDirty; i++) await Task.Delay(1000);
        }
    }

    /// <summary>Wi-Fi'de telefonun PC'yi kendiliğinden bulması için UDP yanıtlayıcı.</summary>
    async Task DiscoveryLoop()
    {
        try
        {
            using var udp = new UdpClient(new IPEndPoint(IPAddress.Any, DiscoveryPort));
            while (true)
            {
                var r = await udp.ReceiveAsync();
                // "PCDECK?" eski (yeniden adlandırma öncesi) telefon sürümlerinin sorgusudur.
                var q = Encoding.UTF8.GetString(r.Buffer);
                if (q.StartsWith("WEBIDECK?") || q.StartsWith("PCDECK?"))
                {
                    var reply = Encoding.UTF8.GetBytes(J(new { name = Environment.MachineName, port = _cfg.Port }));
                    await udp.SendAsync(reply, reply.Length, r.RemoteEndPoint);
                }
            }
        }
        catch (Exception e) { Log.Write("discovery: " + e.Message); }
    }
}
