using System.Diagnostics;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace WebiDeck;

/// <summary>İşlemci, RAM, GPU, disk ve ağ ölçümleri.</summary>
sealed class StatsService : IDisposable
{
    readonly string _cpuName;
    string _gpuName = "";
    long _gpuMemTotal;

    PerformanceCounter? _cpuTotal;
    List<PerformanceCounter> _cpuCores = new();
    PerformanceCounter? _diskRead, _diskWrite;
    PerformanceCounterCategory? _gpuEngine, _gpuMem;
    Dictionary<string, CounterSample> _gpuPrev = new();
    List<PerformanceCounter> _thermal = new();
    string _thermalCounter = "";

    Process? _nvidia;
    volatile string? _nvidiaLine;

    long _prevIdle, _prevKernel, _prevUser;
    readonly Dictionary<string, (long rx, long tx)> _netPrev = new();
    DateTime _netPrevTime = DateTime.MinValue;
    bool _ready;

    public StatsService()
    {
        _cpuName = (Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0",
            "ProcessorNameString", null) as string ?? "İşlemci").Trim();
    }

    /// <summary>Sayaçları hazırlar (yavaş olabilir, arka planda çağrılır).</summary>
    public void Init()
    {
        Try(() =>
        {
            _cpuTotal = new PerformanceCounter("Processor Information", "% Processor Utility", "_Total");
            _cpuTotal.NextValue();
            var cat = new PerformanceCounterCategory("Processor Information");
            var names = cat.GetInstanceNames().Where(n => !n.Contains("_Total")).OrderBy(CoreOrder).ToList();
            foreach (var n in names)
            {
                var pc = new PerformanceCounter("Processor Information", "% Processor Utility", n);
                pc.NextValue();
                _cpuCores.Add(pc);
            }
        }, "cpu counters");

        Try(() =>
        {
            _diskRead = new PerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", "_Total");
            _diskWrite = new PerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", "_Total");
            _diskRead.NextValue(); _diskWrite.NextValue();
        }, "disk counters");

        Try(() =>
        {
            if (PerformanceCounterCategory.Exists("GPU Engine")) _gpuEngine = new PerformanceCounterCategory("GPU Engine");
            if (PerformanceCounterCategory.Exists("GPU Adapter Memory")) _gpuMem = new PerformanceCounterCategory("GPU Adapter Memory");
        }, "gpu counters");

        Try(() =>
        {
            const string catName = "Thermal Zone Information";
            if (!PerformanceCounterCategory.Exists(catName)) return;
            var cat = new PerformanceCounterCategory(catName);
            _thermalCounter = cat.CounterExists("High Precision Temperature") ? "High Precision Temperature" : "Temperature";
            foreach (var n in cat.GetInstanceNames())
                _thermal.Add(new PerformanceCounter(catName, _thermalCounter, n));
        }, "thermal counters");

        Try(ReadGpuRegistry, "gpu registry");
        Try(StartNvidiaSmi, "nvidia-smi");
        GetSystemTimes(out var i, out var k, out var u);
        _prevIdle = i; _prevKernel = k; _prevUser = u;
        _ready = true;
    }

    static (int, int) CoreOrder(string name)
    {
        var p = name.Split(',');
        return p.Length == 2 && int.TryParse(p[0], out var a) && int.TryParse(p[1], out var b) ? (a, b) : (0, 0);
    }

    static void Try(Action a, string what)
    {
        try { a(); } catch (Exception e) { Log.Write($"{what}: {e.Message}"); }
    }

    void ReadGpuRegistry()
    {
        using var cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
        if (cls == null) return;
        foreach (var sub in cls.GetSubKeyNames())
        {
            if (sub.Length != 4) continue;
            try
            {
                using var k = cls.OpenSubKey(sub);
                var name = k?.GetValue("DriverDesc") as string;
                if (string.IsNullOrEmpty(name)) continue;
                long mem = 0;
                var q = k!.GetValue("HardwareInformation.qwMemorySize");
                if (q is long l) mem = l;
                else if (q is byte[] b && b.Length >= 8) mem = BitConverter.ToInt64(b, 0);
                else if (k.GetValue("HardwareInformation.MemorySize") is int i32) mem = (uint)i32;
                else if (k.GetValue("HardwareInformation.MemorySize") is byte[] b4 && b4.Length >= 4) mem = BitConverter.ToUInt32(b4, 0);
                if (_gpuName == "" || mem > _gpuMemTotal) { _gpuName = name; _gpuMemTotal = mem; }
            }
            catch { }
        }
    }

    void StartNvidiaSmi()
    {
        var exe = Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe");
        if (!File.Exists(exe)) return;
        var psi = new ProcessStartInfo(exe,
            "--query-gpu=name,utilization.gpu,memory.used,memory.total,temperature.gpu --format=csv,noheader,nounits -i 0 -l 1")
        {
            UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true,
        };
        _nvidia = Process.Start(psi);
        if (_nvidia == null) return;
        _nvidia.OutputDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) _nvidiaLine = e.Data; };
        _nvidia.BeginOutputReadLine();
    }

    public object? Sample()
    {
        if (!_ready) return null;

        // --- CPU
        float cpu = 0;
        var cores = new List<float>();
        GetSystemTimes(out var idle, out var kernel, out var user);
        long dIdle = idle - _prevIdle, dTotal = (kernel - _prevKernel) + (user - _prevUser);
        float basic = dTotal > 0 ? (1f - (float)dIdle / dTotal) * 100f : 0f;
        _prevIdle = idle; _prevKernel = kernel; _prevUser = user;
        try
        {
            cpu = _cpuTotal != null ? _cpuTotal.NextValue() : basic;
            foreach (var c in _cpuCores) cores.Add(Clamp(c.NextValue()));
        }
        catch { cpu = basic; }
        cpu = Clamp(cpu);

        float? cpuTemp = null;
        try
        {
            float max = 0;
            foreach (var t in _thermal)
            {
                var v = t.NextValue();
                var c = _thermalCounter.StartsWith("High") ? v / 10f - 273.15f : v - 273.15f;
                if (c > max) max = c;
            }
            if (max > 15 && max < 115) cpuTemp = MathF.Round(max);
        }
        catch { }

        // --- RAM
        var ms = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        GlobalMemoryStatusEx(ref ms);

        // --- GPU
        object? gpu = SampleGpu();

        // --- Diskler
        var disks = new List<object>();
        try
        {
            foreach (var d in DriveInfo.GetDrives())
            {
                if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                disks.Add(new { name = d.Name.TrimEnd('\\'), label = d.VolumeLabel, total = d.TotalSize, free = d.TotalFreeSpace });
            }
        }
        catch { }
        float dr = 0, dw = 0;
        try { dr = _diskRead?.NextValue() ?? 0; dw = _diskWrite?.NextValue() ?? 0; } catch { }

        // --- Ağ
        var net = SampleNet();

        return new
        {
            t = "stats",
            host = Environment.MachineName,
            uptime = Environment.TickCount64 / 1000,
            cpu = new { name = _cpuName, usage = cpu, cores, threads = Environment.ProcessorCount, temp = cpuTemp },
            gpu,
            ram = new { used = (long)(ms.ullTotalPhys - ms.ullAvailPhys), total = (long)ms.ullTotalPhys },
            disks,
            diskIo = new { read = dr, write = dw },
            net,
        };
    }

    object? SampleGpu()
    {
        // NVIDIA varsa en doğru veri nvidia-smi'den gelir.
        var line = _nvidiaLine;
        if (line != null)
        {
            var p = line.Split(',').Select(s => s.Trim()).ToArray();
            if (p.Length >= 5)
            {
                float F(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
                return new
                {
                    name = p[0], usage = Clamp(F(p[1])),
                    memUsed = (long)(F(p[2]) * 1024 * 1024), memTotal = (long)(F(p[3]) * 1024 * 1024),
                    temp = (float?)F(p[4]),
                };
            }
        }

        if (_gpuEngine == null) return null;
        float usage = 0;
        long memUsed = 0;
        try
        {
            var data = _gpuEngine.ReadCategory();
            if (data.Contains("Utilization Percentage"))
            {
                var cur = new Dictionary<string, CounterSample>();
                var sums = new Dictionary<string, float>();
                foreach (InstanceData inst in data["Utilization Percentage"]!.Values)
                {
                    var n = inst.InstanceName;
                    cur[n] = inst.Sample;
                    if (!_gpuPrev.TryGetValue(n, out var prev)) continue;
                    var v = CounterSample.Calculate(prev, inst.Sample);
                    if (float.IsNaN(v) || v <= 0) continue;
                    int li = n.IndexOf("luid_", StringComparison.Ordinal), ei = n.IndexOf("engtype_", StringComparison.Ordinal);
                    int pi = n.IndexOf("_eng_", StringComparison.Ordinal);
                    if (li < 0 || ei < 0) continue;
                    var key = n.Substring(li, (pi > li ? pi : ei) - li) + "|" + n.Substring(ei);
                    sums[key] = sums.GetValueOrDefault(key) + v;
                }
                _gpuPrev = cur;
                if (sums.Count > 0) usage = Clamp(sums.Values.Max());
            }
            if (_gpuMem != null)
            {
                var md = _gpuMem.ReadCategory();
                if (md.Contains("Dedicated Usage"))
                    foreach (InstanceData inst in md["Dedicated Usage"]!.Values)
                        memUsed = Math.Max(memUsed, inst.RawValue);
            }
        }
        catch { return null; }
        return new
        {
            name = _gpuName == "" ? "GPU" : _gpuName, usage, memUsed,
            memTotal = Math.Max(_gpuMemTotal, 0), temp = (float?)null,
        };
    }

    object SampleNet()
    {
        double down = 0, up = 0;
        string ip = "", name = "", type = "";
        try
        {
            var now = DateTime.UtcNow;
            double dt = (now - _netPrevTime).TotalSeconds;
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                var props = ni.GetIPProperties();
                if (props.GatewayAddresses.Count == 0) continue;
                var st = ni.GetIPStatistics();
                long rx = st.BytesReceived, tx = st.BytesSent;
                if (_netPrev.TryGetValue(ni.Id, out var prev) && dt > 0.1 && dt < 10)
                {
                    down += Math.Max(0, rx - prev.rx) / dt;
                    up += Math.Max(0, tx - prev.tx) / dt;
                }
                _netPrev[ni.Id] = (rx, tx);
                if (ip == "")
                {
                    var addr = props.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork);
                    if (addr != null)
                    {
                        ip = addr.Address.ToString();
                        name = ni.Name;
                        type = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "wifi" : "ethernet";
                    }
                }
            }
            _netPrevTime = now;
        }
        catch { }
        return new { down, up, ip, name, type };
    }

    static float Clamp(float v) => float.IsNaN(v) ? 0 : Math.Clamp(v, 0f, 100f);

    public void Dispose()
    {
        try { if (_nvidia is { HasExited: false }) _nvidia.Kill(); } catch { }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
}
