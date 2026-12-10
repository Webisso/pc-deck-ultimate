using System.Drawing;
using System.Text.Json.Nodes;
using System.Windows.Forms;

namespace WebiDeck;

/// <summary>
/// İşlemler sayfası: üstte sistemin toplam kullanımı, altta uygulama başına işlemci, bellek,
/// ekran kartı ve G/Ç hızı. Telefona giden "procs" ve "stats" mesajlarıyla aynı veriyi gösterir.
/// </summary>
sealed class ProcessPanel : Canvas
{
    sealed record Row(string Name, string Icon, int Count, double Cpu, long Ram, double Gpu, double Io);

    static readonly (string id, string name)[] Sorts = { ("cpu", "İşlemci"), ("ram", "Bellek"), ("gpu", "GPU"), ("io", "G/Ç") };

    readonly Server _server;
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    List<Row> _rows = new();
    JsonNode? _stats;
    string _lastProcs = "", _lastStats = "", _sort = "cpu";
    int _total;
    float _scroll, _contentH, _viewH;

    public ProcessPanel(Server server)
    {
        _server = server;
        _timer.Tick += (_, _) => Pull();
        VisibleChanged += (_, _) =>
        {
            _server.UiWatchingProcs = Visible;
            _timer.Enabled = Visible;
            if (Visible) Pull();
        };
        IconCache.Loaded += OnIcon;
        Disposed += (_, _) => { IconCache.Loaded -= OnIcon; _timer.Dispose(); };
    }

    void OnIcon() { if (Visible) Invalidate(); }

    void Pull()
    {
        bool changed = false;
        var p = _server.LastProcs;
        if (!ReferenceEquals(p, _lastProcs))
        {
            _lastProcs = p;
            try
            {
                var o = JsonNode.Parse(p);
                _total = o.Int("total");
                _rows = (o?["list"] as JsonArray ?? new JsonArray()).OfType<JsonObject>().Select(x =>
                    new Row(x.Str("name"), x.Str("icon"), x.Int("count", 1), x.Dbl("cpu"), (long)x.Dbl("ram"), x.Dbl("gpu"), x.Dbl("io"))).ToList();
                changed = true;
            }
            catch { }
        }
        var s = _server.LastStats;
        if (!ReferenceEquals(s, _lastStats))
        {
            _lastStats = s;
            try { _stats = JsonNode.Parse(s); changed = true; } catch { }
        }
        if (changed) Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        _scroll = Math.Clamp(_scroll - Math.Sign(e.Delta) * S(96), 0, Math.Max(0, _contentH - _viewH));
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Focus(); }

    protected override void Draw(Graphics g)
    {
        float gap = S(12);
        Txt(g, "İşlemler", F(22, true), Color.White, new RectangleF(S(6), 0, S(200), S(ChipH)));
        if (_total > 0) Txt(g, $"{_total} süreç", F(13), Ui.Label2, new RectangleF(S(120), S(4), S(160), S(ChipH)));
        float x = Width;
        foreach (var (id, name) in Sorts.Reverse())
        {
            var key = id;
            x = Chip(g, x, 0, name, _sort == id, () => { _sort = key; _scroll = 0; Invalidate(); }, fromRight: true).X - S(8);
        }
        float y = S(ChipH) + gap;

        // --- Toplamlar
        float cardH = S(74), cw = (Width - gap * 3) / 4;
        var st = _stats;
        double ramUsed = st?["ram"].Dbl("used") ?? 0, ramTotal = st?["ram"].Dbl("total") ?? 0;
        var gpu = st?["gpu"];
        Summary(g, new RectangleF(0, y, cw, cardH), "İşlemci", $"{st?["cpu"].Dbl("usage") ?? 0:0}%", Ui.Palette[0], (float)(st?["cpu"].Dbl("usage") ?? 0) / 100f);
        Summary(g, new RectangleF(cw + gap, y, cw, cardH), "Bellek", Bytes(ramUsed), Ui.Palette[4], ramTotal > 0 ? (float)(ramUsed / ramTotal) : 0);
        Summary(g, new RectangleF((cw + gap) * 2, y, cw, cardH), "Ekran kartı", gpu == null ? "—" : $"{gpu.Dbl("usage"):0}%", Ui.Palette[1], (float)(gpu.Dbl("usage") / 100));
        Summary(g, new RectangleF((cw + gap) * 3, y, cw, cardH), "Ağ", $"↓ {Speed(st?["net"].Dbl("down") ?? 0)}", Ui.Palette[5], -1,
            $"↑ {Speed(st?["net"].Dbl("up") ?? 0)}");
        y += cardH + gap;

        // --- Liste
        var card = new RectangleF(0, y, Width, Height - y);
        if (card.Height < S(60)) return;
        Glass(g, card);
        float pad = S(16), headH = S(34), rowH = S(40);
        float colW = Math.Min(S(104), (card.Width - S(240)) / 4);
        bool narrow = colW < S(70);
        string[] cols = narrow ? new[] { _sort } : new[] { "cpu", "ram", "gpu", "io" };
        if (narrow) colW = S(96);
        float colsX = card.Right - pad - colW * cols.Length;

        for (int i = 0; i < cols.Length; i++)
        {
            var id = cols[i];
            var hr = new RectangleF(colsX + colW * i, card.Y + S(4), colW, headH);
            Txt(g, Sorts.First(s => s.id == id).name.ToUpper(new System.Globalization.CultureInfo("tr-TR")), F(11, true),
                _sort == id ? Color.White : Ui.Label2, hr, StringAlignment.Far);
            AddHit(hr, () => { _sort = id; _scroll = 0; Invalidate(); });
        }
        Txt(g, "UYGULAMA", F(11, true), Ui.Label2, new RectangleF(card.X + pad, card.Y + S(4), S(200), headH));

        var rows = (_sort switch
        {
            "ram" => _rows.OrderByDescending(r => r.Ram),
            "gpu" => _rows.OrderByDescending(r => r.Gpu).ThenByDescending(r => r.Cpu),
            "io" => _rows.OrderByDescending(r => r.Io).ThenByDescending(r => r.Cpu),
            _ => _rows.OrderByDescending(r => r.Cpu).ThenByDescending(r => r.Ram),
        }).ToList();

        var view = new RectangleF(card.X, card.Y + headH + S(4), card.Width, card.Height - headH - S(12));
        _viewH = view.Height;
        _contentH = rows.Count * rowH;
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, _contentH - _viewH));
        if (rows.Count == 0)
        {
            Txt(g, "Ölçülüyor…", F(14), Ui.Label2, view, StringAlignment.Center);
            return;
        }

        double maxRam = Math.Max(1, rows.Max(r => (double)r.Ram)), maxIo = Math.Max(1, rows.Max(r => r.Io));
        var state = g.Save();
        g.SetClip(view);
        float ry = view.Y - _scroll;
        foreach (var r in rows)
        {
            if (ry + rowH >= view.Y && ry <= view.Bottom)
            {
                var rr = new RectangleF(card.X + S(6), ry, card.Width - S(12), rowH - S(2));
                // Sıralanan ölçütün payı, satırın arkasında soluk bir çubuk olarak görünür.
                float share = (float)Math.Clamp(_sort switch { "ram" => r.Ram / maxRam, "gpu" => r.Gpu / 100, "io" => r.Io / maxIo, _ => r.Cpu / 100 }, 0, 1);
                var tint = _sort switch { "ram" => Ui.Palette[4], "gpu" => Ui.Palette[1], "io" => Ui.Palette[5], _ => Ui.Palette[0] };
                if (share > 0.004f) Fill(g, new RectangleF(rr.X, rr.Y, Math.Max(S(10), rr.Width * share), rr.Height), 10, Color.FromArgb(0x38, tint));
                var ir = new RectangleF(card.X + pad, ry + (rowH - S(24)) / 2 - S(1), S(24), S(24));
                var img = IconCache.Get(r.Icon);
                if (img != null) g.DrawImage(img, ir);
                else { Fill(g, ir, 6, Ui.Fill); Icon(g, Ui.IcApps, 12, Ui.Label2, ir); }
                string name = r.Count > 1 ? $"{r.Name}  ×{r.Count}" : r.Name;
                Txt(g, name, F(14), Color.White, new RectangleF(ir.Right + S(10), ry - S(1), colsX - ir.Right - S(16), rowH));
                for (int i = 0; i < cols.Length; i++)
                {
                    string text = cols[i] switch
                    {
                        "ram" => Bytes(r.Ram), "gpu" => r.Gpu >= 0.05 ? $"{r.Gpu:0.0}%" : "—",
                        "io" => r.Io >= 1024 ? Speed(r.Io) : "—", _ => $"{r.Cpu:0.0}%",
                    };
                    Txt(g, text, F(13, cols[i] == _sort), cols[i] == _sort ? Color.White : Ui.Label2,
                        new RectangleF(colsX + colW * i, ry - S(1), colW, rowH), StringAlignment.Far);
                }
            }
            ry += rowH;
        }
        g.Restore(state);

        if (_contentH > _viewH)
        {
            float th = Math.Max(S(30), _viewH * _viewH / _contentH), ty = view.Y + (_viewH - th) * (_scroll / (_contentH - _viewH));
            Fill(g, new RectangleF(card.Right - S(6), ty, S(3), th), 2, Color.FromArgb(0x55, 255, 255, 255));
        }
    }

    void Summary(Graphics g, RectangleF r, string title, string value, Color color, float frac, string? second = null)
    {
        Glass(g, r, 20);
        float pad = S(14);
        Txt(g, title, F(12, true), Ui.Label2, new RectangleF(r.X + pad, r.Y + S(10), r.Width - pad * 2, S(18)));
        Txt(g, value, F(second == null ? 22 : 15, second == null), Color.White,
            new RectangleF(r.X + pad, r.Y + S(28), r.Width - pad * 2, second == null ? S(30) : S(20)));
        if (second != null)
            Txt(g, second, F(15), Color.White, new RectangleF(r.X + pad, r.Y + S(47), r.Width - pad * 2, S(20)));
        if (frac >= 0)
        {
            var bar = new RectangleF(r.X + pad, r.Bottom - S(11), r.Width - pad * 2, S(4));
            Fill(g, bar, 2, Ui.Fill);
            float w = bar.Width * Math.Clamp(frac, 0, 1);
            if (w >= 1) Fill(g, new RectangleF(bar.X, bar.Y, Math.Max(w, S(4)), bar.Height), 2, color);
        }
    }

    public static string Bytes(double b)
    {
        if (b >= 1L << 30) return $"{b / (1L << 30):0.0} GB";
        if (b >= 1 << 20) return $"{b / (1 << 20):0} MB";
        return $"{b / 1024:0} KB";
    }

    public static string Speed(double bps)
    {
        if (bps >= 1 << 20) return $"{bps / (1 << 20):0.0} MB/s";
        if (bps >= 1024) return $"{bps / 1024:0} KB/s";
        return $"{bps:0} B/s";
    }
}
