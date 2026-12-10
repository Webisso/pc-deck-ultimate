using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace WebiDeck;

/// <summary>Uygulama simgeleri ve Başlat menüsü uygulama listesi.</summary>
static class Shell
{
    static readonly ConcurrentDictionary<string, string> IconCache = new(StringComparer.OrdinalIgnoreCase);
    public sealed record AppInfo(string name, string path);

    static List<AppInfo>? _apps;
    static DateTime _appsAt;

    /// <summary>Dosya yolu veya "shell:AppsFolder\..." için 128px PNG (base64). Bulunamazsa boş.</summary>
    public static string IconPng(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        if (IconCache.TryGetValue(path, out var cached)) return cached;
        string result = "";
        // Web adresi: Windows "http…" için boş sayfa simgesi verir; sitenin kendi simgesi indirilir.
        bool explicitUrl = path.TrimStart().StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                           path.TrimStart().StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        var web = explicitUrl ? Favicon.AsWebAddress(path) : null;
        if (!explicitUrl)
        {
            try { result = Extract(path, 128); }
            catch (Exception e) { Log.Write($"icon {path}: {e.Message}"); }
            // "youtube.com" gibi yalın bir alan adı: dosya olarak bulunamadıysa site olarak denenir.
            if (result == "" && !File.Exists(path) && !Directory.Exists(path)) web = Favicon.AsWebAddress(path);
        }
        if (web != null)
        {
            if (WebFailed.TryGetValue(path, out var at) && DateTime.UtcNow - at < TimeSpan.FromMinutes(2)) return "";
            result = Favicon.Png(web);
            // Site o an açılamamış olabilir: başarısızlık kalıcı saklanmaz, kısa süre sonra yeniden denenir.
            if (result == "")
            {
                if (WebFailed.Count > 400) WebFailed.Clear();
                WebFailed[path] = DateTime.UtcNow;
                return "";
            }
        }
        if (IconCache.Count > 400) IconCache.Clear();
        IconCache[path] = result;
        return result;
    }

    static readonly ConcurrentDictionary<string, DateTime> WebFailed = new(StringComparer.OrdinalIgnoreCase);

    static string Extract(string path, int size)
    {
        var iid = typeof(IShellItemImageFactory).GUID;
        int hr = SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out var factory);
        if (hr != 0 || factory == null) return "";
        IntPtr hbm = IntPtr.Zero;
        try
        {
            hr = factory.GetImage(new SIZE { cx = size, cy = size }, 0x4 /* ICONONLY */, out hbm);
            if (hr != 0 || hbm == IntPtr.Zero) return "";
            GetObject(hbm, Marshal.SizeOf<BITMAP>(), out BITMAP bm);
            int w = bm.bmWidth, h = Math.Abs(bm.bmHeight);
            if (w <= 0 || h <= 0) return "";

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            try
            {
                var bi = new BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
                var dc = GetDC(IntPtr.Zero);
                GetDIBits(dc, hbm, 0, (uint)h, data.Scan0, ref bi, 0);
                ReleaseDC(IntPtr.Zero, dc);

                // Alfa kanalı olmayan eski simgeler tamamen saydam görünmesin.
                unsafe
                {
                    byte* p = (byte*)data.Scan0;
                    int n = w * h;
                    bool anyAlpha = false;
                    for (int i = 0; i < n; i++) if (p[i * 4 + 3] != 0) { anyAlpha = true; break; }
                    if (!anyAlpha) for (int i = 0; i < n; i++) p[i * 4 + 3] = 255;
                }
            }
            finally { bmp.UnlockBits(data); }

            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Png);
            return Convert.ToBase64String(ms.ToArray());
        }
        finally
        {
            if (hbm != IntPtr.Zero) DeleteObject(hbm);
            Marshal.ReleaseComObject(factory);
        }
    }

    /// <summary>Başlat menüsündeki uygulamalar (klasik + Store). "path" doğrudan açılabilir ve simgesi alınabilir.</summary>
    public static List<AppInfo> Apps()
    {
        if (_apps != null && DateTime.UtcNow - _appsAt < TimeSpan.FromMinutes(2)) return _apps;
        var list = new List<AppInfo>();
        try
        {
            var psi = new ProcessStartInfo("powershell.exe",
                "-NoProfile -NonInteractive -Command \"[Console]::OutputEncoding=[Text.Encoding]::UTF8; Get-StartApps | Sort-Object Name | ConvertTo-Json -Compress\"")
            {
                UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            using var p = Process.Start(psi)!;
            string json = p.StandardOutput.ReadToEnd();
            p.WaitForExit(15000);
            using var doc = JsonDocument.Parse(json);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            IEnumerable<JsonElement> items = doc.RootElement.ValueKind == JsonValueKind.Array
                ? doc.RootElement.EnumerateArray() : new[] { doc.RootElement };
            foreach (var e in items)
            {
                string name = e.GetProperty("Name").GetString() ?? "", id = e.GetProperty("AppID").GetString() ?? "";
                if (name == "" || id == "" || !seen.Add(id)) continue;
                if (id.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
                list.Add(new AppInfo(name, @"shell:AppsFolder\" + id));
            }
        }
        catch (Exception e) { Log.Write("apps: " + e.Message); }
        if (list.Count > 0) { _apps = list; _appsAt = DateTime.UtcNow; }
        return list;
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr phbm);
    }

    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }

    [StructLayout(LayoutKind.Sequential)]
    struct BITMAP
    {
        public int bmType, bmWidth, bmHeight, bmWidthBytes;
        public ushort bmPlanes, bmBitsPixel;
        public IntPtr bmBits;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth, biHeight;
        public ushort biPlanes, biBitCount;
        public uint biCompression, biSizeImage;
        public int biXPelsPerMeter, biYPelsPerMeter;
        public uint biClrUsed, biClrImportant;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory? ppv);
    [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int c, out BITMAP bm);
    [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr hdc, IntPtr hbm, uint start, uint lines, IntPtr bits, ref BITMAPINFOHEADER bi, uint usage);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
}
