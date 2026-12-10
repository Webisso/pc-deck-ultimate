using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.Json.Nodes;
using System.Windows.Forms;

namespace WebiDeck;

/// <summary>
/// Ses sayfası; telefondaki Ses sayfasının yatay düzeni: solda "şu an çalan" kartı (kapak, parça, ilerleme,
/// önceki / oynat / sonraki), sağda çıkış ve giriş aygıtları ile uygulama mikseri.
/// Telefona giden aynı durumu gösterir ve aynı komutları çalıştırır.
/// </summary>
sealed class AudioPanel : Canvas
{
    readonly Server _server;
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 400 };
    readonly ContextMenuStrip _menu = new();
    readonly Dictionary<string, (float value, long until)> _hold = new();
    readonly Dictionary<(string target, string id), float> _pending = new();
    bool _sending;
    string _audioJson = "", _mediaJson = "", _artKey = "";
    JsonNode? _audio, _media;
    Image? _art, _artBlur;
    float _scroll;

    public AudioPanel(Server server)
    {
        _server = server;
        _timer.Tick += (_, _) => Pull();
        IconCache.Loaded += OnIconLoaded;
        VisibleChanged += (_, _) =>
        {
            // Sayfa görünürken telefon bağlı olmasa da sunucu ses ve medya durumunu güncel tutar.
            _server.UiWatching = Visible;
            _timer.Enabled = Visible;
            if (Visible) Pull();
        };
        Disposed += (_, _) =>
        {
            IconCache.Loaded -= OnIconLoaded;
            _server.UiWatching = false;
            _timer.Dispose();
        };
    }

    void OnIconLoaded() { if (!IsDisposed && Visible) Invalidate(); }

    /// <summary>Sunucunun son yayınladığı durumu alır; değiştiyse yeniden çizer.</summary>
    void Pull()
    {
        bool changed = false;
        string audio = _server.LastAudio, media = _server.LastMedia, artKey = _server.ArtKey;
        if (audio != _audioJson)
        {
            _audioJson = audio;
            try { _audio = JsonNode.Parse(audio); } catch { _audio = null; }
            changed = true;
        }
        if (media != _mediaJson)
        {
            _mediaJson = media;
            try { _media = JsonNode.Parse(media); } catch { _media = null; }
            changed = true;
        }
        if (artKey != _artKey)
        {
            _artKey = artKey;
            LoadArt(_server.ArtBase64);
            changed = true;
        }
        if (changed || _hold.Count > 0) Invalidate();
    }

    void LoadArt(string? base64)
    {
        _art?.Dispose();
        _artBlur?.Dispose();
        _art = _artBlur = null;
        if (string.IsNullOrEmpty(base64)) return;
        try
        {
            _art = Image.FromStream(new MemoryStream(Convert.FromBase64String(base64)));
            // Bulanık arka plan: kapağı çok küçültüp yumuşatarak büyütmek, telefondaki blur'a yakın sonuç verir.
            var small = new Bitmap(14, 14, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(small))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(_art, 0, 0, 14, 14);
            }
            _artBlur = small;
        }
        catch (Exception e) { Log.Write("art: " + e.Message); }
    }

    // --- Komutlar

    /// <summary>Sürüklerken yerel değer gösterilir; sunucudan gelen eski değer kaydırıcıyı zıplatmaz.</summary>
    float Held(string key, float remote)
    {
        if (_hold.TryGetValue(key, out var h))
        {
            if (Environment.TickCount64 < h.until) return h.value;
            _hold.Remove(key);
        }
        return remote;
    }

    void SetVolume(string target, string id, float v)
    {
        _hold[target + ":" + id] = (v, Environment.TickCount64 + 900);
        // Sürükleme sırasında yalnızca en son değer gönderilir.
        lock (_pending)
        {
            _pending[(target, id)] = v;
            if (_sending) return;
            _sending = true;
        }
        Task.Run(() =>
        {
            while (true)
            {
                (string target, string id) key;
                float value;
                lock (_pending)
                {
                    if (_pending.Count == 0) { _sending = false; return; }
                    key = _pending.Keys.First();
                    value = _pending[key];
                    _pending.Remove(key);
                }
                _server.SetVolume(key.target, key.id, value);
            }
        });
    }

    void SetMute(string target, string id, bool mute) => Task.Run(() => _server.SetMute(target, id, mute));

    void PickDevice(JsonNode? endpoint)
    {
        _menu.Items.Clear();
        var devices = endpoint?["devices"] as JsonArray;
        if (devices == null || devices.Count == 0) _menu.Items.Add("Etkin aygıt bulunamadı").Enabled = false;
        else
            foreach (var d in devices)
            {
                string id = d.Str("id");
                bool def = false;
                try { def = d?["def"]?.GetValue<bool>() ?? false; } catch { }
                var item = new ToolStripMenuItem(d.Str("name")) { Checked = def };
                item.Click += (_, _) => Task.Run(() => _server.SetDefaultDevice(id));
                _menu.Items.Add(item);
            }
        _menu.Show(this, MouseAt);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        _scroll -= e.Delta / 120f * S(60);
        Invalidate();
    }

    static bool Flag(JsonNode? n, string key)
    {
        try { return n?[key]?.GetValue<bool>() ?? false; } catch { return false; }
    }

    static string Time(double sec)
    {
        long s = Math.Max(0, (long)sec);
        return s >= 3600 ? $"{s / 3600}:{s % 3600 / 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
    }

    // --- Çizim

    protected override void Draw(Graphics g)
    {
        float gap = S(12);
        float leftW = (Width - gap) * 0.82f / 2f;
        NowPlaying(g, new RectangleF(0, 0, leftW, Height));
        Mixer(g, new RectangleF(leftW + gap, 0, Width - leftW - gap, Height));
    }

    void NowPlaying(Graphics g, RectangleF card)
    {
        if (card.Width < S(80) || card.Height < S(120)) return;
        using (var path = Ui.Rounded(card, S(26)))
        {
            using (var back = new SolidBrush(Ui.Bg)) g.FillPath(back, path);
            var state = g.Save();
            g.SetClip(path, CombineMode.Intersect);
            bool has = Flag(_media, "has");
            if (_artBlur != null && has)
            {
                float side = Math.Max(card.Width, card.Height) * 1.15f;
                var dest = new RectangleF(card.X + (card.Width - side) / 2, card.Y + (card.Height - side) / 2, side, side);
                using var attrs = new ImageAttributes();
                attrs.SetColorMatrix(new ColorMatrix { Matrix33 = 0.6f });
                attrs.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(_artBlur, new[] { dest.Location, new PointF(dest.Right, dest.Y), new PointF(dest.X, dest.Bottom) },
                    new RectangleF(0, 0, _artBlur.Width, _artBlur.Height), GraphicsUnit.Pixel, attrs);
            }
            using (var shade = new LinearGradientBrush(card, Color.FromArgb(0x40, 0, 0, 0), Color.FromArgb(0xB3, 0, 0, 0), 90f) { WrapMode = WrapMode.TileFlipXY })
                g.FillRectangle(shade, card);
            g.Restore(state);
            // Kırpmanın köşelerdeki tırtığını ince bir çerçeve örter.
            using var edge = new Pen(Color.FromArgb(0x30, 255, 255, 255), 1f);
            g.DrawPath(edge, path);
        }

        var inner = RectangleF.Inflate(card, -S(18), -S(18));
        bool playing = Flag(_media, "playing"), hasMedia = Flag(_media, "has");
        double dur = _media.Dbl("dur"), pos = _media.Dbl("pos");
        bool timed = hasMedia && dur > 0;

        // Alttan yukarı: düğmeler, zaman çizgisi
        float controlsH = S(62), timelineH = S(26);
        var controls = new RectangleF(inner.X, inner.Bottom - controlsH, inner.Width, controlsH);
        var timeline = new RectangleF(inner.X, controls.Y - S(6) - timelineH, inner.Width, timelineH);

        var bar = new RectangleF(timeline.X, timeline.Y, timeline.Width, S(5));
        Fill(g, bar, 2.5f, Color.FromArgb(0x40, 255, 255, 255));
        if (timed)
        {
            float f = (float)Math.Clamp(pos / dur, 0, 1);
            if (f > 0.005f) Fill(g, new RectangleF(bar.X, bar.Y, Math.Max(bar.Height, bar.Width * f), bar.Height), 2.5f, Color.White);
        }
        var times = new RectangleF(timeline.X, bar.Bottom + S(4), timeline.Width, S(16));
        Txt(g, timed ? Time(pos) : "–:––", F(11), Ui.Label2, times);
        Txt(g, timed ? "-" + Time(dur - pos) : "–:––", F(11), Ui.Label2, times, StringAlignment.Far);

        void Media(float cx, int icon, float size, string cmd)
        {
            float d = S(size + 12);
            var r = new RectangleF(cx - d / 2, controls.Y + (controls.Height - d) / 2, d, d);
            if (Hot(r)) Fill(g, r, (size + 12) / 2, Color.FromArgb(0x26, 255, 255, 255));
            Icon(g, icon, size, Color.White, r);
            AddHit(r, () => _server.MediaCommand(cmd));
        }
        Media(controls.X + controls.Width * 0.2f, Ui.IcPrev, 30, "prev");
        Media(controls.X + controls.Width * 0.5f, playing ? Ui.IcPauseFill : Ui.IcPlayFill, 40, "toggle");
        Media(controls.X + controls.Width * 0.8f, Ui.IcNext, 30, "next");

        // Parça bilgisi ve kapak
        string title = hasMedia ? _media.Str("title") : "Çalan bir şey yok";
        if (hasMedia && title.Trim().Length == 0) title = "Bilinmeyen parça";
        string artist = _media.Str("artist"), app = _media.Str("app");
        string second = hasMedia ? (artist.Length > 0 ? artist : app) : "PC'de bir medya başlatın";
        string third = hasMedia && artist.Length > 0 && app.Length > 0 ? app : "";
        var titleFont = F(19, true);

        float Info(RectangleF area, bool measureOnly)
        {
            float titleH = Math.Min(Measure(g, title, titleFont, area.Width).Height, titleFont.GetHeight(g) * 2);
            float h = titleH + S(22) + (third.Length > 0 ? S(17) : 0);
            if (measureOnly) return h;
            float y = area.Y + (area.Height - h) / 2;
            Txt(g, title, titleFont, Color.White, new RectangleF(area.X, y, area.Width, titleH + 1), StringAlignment.Near, StringAlignment.Near, wrap: true);
            Txt(g, second, F(15), Ui.Label2, new RectangleF(area.X, y + titleH, area.Width, S(22)));
            if (third.Length > 0) Txt(g, third, F(12), Ui.Label3, new RectangleF(area.X, y + titleH + S(22), area.Width, S(17)));
            return h;
        }

        float topBottom = timeline.Y - S(10);
        if (inner.Height > S(300))
        {
            float infoH = Info(new RectangleF(inner.X, 0, inner.Width, 0), true);
            var info = new RectangleF(inner.X, topBottom - infoH, inner.Width, infoH);
            float room = info.Y - S(12) - inner.Y;
            float size = Math.Min(Math.Min(S(Math.Clamp(inner.Height / K - 196, 72, 240)), room), inner.Width);
            if (size > S(40)) Artwork(g, new RectangleF(inner.X + (inner.Width - size) / 2, inner.Y + (room - size) / 2, size, size));
            Info(info, false);
        }
        else
        {
            float size = Math.Min(S(Math.Clamp(inner.Height / K - 150, 64, 140)), topBottom - inner.Y);
            if (size > S(40))
            {
                Artwork(g, new RectangleF(inner.X, inner.Y, size, size));
                Info(new RectangleF(inner.X + size + S(14), inner.Y, inner.Width - size - S(14), size), false);
            }
        }
    }

    void Artwork(Graphics g, RectangleF r)
    {
        using var path = Ui.Rounded(r, r.Width * 0.14f);
        if (_art == null || !Flag(_media, "has"))
        {
            using var back = new SolidBrush(Ui.Fill);
            g.FillPath(back, path);
            Icon(g, Ui.IcMusic, r.Width / K * 0.4f, Ui.Label3, r);
            return;
        }
        // Kareye sığdırıp ortadan kırp; köşeler doku fırçasıyla yumuşak çizilir.
        float scale = Math.Max(r.Width / _art.Width, r.Height / _art.Height);
        using var brush = new TextureBrush(_art, WrapMode.Clamp);
        brush.ScaleTransform(scale, scale);
        brush.TranslateTransform(r.X + (r.Width - _art.Width * scale) / 2, r.Y + (r.Height - _art.Height * scale) / 2, MatrixOrder.Append);
        g.FillPath(brush, path);
    }

    void Mixer(Graphics g, RectangleF view)
    {
        if (view.Width < S(160)) return;
        if (_audio == null)
        {
            Txt(g, "Ses durumu yükleniyor…", F(15), Ui.Label2, view, StringAlignment.Center);
            return;
        }
        float gap = S(12), pad = S(16);
        var sessions = (_audio["sessions"] as JsonArray)?.OfType<JsonObject>().ToList() ?? new List<JsonObject>();
        float endpointH = pad * 2 + S(38) + S(12) + S(44);
        float sessionsH = sessions.Count > 0 ? pad * 2 + S(18) + sessions.Count * (S(14) + S(52)) : 0;
        float total = endpointH * 2 + gap + (sessionsH > 0 ? gap + sessionsH : 0);
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, total - view.Height));

        var state = g.Save();
        g.SetClip(view, CombineMode.Intersect);
        float y = view.Y - _scroll;

        void Hit(RectangleF r, Action click)
        {
            var visible = RectangleF.Intersect(r, view);
            if (visible.Height > 2) AddHit(visible, click);
        }

        void MuteButton(RectangleF r, bool muted, int onIcon, int offIcon, Action click)
        {
            Fill(g, r, r.Height / K * 0.32f, muted ? Ui.Red : Color.FromArgb(Hot(r) ? 0x5C : 0x33, 0x78, 0x78, 0x80));
            Icon(g, muted ? offIcon : onIcon, r.Height / K * 0.44f, Color.White, r);
            Hit(r, click);
        }

        void SliderIn(RectangleF r, float value, Action<float> onChange, int icon, bool dimmed)
        {
            if (r.Bottom < view.Y || r.Y > view.Bottom) return;
            Slider(g, r, value, onChange, icon, dimmed);
        }

        void Endpoint(string title, int badge, Color color, JsonNode? ep, string target, int onIcon, int offIcon)
        {
            var card = new RectangleF(view.X, y, view.Width, endpointH);
            y = card.Bottom + gap;
            if (card.Bottom < view.Y || card.Y > view.Bottom) return;
            Glass(g, card);
            var head = new RectangleF(card.X + pad, card.Y + pad, card.Width - pad * 2, S(38));
            if (Hot(RectangleF.Intersect(head, view))) Fill(g, RectangleF.Inflate(head, S(6), S(4)), 12, Color.FromArgb(0x14, 255, 255, 255));
            var b = new RectangleF(head.X, head.Y + S(2), S(34), S(34));
            Fill(g, b, 34 * 0.28f, color);
            Icon(g, badge, 19, Color.White, b);
            string name = (ep?["devices"] as JsonArray)?.FirstOrDefault(d => Flag(d, "def")).Str("name") ?? "";
            float tx = b.Right + S(10), tw = head.Right - S(26) - tx;
            Txt(g, title.ToUpper(new System.Globalization.CultureInfo("tr-TR")), F(12, true), Ui.Label2, new RectangleF(tx, head.Y, tw, S(17)));
            Txt(g, name.Length > 0 ? name : "Aygıt yok", F(15, true), Color.White, new RectangleF(tx, head.Y + S(17), tw, S(21)));
            Icon(g, Ui.IcChevron, 13, Ui.Label2, new RectangleF(head.Right - S(22), head.Y, S(22), head.Height));
            Hit(head, () => PickDevice(ep));

            bool mute = Flag(ep, "mute");
            var row = new RectangleF(card.X + pad, head.Bottom + S(12), card.Width - pad * 2, S(44));
            SliderIn(new RectangleF(row.X, row.Y, row.Width - S(54), row.Height), Held(target + ":", (float)ep.Dbl("vol")),
                v => SetVolume(target, "", v), mute ? offIcon : onIcon, mute);
            MuteButton(new RectangleF(row.Right - S(44), row.Y, S(44), S(44)), mute, onIcon, offIcon, () => SetMute(target, "", !mute));
        }

        Endpoint("Çıkış", Ui.IcHeadphones, Ui.Blue, _audio["out"], "master", Ui.IcVolume, Ui.IcMute);
        Endpoint("Giriş", Ui.IcMic, Ui.Orange, _audio["in"], "mic", Ui.IcMic, Ui.IcMicOff);

        if (sessions.Count > 0)
        {
            var card = new RectangleF(view.X, y, view.Width, sessionsH);
            Glass(g, card);
            Txt(g, "UYGULAMALAR", F(12, true), Ui.Label2, new RectangleF(card.X + pad, card.Y + pad, card.Width - pad * 2, S(18)));
            float ry = card.Y + pad + S(18);
            foreach (var s in sessions)
            {
                ry += S(14);
                var row = new RectangleF(card.X + pad, ry, card.Width - pad * 2, S(52));
                ry = row.Bottom;
                if (row.Bottom < view.Y || row.Y > view.Bottom) continue;
                string id = s.Str("id"), icon = s.Str("icon");
                bool mute = Flag(s, "mute");
                float vol = Held("session:" + id, (float)s.Dbl("vol"));

                var ir = new RectangleF(row.X, row.Y + S(7), S(38), S(38));
                var img = IconCache.Get(icon);
                if (img != null) g.DrawImage(img, ir);
                else
                {
                    Fill(g, ir, 38 * 0.28f, Ui.PaletteAt(9));
                    Icon(g, icon.Length == 0 ? Ui.IcBell : Ui.IcApps, 20, Color.White, ir);
                }

                float cx = ir.Right + S(12), cw = row.Right - S(48) - cx;
                string pct = $"{Math.Round(vol * 100)}%";
                float pw = Measure(g, pct, F(12)).Width + 2;
                Txt(g, pct, F(12), Ui.Label2, new RectangleF(cx + cw - pw, row.Y, pw, S(18)), StringAlignment.Far);
                float nameW = cw - pw - S(8);
                if (Flag(s, "active"))
                {
                    Fill(g, new RectangleF(cx + cw - pw - S(12), row.Y + S(6), S(6), S(6)), 3, Ui.Green);
                    nameW -= S(12);
                }
                Txt(g, s.Str("name"), F(14, true), Color.White, new RectangleF(cx, row.Y, nameW, S(18)));
                SliderIn(new RectangleF(cx, row.Y + S(24), cw, S(26)), vol, v => SetVolume("session", id, v), 0, mute);
                MuteButton(new RectangleF(row.Right - S(38), row.Y + S(7), S(38), S(38)), mute, Ui.IcVolume, Ui.IcMute, () => SetMute("session", id, !mute));
            }
        }
        g.Restore(state);
    }
}
