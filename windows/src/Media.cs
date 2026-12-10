using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Security.Cryptography;
using Windows.Media.Control;

namespace WebiDeck;

/// <summary>Windows'un "şu an çalan" medya oturumu (Spotify, tarayıcı, vb.).</summary>
sealed class MediaService
{
    GlobalSystemMediaTransportControlsSessionManager? _mgr;
    string _trackKey = "";
    DateTime _refetchUntil = DateTime.MinValue;

    public string ArtKey { get; private set; } = "";
    public string? ArtBase64 { get; private set; }

    async Task<GlobalSystemMediaTransportControlsSession?> Current()
    {
        _mgr ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        return _mgr.GetCurrentSession();
    }

    public async Task<object> Poll()
    {
        try
        {
            var s = await Current();
            if (s == null) return Empty();
            var p = await s.TryGetMediaPropertiesAsync();
            var pb = s.GetPlaybackInfo();
            var tl = s.GetTimelineProperties();
            bool playing = pb.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            double dur = (tl.EndTime - tl.StartTime).TotalSeconds;
            double pos = (tl.Position - tl.StartTime).TotalSeconds;
            if (playing && dur > 0)
            {
                var since = (DateTimeOffset.Now - tl.LastUpdatedTime).TotalSeconds;
                if (since > 0 && since < 86400) pos += since;
            }
            pos = dur > 0 ? Math.Clamp(pos, 0, dur) : 0;

            string title = p.Title ?? "", artist = p.Artist ?? "";
            if (string.IsNullOrEmpty(artist)) artist = p.AlbumArtist ?? "";
            string app = PrettyApp(s.SourceAppUserModelId ?? "");
            string trackKey = $"{app}|{title}|{artist}";
            if (trackKey != _trackKey)
            {
                _trackKey = trackKey;
                _refetchUntil = DateTime.UtcNow.AddSeconds(5); // kapak resmi başlıktan biraz sonra gelebilir
                await FetchArt(p);
            }
            else if (DateTime.UtcNow < _refetchUntil) await FetchArt(p);

            return new
            {
                t = "media", has = true, title, artist, album = p.AlbumTitle ?? "", app, playing,
                pos = Math.Round(pos), dur = Math.Round(dur), art = ArtKey,
            };
        }
        catch (Exception e)
        {
            Log.Write("media poll: " + e.Message);
            _mgr = null;
            return Empty();
        }
    }

    object Empty()
    {
        _trackKey = "";
        ArtKey = "";
        ArtBase64 = null;
        return new { t = "media", has = false, title = "", artist = "", album = "", app = "", playing = false, pos = 0.0, dur = 0.0, art = "" };
    }

    async Task FetchArt(GlobalSystemMediaTransportControlsSessionMediaProperties p)
    {
        try
        {
            if (p.Thumbnail == null) { ArtKey = ""; ArtBase64 = null; return; }
            using var ras = await p.Thumbnail.OpenReadAsync();
            using var input = ras.AsStreamForRead();
            using var raw = new MemoryStream();
            await input.CopyToAsync(raw);
            var bytes = raw.ToArray();
            if (bytes.Length == 0) return;
            var key = Convert.ToHexString(MD5.HashData(bytes)).Substring(0, 12);
            if (key == ArtKey) return;

            raw.Position = 0;
            using var img = Image.FromStream(raw);
            const int max = 420;
            double scale = Math.Min(1.0, (double)max / Math.Max(img.Width, img.Height));
            int w = Math.Max(1, (int)(img.Width * scale)), h = Math.Max(1, (int)(img.Height * scale));
            using var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(img, 0, 0, w, h);
            }
            using var outMs = new MemoryStream();
            var enc = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
            using var ep = new EncoderParameters(1);
            ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 85L);
            bmp.Save(outMs, enc, ep);
            ArtBase64 = Convert.ToBase64String(outMs.ToArray());
            ArtKey = key;
        }
        catch (Exception e) { Log.Write("media art: " + e.Message); }
    }

    static string PrettyApp(string id)
    {
        if (id.Contains('!')) id = id[..id.IndexOf('!')];
        if (id.Contains('_')) id = id[..id.IndexOf('_')];
        if (id.Contains('.') && !id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) id = id[(id.LastIndexOf('.') + 1)..];
        if (id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) id = id[..^4];
        return id.Length > 0 ? char.ToUpper(id[0]) + id[1..] : id;
    }

    public async Task Command(string cmd)
    {
        try
        {
            var s = await Current();
            if (s != null)
            {
                bool ok = cmd switch
                {
                    "toggle" => await s.TryTogglePlayPauseAsync(),
                    "next" => await s.TrySkipNextAsync(),
                    "prev" => await s.TrySkipPreviousAsync(),
                    "stop" => await s.TryStopAsync(),
                    _ => true,
                };
                if (ok) return;
            }
        }
        catch (Exception e) { Log.Write("media cmd: " + e.Message); }
        // Oturum yoksa klavyenin medya tuşlarına düş.
        Input.Hotkey(cmd switch
        {
            "next" => "media_next", "prev" => "media_prev", "stop" => "media_stop", _ => "media_play_pause",
        });
    }
}
