using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace WebiDeck;

/// <summary>
/// Çalışan uygulamaların kaynak kullanımı: işlemci, bellek, ekran kartı ve G/Ç (disk + ağ) hızı.
/// Aynı adlı süreçler (ör. bir tarayıcının onlarca süreci) tek satırda toplanır.
/// </summary>
sealed class ProcessService
{
    sealed class Prev
    {
        public long Cpu, Io;
    }

    readonly Dictionary<long, Prev> _prev = new();
    readonly Dictionary<long, string> _paths = new();
    readonly Dictionary<string, string> _titles = new(StringComparer.OrdinalIgnoreCase);
    PerformanceCounterCategory? _gpuEngine;
    Dictionary<string, CounterSample> _gpuPrev = new();
    bool _gpuTried;
    long _prevTicks;

    sealed class Agg
    {
        public string Name = "", Path = "";
        public int Count;
        public double Cpu, Gpu, Io;
        public long Ram;
    }

    /// <summary>Telefona ve PC penceresine giden "procs" mesajı. İlk çağrı yalnızca ölçüm başlatır.</summary>
    public object Sample()
    {
        long now = Stopwatch.GetTimestamp();
        double dt = _prevTicks == 0 ? 0 : (now - _prevTicks) / (double)Stopwatch.Frequency;
        _prevTicks = now;
        int cores = Environment.ProcessorCount;
        var gpu = SampleGpu();
        var groups = new Dictionary<string, Agg>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<long>();

        foreach (var p in Snapshot())
        {
            if (p.Pid == 0) continue; // Boşta süreci
            seen.Add(p.Pid);
            double cpu = 0, io = 0;
            if (_prev.TryGetValue(p.Pid, out var prev) && dt > 0.2)
            {
                // 100 ns birimli süre farkı; bütün çekirdeklere bölünür (Görev Yöneticisi'ndeki gibi).
                cpu = Math.Max(0, p.CpuTime - prev.Cpu) / (dt * 1e7 * cores) * 100.0;
                io = Math.Max(0, p.IoBytes - prev.Io) / dt;
            }
            else prev = _prev[p.Pid] = new Prev();
            prev.Cpu = p.CpuTime;
            prev.Io = p.IoBytes;

            string name = p.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? p.Name[..^4] : p.Name;
            if (name.Length == 0) name = p.Pid == 4 ? "System" : "pid " + p.Pid;
            if (!groups.TryGetValue(name, out var g)) groups[name] = g = new Agg { Name = name };
            g.Count++;
            g.Cpu += cpu;
            g.Io += io;
            g.Ram += p.PrivateWorkingSet;
            if (gpu.TryGetValue(p.Pid, out var gv)) g.Gpu += gv;
            if (g.Path.Length == 0) g.Path = PathOf(p.Pid);
        }
        foreach (var gone in _prev.Keys.Where(k => !seen.Contains(k)).ToList())
        {
            _prev.Remove(gone);
            _paths.Remove(gone);
        }

        // En çok kaynak kullananlar: her ölçütün ilk sıraları birleştirilir ki hangisine göre sıralanırsa sıralansın liste dolu olsun.
        var all = groups.Values.ToList();
        var pick = new HashSet<Agg>();
        foreach (var a in all.OrderByDescending(a => a.Cpu).Take(25)) pick.Add(a);
        foreach (var a in all.OrderByDescending(a => a.Ram).Take(25)) pick.Add(a);
        foreach (var a in all.OrderByDescending(a => a.Gpu).Take(8)) if (a.Gpu > 0.5) pick.Add(a);
        foreach (var a in all.OrderByDescending(a => a.Io).Take(8)) if (a.Io > 1024) pick.Add(a);

        return new
        {
            t = "procs",
            total = all.Sum(a => a.Count),
            list = pick.OrderByDescending(a => a.Cpu).ThenByDescending(a => a.Ram).Select(a => new
            {
                name = Title(a), icon = a.Path, count = a.Count,
                cpu = Math.Round(Math.Min(100, a.Cpu), 1), ram = a.Ram, gpu = Math.Round(Math.Min(100, a.Gpu), 1), io = Math.Round(a.Io),
            }).ToList(),
        };
    }

    /// <summary>Dosyanın açıklaması ("Google Chrome") varsa o, yoksa süreç adı.</summary>
    string Title(Agg a)
    {
        if (a.Path.Length == 0) return a.Name;
        if (_titles.TryGetValue(a.Path, out var t)) return t;
        string title = a.Name;
        try
        {
            var d = FileVersionInfo.GetVersionInfo(a.Path).FileDescription;
            if (!string.IsNullOrWhiteSpace(d) && d.Length <= 40) title = d.Trim();
        }
        catch { }
        if (_titles.Count > 600) _titles.Clear();
        return _titles[a.Path] = title;
    }

    string PathOf(long pid)
    {
        if (_paths.TryGetValue(pid, out var cached)) return cached;
        string path = "";
        var h = OpenProcess(0x1000 /* QUERY_LIMITED_INFORMATION */, false, (uint)pid);
        if (h != IntPtr.Zero)
        {
            try
            {
                var sb = new StringBuilder(1024);
                int len = sb.Capacity;
                if (QueryFullProcessImageName(h, 0, sb, ref len)) path = sb.ToString(0, len);
            }
            finally { CloseHandle(h); }
        }
        return _paths[pid] = path;
    }

    /// <summary>Süreç başına ekran kartı kullanımı (%): motor türleri arasından en yüksek olanı.</summary>
    Dictionary<long, double> SampleGpu()
    {
        var result = new Dictionary<long, double>();
        try
        {
            if (!_gpuTried)
            {
                _gpuTried = true;
                if (PerformanceCounterCategory.Exists("GPU Engine")) _gpuEngine = new PerformanceCounterCategory("GPU Engine");
            }
            if (_gpuEngine == null) return result;
            var data = _gpuEngine.ReadCategory();
            if (!data.Contains("Utilization Percentage")) return result;
            var cur = new Dictionary<string, CounterSample>();
            var perEngine = new Dictionary<(long pid, string engine), double>();
            foreach (InstanceData inst in data["Utilization Percentage"]!.Values)
            {
                var n = inst.InstanceName; // pid_1234_luid_..._phys_0_eng_0_engtype_3D
                cur[n] = inst.Sample;
                if (!_gpuPrev.TryGetValue(n, out var prev)) continue;
                var v = CounterSample.Calculate(prev, inst.Sample);
                if (float.IsNaN(v) || v <= 0) continue;
                if (!n.StartsWith("pid_", StringComparison.Ordinal)) continue;
                int end = n.IndexOf('_', 4), et = n.IndexOf("engtype_", StringComparison.Ordinal);
                if (end < 0 || !long.TryParse(n.AsSpan(4, end - 4), out var pid)) continue;
                var key = (pid, et >= 0 ? n[et..] : "");
                perEngine[key] = perEngine.GetValueOrDefault(key) + v;
            }
            _gpuPrev = cur;
            foreach (var (key, v) in perEngine)
                if (!result.TryGetValue(key.pid, out var old) || v > old) result[key.pid] = v;
        }
        catch (Exception e) { Log.Write("proc gpu: " + e.Message); _gpuEngine = null; }
        return result;
    }

    // --- Süreç listesi: tek sistem çağrısıyla, süreçleri açmadan (yetki gerektirmez)

    readonly record struct Info(long Pid, string Name, long CpuTime, long PrivateWorkingSet, long IoBytes);

    IntPtr _buf;
    int _bufSize = 1 << 20;

    List<Info> Snapshot()
    {
        var list = new List<Info>(256);
        try
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                if (_buf == IntPtr.Zero) _buf = Marshal.AllocHGlobal(_bufSize);
                int status = NtQuerySystemInformation(5 /* SystemProcessInformation */, _buf, _bufSize, out int needed);
                if (status == 0) break;
                Marshal.FreeHGlobal(_buf);
                _buf = IntPtr.Zero;
                if (status != unchecked((int)0xC0000004) /* STATUS_INFO_LENGTH_MISMATCH */) return list;
                _bufSize = Math.Max(_bufSize * 2, needed + (1 << 16));
            }
            if (_buf == IntPtr.Zero) return list;

            // SYSTEM_PROCESS_INFORMATION (x64) alan konumları
            long offset = 0;
            while (true)
            {
                IntPtr e = _buf + (nint)offset;
                int next = Marshal.ReadInt32(e, 0);
                long privateWs = Marshal.ReadInt64(e, 8);
                long user = Marshal.ReadInt64(e, 40), kernel = Marshal.ReadInt64(e, 48);
                int nameLen = (ushort)Marshal.ReadInt16(e, 56);
                IntPtr namePtr = Marshal.ReadIntPtr(e, 64);
                long pid = Marshal.ReadInt64(e, 80);
                long io = Marshal.ReadInt64(e, 232) + Marshal.ReadInt64(e, 240) + Marshal.ReadInt64(e, 248);
                string name = namePtr != IntPtr.Zero && nameLen > 0 ? Marshal.PtrToStringUni(namePtr, nameLen / 2) ?? "" : "";
                list.Add(new Info(pid, name, user + kernel, privateWs, io));
                if (next == 0) break;
                offset += next;
            }
        }
        catch (Exception e) { Log.Write("proc list: " + e.Message); }
        return list;
    }

    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int cls, IntPtr buffer, int length, out int returned);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder name, ref int size);
}
