using System.Runtime.InteropServices;

namespace WebiDeck;

/// <summary>
/// Ekranlar ve çözünürlükleri: bağlı her ekranın o anki modu ve Windows'un (sürücünün) o ekran için
/// bildirdiği çözünürlükler. Çözünürlük değişikliği kalıcıdır (Ayarlar'dan yapılmış gibi).
/// </summary>
static class DisplayService
{
    public sealed record Mode(int w, int h);
    public sealed record Display(string id, string name, bool primary, int w, int h, int hz, List<Mode> modes);

    /// <summary>Masaüstüne bağlı ekranlar, birincil ekran başta.</summary>
    public static List<Display> List()
    {
        var list = new List<Display>();
        var adapter = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
        for (uint i = 0; EnumDisplayDevices(null, i, ref adapter, 0); i++, adapter = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() })
        {
            const int Attached = 0x1, Primary = 0x4, Mirroring = 0x8;
            if ((adapter.StateFlags & Attached) == 0 || (adapter.StateFlags & Mirroring) != 0) continue;
            var cur = NewMode();
            if (!EnumDisplaySettings(adapter.DeviceName, -1 /* ENUM_CURRENT_SETTINGS */, ref cur)) continue;

            // Aynı çözünürlük farklı yenileme hızı ve renk derinlikleriyle tekrar tekrar gelir: tekilleştirilir.
            var modes = new HashSet<(int, int)>();
            var dm = NewMode();
            for (int m = 0; EnumDisplaySettings(adapter.DeviceName, m, ref dm); m++, dm = NewMode())
                if (dm.dmBitsPerPel >= 32 && dm.dmPelsWidth >= 800 && dm.dmPelsHeight >= 600) modes.Add((dm.dmPelsWidth, dm.dmPelsHeight));
            modes.Add((cur.dmPelsWidth, cur.dmPelsHeight));

            var monitor = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
            string name = EnumDisplayDevices(adapter.DeviceName, 0, ref monitor, 0) ? monitor.DeviceString.Trim() : "";
            list.Add(new Display(adapter.DeviceName, name, (adapter.StateFlags & Primary) != 0,
                cur.dmPelsWidth, cur.dmPelsHeight, cur.dmDisplayFrequency,
                modes.OrderByDescending(x => (long)x.Item1 * x.Item2).ThenByDescending(x => x.Item1).Select(x => new Mode(x.Item1, x.Item2)).ToList()));
        }
        list = list.OrderByDescending(d => d.primary).ToList();
        // "Generic PnP Monitor" gibi ayırt etmeyen adlar yerine sıra numarası.
        for (int i = 0; i < list.Count; i++)
        {
            var d = list[i];
            bool generic = d.name.Length == 0 || d.name.Contains("Generic", StringComparison.OrdinalIgnoreCase) ||
                           d.name.Contains("PnP", StringComparison.OrdinalIgnoreCase) || list.Count(o => o.name == d.name) > 1;
            if (generic) list[i] = d with { name = $"Ekran {i + 1}" };
        }
        return list;
    }

    public static object Snapshot() => new { t = "displays", list = List() };

    /// <summary>Ekranın çözünürlüğünü değiştirir. id boşsa birincil ekran. Başarılıysa null, değilse hata metni döner.</summary>
    public static string? Set(string id, int w, int h)
    {
        var displays = List();
        var d = id.Length == 0 ? displays.FirstOrDefault(x => x.primary) : displays.FirstOrDefault(x => x.id == id);
        if (d == null) return "Ekran bağlı değil";
        if (!d.modes.Contains(new Mode(w, h))) return $"{d.name} {w}×{h} çözünürlüğünü desteklemiyor";
        if (d.w == w && d.h == h) return null;

        // Yenileme hızı: mümkünse şimdiki, değilse o çözünürlükteki en yükseği.
        int hz = 0;
        var dm = NewMode();
        for (int m = 0; EnumDisplaySettings(d.id, m, ref dm); m++, dm = NewMode())
        {
            if (dm.dmPelsWidth != w || dm.dmPelsHeight != h || dm.dmBitsPerPel < 32) continue;
            if (dm.dmDisplayFrequency == d.hz) { hz = d.hz; break; }
            hz = Math.Max(hz, dm.dmDisplayFrequency);
        }

        var cur = NewMode();
        if (!EnumDisplaySettings(d.id, -1, ref cur)) return "Ekran ayarı okunamadı";
        cur.dmPelsWidth = w;
        cur.dmPelsHeight = h;
        cur.dmFields = 0x80000 /* DM_PELSWIDTH */ | 0x100000 /* DM_PELSHEIGHT */;
        if (hz > 0)
        {
            cur.dmDisplayFrequency = hz;
            cur.dmFields |= 0x400000; // DM_DISPLAYFREQUENCY
        }
        int test = ChangeDisplaySettingsEx(d.id, ref cur, IntPtr.Zero, 0x2 /* CDS_TEST */, IntPtr.Zero);
        if (test != 0) return $"Windows bu çözünürlüğü kabul etmedi ({test})";
        int r = ChangeDisplaySettingsEx(d.id, ref cur, IntPtr.Zero, 0x1 /* CDS_UPDATEREGISTRY */, IntPtr.Zero);
        return r == 0 ? null : r == 1 ? "Değişiklik için yeniden başlatma gerekiyor" : $"Çözünürlük değiştirilemedi ({r})";
    }

    static DEVMODE NewMode() => new() { dmSize = (short)Marshal.SizeOf<DEVMODE>() };

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields;
        public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplayDevices(string? device, uint index, ref DISPLAY_DEVICE dd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplaySettings(string? device, int mode, ref DEVMODE dm);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int ChangeDisplaySettingsEx(string? device, ref DEVMODE dm, IntPtr hwnd, int flags, IntPtr lParam);
}
