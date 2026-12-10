using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace WebiDeck;

/// <summary>
/// Web adresi butonlarının simgesi: sitenin kendi simgesi (favicon) doğrudan siteden alınır.
/// Önce sayfanın bildirdiği simgeler (apple-touch-icon, rel="icon"), sonra /favicon.ico denenir.
/// </summary>
static class Favicon
{
    const int Size = 128, MaxHtml = 512 * 1024, MaxImage = 4 * 1024 * 1024;

    static readonly HttpClient Http = Create();

    static HttpClient Create()
    {
        var http = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All, AllowAutoRedirect = true })
        {
            Timeout = TimeSpan.FromSeconds(8),
        };
        // Bazı siteler tarayıcıya benzemeyen istemcilere simge yerine hata sayfası döndürür.
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36");
        http.DefaultRequestHeaders.Accept.ParseAdd("text/html,image/*,*/*;q=0.8");
        return http;
    }

    static readonly string[] NotDomains = { ".exe", ".lnk", ".bat", ".cmd", ".msi", ".url", ".ps1", ".dll" };

    /// <summary>"https://site.com/yol" ya da yalın "site.com" gibi bir web adresi mi? Öyleyse tam adresi döndürür.</summary>
    public static Uri? AsWebAddress(string text)
    {
        text = text.Trim();
        if (text.Length == 0 || text.Contains(' ') || text.Contains('\\')) return null;
        if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return Uri.TryCreate(text, UriKind.Absolute, out var u) && u.Host.Contains('.') ? u : null;
        if (text.Contains(':') && !Regex.IsMatch(text, @"^[^/:]+:\d+(/|$)")) return null; // shell:, ms-settings:, C:
        string host = text.Split('/')[0];
        if (!Regex.IsMatch(host, @"^[\p{L}\p{N}-]+(\.[\p{L}\p{N}-]+)+(:\d+)?$")) return null;
        string lower = host.ToLowerInvariant();
        if (NotDomains.Any(lower.EndsWith)) return null;
        return Uri.TryCreate("https://" + text, UriKind.Absolute, out var uri) ? uri : null;
    }

    /// <summary>Sitenin simgesi, 128 px PNG (base64). Bulunamazsa boş.</summary>
    public static string Png(Uri page)
    {
        try { return Fetch(page).GetAwaiter().GetResult(); }
        catch (Exception e) { Log.Write($"favicon {page.Host}: {e.Message}"); return ""; }
    }

    static async Task<string> Fetch(Uri page)
    {
        var candidates = new List<Uri>();
        var root = new Uri(page.GetLeftPart(UriPartial.Authority) + "/");
        // Simgeler çoğunlukla ana sayfada bildirilir; verilen adres bir alt sayfa ise o da denenir.
        foreach (var source in page.AbsolutePath.Length > 1 ? new[] { page, root } : new[] { root })
        {
            try
            {
                using var resp = await Http.GetAsync(source, HttpCompletionOption.ResponseHeadersRead);
                if (!resp.IsSuccessStatusCode) continue;
                var final = resp.RequestMessage?.RequestUri ?? source;
                string html = await ReadText(resp, MaxHtml);
                foreach (var c in FromHtml(html, final)) if (!candidates.Contains(c)) candidates.Add(c);
                var ico = new Uri(final, "/favicon.ico");
                if (!candidates.Contains(ico)) candidates.Add(ico);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException) { }
        }
        var fallback = new Uri(root, "favicon.ico");
        if (!candidates.Contains(fallback)) candidates.Add(fallback);

        string best = "";
        int bestSize = 0;
        foreach (var c in candidates.Take(8))
        {
            if (c.Scheme != Uri.UriSchemeHttp && c.Scheme != Uri.UriSchemeHttps) continue;
            try
            {
                using var resp = await Http.GetAsync(c, HttpCompletionOption.ResponseHeadersRead);
                if (!resp.IsSuccessStatusCode || resp.Content.Headers.ContentLength > MaxImage) continue;
                var bytes = await ReadBytes(resp, MaxImage);
                using var bmp = Decode(bytes);
                if (bmp == null || bmp.Width < 16) continue;
                int size = Math.Min(bmp.Width, bmp.Height);
                if (size <= bestSize) continue;
                bestSize = size;
                best = ToPng(bmp);
                if (size >= 96) break; // yeterince net; kalanları indirmeye gerek yok
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or ArgumentException) { }
        }
        return best;
    }

    static async Task<byte[]> ReadBytes(HttpResponseMessage resp, int max)
    {
        await using var s = await resp.Content.ReadAsStreamAsync();
        using var ms = new MemoryStream();
        var buf = new byte[16 * 1024];
        int n;
        while ((n = await s.ReadAsync(buf)) > 0)
        {
            ms.Write(buf, 0, n);
            if (ms.Length > max) break;
        }
        return ms.ToArray();
    }

    static async Task<string> ReadText(HttpResponseMessage resp, int max)
    {
        var bytes = await ReadBytes(resp, max);
        return Encoding.UTF8.GetString(bytes, 0, Math.Min(bytes.Length, max));
    }

    /// <summary>Sayfadaki simge bağlantıları, en iyisi başta: büyük ve PNG olanlar önce, SVG hariç.</summary>
    static List<Uri> FromHtml(string html, Uri baseUri)
    {
        var found = new List<(Uri uri, int score)>();
        foreach (Match tag in Regex.Matches(html, @"<link\b[^>]*>", RegexOptions.IgnoreCase))
        {
            string rel = Attr(tag.Value, "rel").ToLowerInvariant(), href = WebUtility.HtmlDecode(Attr(tag.Value, "href")).Trim();
            if (href.Length == 0 || !rel.Contains("icon") || rel.Contains("mask-icon")) continue;
            if (href.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) continue;
            if (!Uri.TryCreate(baseUri, href, out var uri)) continue;
            string path = uri.AbsolutePath.ToLowerInvariant();
            if (path.EndsWith(".svg") || Attr(tag.Value, "type").Contains("svg", StringComparison.OrdinalIgnoreCase)) continue;
            int size = 0;
            var m = Regex.Match(Attr(tag.Value, "sizes"), @"(\d+)\s*x\s*\d+", RegexOptions.IgnoreCase);
            if (m.Success) size = int.Parse(m.Groups[1].Value);
            // apple-touch-icon çoğunlukla 180 px, kenarsız ve dolu zeminlidir: tuşta en iyi o durur.
            if (size == 0) size = rel.Contains("apple-touch-icon") ? 180 : path.EndsWith(".ico") ? 32 : 48;
            int score = size >= 96 && size <= 512 ? 1000 - Math.Abs(size - 192) : size;
            found.Add((uri, score));
        }
        return found.OrderByDescending(f => f.score).Select(f => f.uri).ToList();
    }

    static string Attr(string tag, string name)
    {
        var m = Regex.Match(tag, $@"\b{name}\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))", RegexOptions.IgnoreCase);
        return m.Success ? (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value) : "";
    }

    /// <summary>PNG / JPEG / GIF / BMP ya da ICO (içindeki en büyük resim). Çözülemezse null.</summary>
    static Bitmap? Decode(byte[] bytes)
    {
        if (bytes.Length < 16) return null;
        bool ico = bytes[0] == 0 && bytes[1] == 0 && bytes[2] == 1 && bytes[3] == 0;
        try
        {
            if (ico)
            {
                using var icon = new Icon(new MemoryStream(bytes), 256, 256);
                return icon.ToBitmap();
            }
            using var img = Image.FromStream(new MemoryStream(bytes));
            return new Bitmap(img);
        }
        catch { return null; }
    }

    static string ToPng(Bitmap src)
    {
        using var bmp = new Bitmap(Size, Size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            float k = Math.Min((float)Size / src.Width, (float)Size / src.Height);
            float w = src.Width * k, h = src.Height * k;
            g.DrawImage(src, (Size - w) / 2, (Size - h) / 2, w, h);
        }
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return Convert.ToBase64String(ms.ToArray());
    }
}
