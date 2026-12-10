using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace WebiDeck;

/// <summary>Ses aygıtları, ana ses, mikrofon ve uygulama bazlı ses mikseri.</summary>
sealed class AudioService
{
    readonly object _gate = new();
    readonly MMDeviceEnumerator _enum = new();
    readonly Dictionary<uint, (string key, string name, string path)> _procCache = new();

    public object Snapshot()
    {
        lock (_gate)
        {
            var sessions = new Dictionary<string, SessionAgg>();
            var outState = Endpoint(DataFlow.Render, sessions);
            var inState = Endpoint(DataFlow.Capture, null);
            return new
            {
                t = "audio",
                @out = outState,
                @in = inState,
                sessions = sessions.Values
                    .OrderByDescending(s => s.id == "system").ThenBy(s => s.name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(s => new { s.id, s.name, s.icon, s.vol, s.mute, s.active }).ToList(),
            };
        }
    }

    sealed class SessionAgg
    {
        public string id = "", name = "", icon = "";
        public float vol;
        public bool mute, active;
    }

    object Endpoint(DataFlow flow, Dictionary<string, SessionAgg>? sessions)
    {
        var devices = new List<object>();
        string defId = "";
        float vol = 0;
        bool mute = false;
        try
        {
            if (_enum.HasDefaultAudioEndpoint(flow, Role.Multimedia))
            {
                using var def = _enum.GetDefaultAudioEndpoint(flow, Role.Multimedia);
                defId = def.ID;
                vol = def.AudioEndpointVolume.MasterVolumeLevelScalar;
                mute = def.AudioEndpointVolume.Mute;
            }
            foreach (var d in _enum.EnumerateAudioEndPoints(flow, DeviceState.Active))
            {
                try
                {
                    devices.Add(new { id = d.ID, name = d.FriendlyName, def = d.ID == defId });
                    if (sessions != null) CollectSessions(d, sessions);
                }
                catch { }
                finally { d.Dispose(); }
            }
        }
        catch (Exception e) { Log.Write("audio endpoint: " + e.Message); }
        return new { devices, vol, mute, defId };
    }

    void CollectSessions(MMDevice dev, Dictionary<string, SessionAgg> into)
    {
        var mgr = dev.AudioSessionManager;
        mgr.RefreshSessions();
        var list = mgr.Sessions;
        if (list == null) return;
        for (int i = 0; i < list.Count; i++)
        {
            var s = list[i];
            try
            {
                if (s.State == AudioSessionState.AudioSessionStateExpired) continue;
                var info = Describe(s);
                if (info == null) continue;
                var (key, name, path) = info.Value;
                float v = s.SimpleAudioVolume.Volume;
                bool m = s.SimpleAudioVolume.Mute;
                bool active = s.State == AudioSessionState.AudioSessionStateActive;
                if (into.TryGetValue(key, out var agg))
                {
                    agg.vol = Math.Max(agg.vol, v);
                    agg.mute &= m;
                    agg.active |= active;
                }
                else into[key] = new SessionAgg { id = key, name = name, icon = path, vol = v, mute = m, active = active };
            }
            catch { }
        }
    }

    (string key, string name, string path)? Describe(AudioSessionControl s)
    {
        if (s.IsSystemSoundsSession) return ("system", "Sistem Sesleri", "");
        uint pid = s.GetProcessID;
        if (pid == 0) return null;
        if (_procCache.TryGetValue(pid, out var c)) return c;
        string path = ProcessPath(pid);
        string name = "";
        if (path != "")
        {
            try { name = FileVersionInfo.GetVersionInfo(path).FileDescription ?? ""; } catch { }
            if (string.IsNullOrWhiteSpace(name)) name = Path.GetFileNameWithoutExtension(path);
        }
        else
        {
            try { using var p = Process.GetProcessById((int)pid); name = p.ProcessName; } catch { return null; }
        }
        var key = (path != "" ? Path.GetFileName(path) : name).ToLowerInvariant();
        var r = (key, name.Trim(), path);
        if (_procCache.Count > 500) _procCache.Clear();
        _procCache[pid] = r;
        return r;
    }

    static string ProcessPath(uint pid)
    {
        var h = OpenProcess(0x1000 /* QUERY_LIMITED_INFORMATION */, false, pid);
        if (h == IntPtr.Zero) return "";
        try
        {
            var sb = new StringBuilder(1024);
            int len = sb.Capacity;
            return QueryFullProcessImageName(h, 0, sb, ref len) ? sb.ToString(0, len) : "";
        }
        finally { CloseHandle(h); }
    }

    public void SetVolume(string target, string id, float v)
    {
        v = Math.Clamp(v, 0f, 1f);
        lock (_gate)
        {
            try
            {
                if (target == "session") { ForSessions(id, s => s.SimpleAudioVolume.Volume = v); return; }
                var flow = target == "mic" ? DataFlow.Capture : DataFlow.Render;
                if (!_enum.HasDefaultAudioEndpoint(flow, Role.Multimedia)) return;
                using var d = _enum.GetDefaultAudioEndpoint(flow, Role.Multimedia);
                d.AudioEndpointVolume.MasterVolumeLevelScalar = v;
            }
            catch (Exception e) { Log.Write("set volume: " + e.Message); }
        }
    }

    public void SetMute(string target, string id, bool m)
    {
        lock (_gate)
        {
            try
            {
                if (target == "session") { ForSessions(id, s => s.SimpleAudioVolume.Mute = m); return; }
                var flow = target == "mic" ? DataFlow.Capture : DataFlow.Render;
                if (!_enum.HasDefaultAudioEndpoint(flow, Role.Multimedia)) return;
                using var d = _enum.GetDefaultAudioEndpoint(flow, Role.Multimedia);
                d.AudioEndpointVolume.Mute = m;
            }
            catch (Exception e) { Log.Write("set mute: " + e.Message); }
        }
    }

    void ForSessions(string key, Action<AudioSessionControl> act)
    {
        foreach (var d in _enum.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            try
            {
                var mgr = d.AudioSessionManager;
                mgr.RefreshSessions();
                var list = mgr.Sessions;
                for (int i = 0; list != null && i < list.Count; i++)
                {
                    try
                    {
                        var info = Describe(list[i]);
                        if (info != null && info.Value.key == key) act(list[i]);
                    }
                    catch { }
                }
            }
            catch { }
            finally { d.Dispose(); }
        }
    }

    public void SetDefaultDevice(string id)
    {
        lock (_gate)
        {
            try
            {
                var pc = (IPolicyConfig)new PolicyConfigClient();
                try
                {
                    pc.SetDefaultEndpoint(id, 0); // Console
                    pc.SetDefaultEndpoint(id, 1); // Multimedia
                    pc.SetDefaultEndpoint(id, 2); // Communications
                }
                finally { Marshal.ReleaseComObject(pc); }
            }
            catch (Exception e) { Log.Write("set default device: " + e.Message); }
        }
    }

    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder name, ref int size);

    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
    class PolicyConfigClient { }

    // Belgelenmemiş ama Windows 7'den beri kararlı arayüz; yalnızca SetDefaultEndpoint kullanılıyor.
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat(IntPtr a, IntPtr b);
        [PreserveSig] int GetDeviceFormat(IntPtr a, int b, IntPtr c);
        [PreserveSig] int ResetDeviceFormat(IntPtr a);
        [PreserveSig] int SetDeviceFormat(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int GetProcessingPeriod(IntPtr a, int b, IntPtr c, IntPtr d);
        [PreserveSig] int SetProcessingPeriod(IntPtr a, IntPtr b);
        [PreserveSig] int GetShareMode(IntPtr a, IntPtr b);
        [PreserveSig] int SetShareMode(IntPtr a, IntPtr b);
        [PreserveSig] int GetPropertyValue(IntPtr a, int b, IntPtr c, IntPtr d);
        [PreserveSig] int SetPropertyValue(IntPtr a, int b, IntPtr c, IntPtr d);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, int role);
        [PreserveSig] int SetEndpointVisibility(IntPtr a, int b);
    }
}
