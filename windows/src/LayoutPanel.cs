using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.Json.Nodes;
using System.Windows.Forms;

namespace WebiDeck;

/// <summary>
/// Düzen sayfası: telefonun ekranını PC'den kurar. Üstte telefonun dock'undaki sayfalar; widget sayfalarında
/// slaytlar, ızgara boyutu ve widget'ların sürüklenip boyutlandırıldığı önizleme, sağda widget paleti.
/// Her değişiklik telefona anında gider.
/// </summary>
sealed class LayoutPanel : Canvas
{
    enum Mode { None, Move, Resize, New }

    readonly Server _server;
    readonly SynchronizationContext _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    readonly ContextMenuStrip _menu = new();
    JsonObject _doc = Layouts.Default();
    JsonNode? _stats, _weather;
    string _lastStats = "", _lastWeather = "";
    string _page = "", _selected = "";
    int _slide;

    // Önizleme ızgarası (her çizimde güncellenir) ve sürükleme durumu
    RectangleF _grid;
    int _cols = 12, _rows = 8;
    float _cellW, _cellH, _gap;
    readonly List<(string type, RectangleF rect)> _palette = new();
    Mode _mode;
    JsonObject? _dragWidget;
    string _newType = "";
    Point _grab;
    Rectangle _ghost;
    bool _ghostOk, _moved;

    public LayoutPanel(Server server)
    {
        _server = server;
        _server.Store.Changed += OnStoreChanged;
        _timer.Tick += (_, _) => Pull();
        VisibleChanged += (_, _) => { _timer.Enabled = Visible; if (Visible) Pull(); };
        Disposed += (_, _) => { _server.Store.Changed -= OnStoreChanged; _timer.Dispose(); };
        SetStyle(ControlStyles.Selectable, true);
        Reload();
    }

    void OnStoreChanged(string kind, object? source)
    {
        if (kind != "layout" || ReferenceEquals(source, this)) return;
        _ui.Post(_ => { if (!IsDisposed) Reload(); }, null);
    }

    void Reload()
    {
        _doc = Layouts.Parse(_server.Store.Get("layout"));
        FixSelection();
        Invalidate();
    }

    void Pull()
    {
        var s = _server.LastStats;
        if (!ReferenceEquals(s, _lastStats)) { _lastStats = s; try { _stats = JsonNode.Parse(s); } catch { } }
        var w = _server.LastWeather;
        if (!ReferenceEquals(w, _lastWeather)) { _lastWeather = w; try { _weather = JsonNode.Parse(w); } catch { } }
        if (_mode == Mode.None) Invalidate();
    }

    // --- Belge erişimi

    JsonArray Pages => _doc["pages"] as JsonArray ?? (JsonArray)(_doc["pages"] = new JsonArray())!;
    List<JsonObject> PageList => Pages.OfType<JsonObject>().ToList();
    JsonObject? Page => PageList.FirstOrDefault(p => p.Str("id") == _page);
    static bool IsWidgets(JsonObject? p) => p?.Str("type") == "widgets";

    static JsonArray Slides(JsonObject page)
    {
        if (page["slides"] is JsonArray a && a.Count > 0) return a;
        var created = new JsonArray { Layouts.NewSlide() };
        page["slides"] = created;
        return created;
    }

    JsonObject? Slide
    {
        get
        {
            var p = Page;
            if (!IsWidgets(p)) return null;
            var s = Slides(p!);
            _slide = Math.Clamp(_slide, 0, s.Count - 1);
            return s[_slide] as JsonObject;
        }
    }

    static JsonArray WidgetsOf(JsonObject slide) => slide["widgets"] as JsonArray ?? (JsonArray)(slide["widgets"] = new JsonArray())!;
    List<JsonObject> WidgetList => Slide is { } s ? WidgetsOf(s).OfType<JsonObject>().ToList() : new();
    JsonObject? SelectedWidget => WidgetList.FirstOrDefault(w => w.Str("id") == _selected);

    static Rectangle RectOf(JsonObject w) => new(w.Int("x"), w.Int("y"), Math.Max(1, w.Int("w", 1)), Math.Max(1, w.Int("h", 1)));

    void FixSelection()
    {
        var ids = PageList.Select(p => p.Str("id")).ToList();
        if (!ids.Contains(_page)) { _page = ids.FirstOrDefault() ?? ""; _slide = 0; }
        if (SelectedWidget == null) _selected = "";
    }

    void Commit()
    {
        _server.Store.Set("layout", _doc.ToJsonString(), this);
        Invalidate();
    }

    // --- Sayfa işlemleri

    void AddPageMenu(RectangleF anchor)
    {
        _menu.Items.Clear();
        foreach (var (id, name, _, _) in Layouts.PageTypes)
        {
            var type = id;
            _menu.Items.Add(name, null, (_, _) =>
            {
                var page = Layouts.NewPage(type, type == "widgets" ? $"Sayfa {Pages.Count + 1}" : null);
                Pages.Add(page);
                _page = page.Str("id");
                _slide = 0;
                _selected = "";
                Commit();
            });
        }
        _menu.Show(this, new Point((int)anchor.X, (int)anchor.Bottom + 2));
    }

    void EditPage()
    {
        var p = Page;
        if (p == null) return;
        using var d = new PageDialog(p.Str("name"), p.Str("icon"), p.Int("color"));
        if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
        p["name"] = d.PageName;
        p["icon"] = d.IconName;
        p["color"] = d.ColorIndex;
        Commit();
    }

    void DeletePage()
    {
        var p = Page;
        if (p == null) return;
        if (Pages.Count <= 1) { MessageBox.Show(this, "En az bir sayfa kalmalı.", "WebiDeck"); return; }
        string extra = IsWidgets(p) ? " ve içindeki tüm widget'lar" : "";
        if (MessageBox.Show(this, $"\"{p.Str("name")}\" sayfası{extra} telefondan kaldırılsın mı?", "Sayfayı kaldır",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        Pages.Remove(p);
        _page = "";
        FixSelection();
        Commit();
    }

    void MovePage(int delta)
    {
        var p = Page;
        if (p == null) return;
        int i = Pages.IndexOf(p), j = i + delta;
        if (j < 0 || j >= Pages.Count) return;
        Pages.RemoveAt(i);
        Pages.Insert(j, p);
        Commit();
    }

    void SetGrid(string field, int value)
    {
        if (Page is not { } p) return;
        p[field] = value;
        Commit();
    }

    void AddSlide()
    {
        if (Page is not { } p) return;
        var s = Slides(p);
        s.Add(Layouts.NewSlide());
        _slide = s.Count - 1;
        _selected = "";
        Commit();
    }

    void DeleteSlide()
    {
        if (Page is not { } p) return;
        var s = Slides(p);
        if (s.Count <= 1) return;
        if (WidgetList.Count > 0 && MessageBox.Show(this, $"Slayt {_slide + 1} ve içindeki widget'lar silinsin mi?", "Slaytı sil",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        s.RemoveAt(_slide);
        _slide = Math.Clamp(_slide, 0, s.Count - 1);
        _selected = "";
        Commit();
    }

    void ShowOnPhone()
    {
        if (Page is { } p) _server.Navigate(p.Str("type"), null, p.Str("id"), _slide);
    }

    // --- Widget işlemleri

    bool Free(Rectangle r, JsonObject? except) =>
        r.X >= 0 && r.Y >= 0 && r.Right <= _cols && r.Bottom <= _rows &&
        WidgetList.All(w => ReferenceEquals(w, except) || !RectOf(w).IntersectsWith(r));

    Size SizeFor(string type)
    {
        var t = Layouts.Widget(type)!;
        return new Size(Math.Clamp((int)Math.Round(t.W * _cols / 12.0), 1, _cols), Math.Clamp((int)Math.Round(t.H * _rows / 8.0), 1, _rows));
    }

    /// <summary>Palette tıklanınca: widget'ı ilk boş yere koyar; sığmıyorsa küçülterek dener.</summary>
    void AddWidgetAnywhere(string type)
    {
        if (Slide is not { } slide) return;
        var size = SizeFor(type);
        while (true)
        {
            for (int y = 0; y + size.Height <= _rows; y++)
                for (int x = 0; x + size.Width <= _cols; x++)
                    if (Free(new Rectangle(x, y, size.Width, size.Height), null))
                    {
                        AddWidget(slide, type, new Rectangle(x, y, size.Width, size.Height));
                        return;
                    }
            if (size is { Width: 1, Height: 1 }) break;
            size = new Size(Math.Max(1, size.Width - 1), Math.Max(1, size.Height - 1));
        }
        MessageBox.Show(this, "Bu slaytta boş yer kalmadı. Yeni bir slayt ekleyebilir ya da ızgarayı büyütebilirsiniz.", "WebiDeck");
    }

    void AddWidget(JsonObject slide, string type, Rectangle r)
    {
        var w = Layouts.NewWidget(type, r.X, r.Y, r.Width, r.Height);
        if (type == "note") w["text"] = "Not";
        if (type == "display") w["display"] = "*";
        WidgetsOf(slide).Add(w);
        _selected = w.Str("id");
        Commit();
    }

    void DeleteWidget(JsonObject w)
    {
        if (Slide is not { } slide) return;
        WidgetsOf(slide).Remove(w);
        _selected = "";
        Commit();
    }

    void StyleMenu(JsonObject w, Point at)
    {
        var t = Layouts.Widget(w.Str("type"));
        _menu.Items.Clear();
        if (t != null && t.Styles.Length > 1)
        {
            foreach (var (id, name) in t.Styles)
            {
                var style = id;
                var item = new ToolStripMenuItem(name) { Checked = w.Str("style") == id };
                item.Click += (_, _) => { w["style"] = style; Commit(); };
                _menu.Items.Add(item);
            }
            _menu.Items.Add(new ToolStripSeparator());
        }
        if (w.Str("type") == "note") _menu.Items.Add("Metni düzenle…", null, (_, _) => EditNote(w));
        if (w.Str("type") == "weather") _menu.Items.Add("Hava durumu konumu…", null, (_, _) => WeatherDialog.Open(this, _server));
        if (w.Str("type") == "display") _menu.Items.Add("Ekran ve çözünürlük…", null, (_, _) => EditDisplay(w));
        _menu.Items.Add("Sil", null, (_, _) => DeleteWidget(w));
        _menu.Show(this, at);
    }

    void EditDisplay(JsonObject w)
    {
        using var d = new DisplayWidgetDialog(w.Str("display"), w.Int("rw"), w.Int("rh"), w.Str("style") == "button");
        if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
        w["display"] = d.DisplayId;
        w["rw"] = d.PresetW;
        w["rh"] = d.PresetH;
        Commit();
    }

    void EditNote(JsonObject w)
    {
        var text = PromptDialog.Ask(this, "Not metni", w.Str("text"));
        if (text == null) return;
        w["text"] = text;
        Commit();
    }

    // --- Fare: widget taşıma, boyutlandırma, paletten sürükleme

    JsonObject? WidgetAt(Point p) => WidgetList.LastOrDefault(w => CellRect(RectOf(w)).Contains(p));

    RectangleF CellRect(Rectangle r) => new(
        _grid.X + r.X * (_cellW + _gap), _grid.Y + r.Y * (_cellH + _gap),
        r.Width * _cellW + (r.Width - 1) * _gap, r.Height * _cellH + (r.Height - 1) * _gap);

    Point CellAt(Point p) => new(
        (int)Math.Floor((p.X - _grid.X) / (_cellW + _gap)), (int)Math.Floor((p.Y - _grid.Y) / (_cellH + _gap)));

    RectangleF Grip(RectangleF r) => new(r.Right - S(20), r.Bottom - S(20), S(20), S(20));

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (Slide == null) return;
        _moved = false;
        if (_grid.Contains(e.Location))
        {
            var w = WidgetAt(e.Location);
            _selected = w?.Str("id") ?? "";
            if (w != null && e.Button == MouseButtons.Left)
            {
                _dragWidget = w;
                var r = RectOf(w);
                _mode = Grip(CellRect(r)).Contains(e.Location) ? Mode.Resize : Mode.Move;
                var c = CellAt(e.Location);
                _grab = new Point(c.X - r.X, c.Y - r.Y);
                _ghost = r;
                _ghostOk = true;
            }
            Invalidate();
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        foreach (var (type, rect) in _palette)
            if (rect.Contains(e.Location))
            {
                _mode = Mode.New;
                _newType = type;
                _ghostOk = false;
            }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_mode == Mode.None)
        {
            if (Slide != null && _grid.Contains(e.Location) && WidgetAt(e.Location) is { } hover)
                Cursor = Grip(CellRect(RectOf(hover))).Contains(e.Location) ? Cursors.SizeNWSE : Cursors.SizeAll;
            else if (_palette.Any(p => p.rect.Contains(e.Location))) Cursor = Cursors.Hand;
            return;
        }
        if (!_moved && Math.Abs(e.X - DownAt.X) < S(5) && Math.Abs(e.Y - DownAt.Y) < S(5)) return;
        _moved = true;
        var c = CellAt(e.Location);
        switch (_mode)
        {
            case Mode.Move:
            {
                var r = RectOf(_dragWidget!);
                _ghost = new Rectangle(Math.Clamp(c.X - _grab.X, 0, _cols - r.Width), Math.Clamp(c.Y - _grab.Y, 0, _rows - r.Height), r.Width, r.Height);
                _ghostOk = Free(_ghost, _dragWidget);
                Cursor = Cursors.SizeAll;
                break;
            }
            case Mode.Resize:
            {
                var r = RectOf(_dragWidget!);
                _ghost = new Rectangle(r.X, r.Y, Math.Clamp(c.X - r.X + 1, 1, _cols - r.X), Math.Clamp(c.Y - r.Y + 1, 1, _rows - r.Y));
                _ghostOk = Free(_ghost, _dragWidget);
                Cursor = Cursors.SizeNWSE;
                break;
            }
            case Mode.New:
            {
                var size = SizeFor(_newType);
                bool inside = RectangleF.Inflate(_grid, S(10), S(10)).Contains(e.Location);
                _ghost = new Rectangle(Math.Clamp(c.X - size.Width / 2, 0, _cols - size.Width), Math.Clamp(c.Y - size.Height / 2, 0, _rows - size.Height),
                    size.Width, size.Height);
                _ghostOk = inside && Free(_ghost, null);
                if (!inside) _ghost = Rectangle.Empty;
                Cursor = Cursors.SizeAll;
                break;
            }
        }
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        var mode = _mode;
        var w = _dragWidget;
        _mode = Mode.None;
        _dragWidget = null;
        if (mode != Mode.None)
        {
            Cursor = Cursors.Default;
            if (mode == Mode.New)
            {
                if (!_moved) AddWidgetAnywhere(_newType);
                else if (_ghostOk && Slide is { } slide) AddWidget(slide, _newType, _ghost);
            }
            else if (_moved && _ghostOk && w != null && _ghost != RectOf(w))
            {
                w["x"] = _ghost.X; w["y"] = _ghost.Y; w["w"] = _ghost.Width; w["h"] = _ghost.Height;
                Commit();
            }
            Invalidate();
        }
        base.OnMouseUp(e);
    }

    protected override bool IsInputKey(Keys keyData) => keyData == Keys.Delete || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Delete && SelectedWidget is { } w) DeleteWidget(w);
    }

    // --- Çizim

    protected override void Draw(Graphics g)
    {
        float gap = S(8), row = S(ChipH) + S(10);
        var page = Page;
        _palette.Clear();

        // 1. satır: sayfalar (telefonun dock'undaki sırayla)
        float x = 0, right = Width;
        if (Width > S(520)) right = Chip(g, Width, 0, "Telefonda göster", false, ShowOnPhone, Ui.IcPhone, fromRight: true).X - gap;
        foreach (var p in PageList)
        {
            var id = p.Str("id");
            var (_, icon) = Ui.Symbol(p.Str("icon"));
            var r = Chip(g, x, 0, p.Str("name"), id == _page, () => { _page = id; _slide = 0; _selected = ""; Invalidate(); },
                icon != 0 ? icon : Ui.IcApps);
            x = r.Right + gap;
            if (x > right - S(60)) break;
        }
        var plus = Chip(g, x, 0, "", false, null, Ui.IcAdd);
        AddHit(plus, () => AddPageMenu(plus));
        if (page == null) return;

        // 2. satır: seçili sayfanın ayarları
        x = 0;
        float y = row;
        x = Chip(g, x, y, "Düzenle", false, EditPage, Ui.IcEdit).Right + gap;
        x = Chip(g, x, y, "", false, () => MovePage(-1), 0xE76B).Right + S(4);
        x = Chip(g, x, y, "", false, () => MovePage(1), 0xE76C).Right + gap;
        x = Chip(g, x, y, "Kaldır", false, DeletePage, Ui.IcDelete).Right + gap * 2;

        if (!IsWidgets(page))
        {
            DrawBuiltIn(g, page, new RectangleF(0, row * 2, Width, Height - row * 2));
            return;
        }

        var widgets = WidgetList;
        _cols = Math.Clamp(page.Int("cols", 12), 2, 24);
        _rows = Math.Clamp(page.Int("rows", 8), 2, 16);
        int minCols = Math.Max(2, widgets.Select(w => RectOf(w).Right).DefaultIfEmpty(0).Max());
        int minRows = Math.Max(2, widgets.Select(w => RectOf(w).Bottom).DefaultIfEmpty(0).Max());
        // Bu slayt dışındaki slaytlar da küçültmeyi sınırlar.
        foreach (var s in Slides(page).OfType<JsonObject>())
            foreach (var w in WidgetsOf(s).OfType<JsonObject>())
            {
                minCols = Math.Max(minCols, RectOf(w).Right);
                minRows = Math.Max(minRows, RectOf(w).Bottom);
            }
        x = Stepper(g, x, y, "Sütun", _cols, minCols, 24, v => SetGrid("cols", v)).Right + gap;
        x = Stepper(g, x, y, "Satır", _rows, minRows, 16, v => SetGrid("rows", v)).Right + gap;

        // 3. satır: slaytlar + seçili widget
        y = row * 2;
        x = 0;
        Txt(g, "SLAYT", F(11, true), Ui.Label2, new RectangleF(S(6), y, S(50), S(ChipH)));
        x = S(54);
        int count = Slides(page).Count;
        for (int i = 0; i < count; i++)
        {
            int index = i;
            x = Chip(g, x, y, (i + 1).ToString(), i == _slide, () => { _slide = index; _selected = ""; Invalidate(); }).Right + S(6);
        }
        x = Chip(g, x, y, "", false, AddSlide, Ui.IcAdd).Right + S(6);
        if (count > 1) x = Chip(g, x, y, "Slaytı sil", false, DeleteSlide, Ui.IcDelete).Right + gap;

        if (SelectedWidget is { } sel)
        {
            var t = Layouts.Widget(sel.Str("type"));
            float rx = Width;
            rx = Chip(g, rx, y, "Sil", false, () => DeleteWidget(sel), Ui.IcDelete, fromRight: true).X - S(6);
            if (sel.Str("type") == "note") rx = Chip(g, rx, y, "Metin", false, () => EditNote(sel), Ui.IcEdit, fromRight: true).X - S(6);
            if (sel.Str("type") == "display") rx = Chip(g, rx, y, "Ekran", false, () => EditDisplay(sel), 0xE7F4, fromRight: true).X - S(6);
            if (sel.Str("type") == "weather")
                rx = Chip(g, rx, y, "Konum", false, () => WeatherDialog.Open(this, _server), 0xE909, fromRight: true).X - S(6);
            if (t != null && t.Styles.Length > 1)
            {
                string style = t.Styles.FirstOrDefault(s => s.id == sel.Str("style")).name ?? t.Styles[0].name;
                var r = Chip(g, rx, y, $"Görünüm: {style}", false, null, Ui.IcTune, fromRight: true);
                AddHit(r, () => StyleMenu(sel, new Point((int)r.X, (int)r.Bottom + 2)));
            }
        }
        else if (Width > S(700))
            Txt(g, count > 1 ? "Telefonda slaytlar arasında dikey kaydırılır" : "Widget'ı sürükleyin; köşesinden boyutlandırın",
                F(12), Ui.Label3, new RectangleF(x, y, Width - x - S(6), S(ChipH)), StringAlignment.Far);

        // Önizleme + palet
        float top = row * 3, paletteW = S(168);
        var area = new RectangleF(0, top, Width - paletteW - S(12), Height - top);
        DrawPalette(g, new RectangleF(Width - paletteW, top, paletteW, Height - top));
        if (area.Width < S(120) || area.Height < S(80)) return;

        // Telefon ekranı (yatay): 2:1 oranında çerçeve
        float fw = area.Width, fh = fw / 2f;
        if (fh > area.Height) { fh = area.Height; fw = fh * 2f; }
        var frame = new RectangleF(area.X + (area.Width - fw) / 2, area.Y, fw, fh);
        Fill(g, frame, 22, Color.FromArgb(0x55, 0, 0, 0));
        Stroke(g, frame, 22, Color.FromArgb(0x30, 255, 255, 255));
        float inset = S(10);
        _grid = RectangleF.Inflate(frame, -inset, -inset);
        _gap = Math.Max(2, Math.Min(S(6), _grid.Width / _cols * 0.12f));
        _cellW = (_grid.Width - _gap * (_cols - 1)) / _cols;
        _cellH = (_grid.Height - _gap * (_rows - 1)) / _rows;

        for (int cy = 0; cy < _rows; cy++)
            for (int cx = 0; cx < _cols; cx++)
                Fill(g, CellRect(new Rectangle(cx, cy, 1, 1)), 5, Color.FromArgb(0x0E, 255, 255, 255));

        foreach (var w in widgets)
        {
            bool dragging = _mode is Mode.Move or Mode.Resize && _moved && ReferenceEquals(w, _dragWidget);
            var r = CellRect(RectOf(w));
            var state = g.Save();
            g.SetClip(r);
            DrawWidget(g, r, w, dragging ? 90 : 255);
            g.Restore(state);
            if (w.Str("id") == _selected && !dragging)
            {
                Stroke(g, RectangleF.Inflate(r, -1, -1), 14, Color.White, S(2));
                var h = Grip(r);
                using var pen = new Pen(Color.White, S(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLine(pen, h.Right - S(6), h.Bottom - S(14), h.Right - S(14), h.Bottom - S(6));
                g.DrawLine(pen, h.Right - S(6), h.Bottom - S(9), h.Right - S(9), h.Bottom - S(6));
            }
            var widget = w;
            AddHit(r, null, () => StyleMenu(widget, MouseAt));
        }

        if (_mode != Mode.None && _moved && !_ghost.IsEmpty)
        {
            var r = CellRect(_ghost);
            var c = _ghostOk ? Ui.Green : Ui.Red;
            Fill(g, r, 14, Color.FromArgb(0x40, c));
            Stroke(g, RectangleF.Inflate(r, -1, -1), 14, c, S(2));
            Txt(g, $"{_ghost.Width}×{_ghost.Height}", F(12, true), Color.White, r, StringAlignment.Center);
        }
        if (widgets.Count == 0 && _mode == Mode.None)
            Txt(g, "Bu slayt boş. Sağdaki listeden bir widget'a tıklayın ya da buraya sürükleyin.", F(14), Ui.Label2, _grid, StringAlignment.Center);
    }

    void DrawBuiltIn(Graphics g, JsonObject page, RectangleF area)
    {
        _grid = RectangleF.Empty;
        string type = page.Str("type");
        string text = type switch
        {
            "audio" => "Şu an çalan, çıkış ve giriş aygıtı, uygulama bazlı ses mikseri.",
            "deck" => "Kısayol butonları. Butonları ve profilleri soldaki Deck sayfasından düzenleyin.",
            "soundpad" => "Ses tuşları. Sesleri soldaki Soundpad sayfasından yönetin.",
            "procs" => "Çalışan uygulamaların işlemci, bellek, ekran kartı ve G/Ç kullanımı.",
            _ => "",
        };
        var card = new RectangleF(area.X, area.Y, area.Width, Math.Min(area.Height, S(150)));
        Glass(g, card);
        var badge = new RectangleF(card.X + S(22), card.Y + (card.Height - S(64)) / 2, S(64), S(64));
        var color = Ui.PaletteAt(page.Int("color"));
        Gradient(g, badge, 18, Ui.Mix(color, Color.White, 0.15f), Ui.Mix(color, Color.Black, 0.2f));
        Symbol(g, page.Str("icon"), 30, Color.White, badge);
        float tx = badge.Right + S(18);
        Txt(g, page.Str("name"), F(20, true), Color.White, new RectangleF(tx, card.Y + S(34), card.Width - tx - S(20), S(30)));
        Txt(g, "Hazır sayfa · " + text, F(13), Ui.Label2, new RectangleF(tx, card.Y + S(66), card.Width - tx - S(20), S(50)),
            StringAlignment.Near, StringAlignment.Near, wrap: true);
        Txt(g, "Kendi düzeninizi kurmak için + ile bir \"Widget sayfası\" ekleyin: saat, hava durumu, işlemci, bellek, depolama ve daha fazlasını istediğiniz boyutta yerleştirebilirsiniz.",
            F(13), Ui.Label3, new RectangleF(S(6), card.Bottom + S(14), area.Width - S(12), S(60)), StringAlignment.Near, StringAlignment.Near, wrap: true);
    }

    void DrawPalette(Graphics g, RectangleF r)
    {
        Glass(g, r, 20);
        Txt(g, "WIDGET'LAR", F(11, true), Ui.Label2, new RectangleF(r.X + S(14), r.Y + S(8), r.Width, S(22)));
        float y = r.Y + S(34), h = Math.Min(S(34), (r.Height - S(42)) / Layouts.Widgets.Length);
        foreach (var t in Layouts.Widgets)
        {
            var item = new RectangleF(r.X + S(8), y, r.Width - S(16), h - S(3));
            bool hot = _mode == Mode.None && item.Contains(MouseAt);
            if (hot || (_mode == Mode.New && _newType == t.Id)) Fill(g, item, 10, Color.FromArgb(0x30, 255, 255, 255));
            float b = Math.Min(S(24), item.Height - S(4));
            var badge = new RectangleF(item.X + S(6), item.Y + (item.Height - b) / 2, b, b);
            Fill(g, badge, 7, Ui.PaletteAt(t.Color));
            Symbol(g, t.Icon, b / K * 0.55f, Color.White, badge);
            Txt(g, t.Name, F(13, true), Color.White, new RectangleF(badge.Right + S(8), item.Y - S(1), item.Right - badge.Right - S(10), item.Height));
            _palette.Add((t.Id, item));
            y += h;
        }
    }

    void Symbol(Graphics g, string name, float size, Color c, RectangleF r)
    {
        var (glyph, icon) = Ui.Symbol(name);
        if (icon != 0) Icon(g, icon, size, c, r);
        else Txt(g, glyph, F(size, false, "Segoe UI Emoji"), c, r, StringAlignment.Center);
    }

    /// <summary>Önizlemedeki widget: telefondaki görünümün sadeleştirilmiş, canlı veriyle beslenen hali.</summary>
    void DrawWidget(Graphics g, RectangleF r, JsonObject w, int alpha)
    {
        var t = Layouts.Widget(w.Str("type"));
        Gradient(g, r, 14, Color.FromArgb(alpha * 0x48 / 255, 255, 255, 255), Color.FromArgb(alpha * 0x28 / 255, 255, 255, 255));
        Stroke(g, r, 14, Color.FromArgb(alpha * 0x30 / 255, 255, 255, 255));
        if (t == null)
        {
            Txt(g, w.Str("type"), F(11), Ui.Label2, r, StringAlignment.Center);
            return;
        }
        var color = Color.FromArgb(alpha, Ui.PaletteAt(t.Color));
        var white = Color.FromArgb(alpha, 255, 255, 255);
        var dim = Color.FromArgb(alpha * 0x99 / 255, 0xEB, 0xEB, 0xF5);
        float k = Math.Clamp(Math.Min(r.Width / S(150), r.Height / S(100)), 0.55f, 1.25f);
        float pad = S(9) * k, b = S(18) * k;
        string style = w.Str("style");

        var (value, sub, frac) = Preview(w.Str("type"), w);
        bool tiny = r.Height < S(52) || r.Width < S(70);

        // Başlık: rozet + ad
        var badge = new RectangleF(r.X + pad, r.Y + pad, b, b);
        Fill(g, badge, 5 * k, color);
        Symbol(g, t.Icon, 10 * k, white, badge);
        if (r.Width > S(84))
            Txt(g, t.Name, F(11 * k, true), white, new RectangleF(badge.Right + S(6) * k, badge.Y - 1, r.Right - badge.Right - pad, b));

        var body = new RectangleF(r.X + pad, badge.Bottom + S(2), r.Width - pad * 2, r.Bottom - badge.Bottom - pad - S(2));
        if (tiny || body.Height < S(14))
        {
            if (r.Width > S(84)) return;
            Txt(g, value, F(11 * k, true), white, new RectangleF(badge.Right + S(4), badge.Y, r.Right - badge.Right - S(6), b));
            return;
        }

        if (w.Str("type") == "clock" && style == "analog")
        {
            float d = Math.Min(body.Width, body.Height);
            var dial = new RectangleF(body.X + (body.Width - d) / 2, body.Y + (body.Height - d) / 2, d, d);
            using var pen = new Pen(white, Math.Max(1.5f, d * 0.04f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawEllipse(pen, dial);
            var now = DateTime.Now;
            float cx = dial.X + d / 2, cy = dial.Y + d / 2;
            void Hand(double turns, float len) =>
                g.DrawLine(pen, cx, cy, cx + (float)Math.Sin(turns * Math.PI * 2) * d * len, cy - (float)Math.Cos(turns * Math.PI * 2) * d * len);
            Hand((now.Hour % 12 + now.Minute / 60.0) / 12, 0.24f);
            Hand(now.Minute / 60.0, 0.36f);
            return;
        }
        if (frac >= 0 && style == "ring")
        {
            float d = Math.Min(body.Width, body.Height) - S(4);
            var ring = new RectangleF(body.X + (body.Width - d) / 2, body.Y + (body.Height - d) / 2, d, d);
            float pw = Math.Max(2, d * 0.11f);
            using (var back = new Pen(Color.FromArgb(alpha * 0x33 / 255, 255, 255, 255), pw)) g.DrawEllipse(back, ring);
            using (var pen = new Pen(color, pw) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                if (frac > 0.005f) g.DrawArc(pen, ring, -90, 360 * Math.Clamp(frac, 0, 1));
            Txt(g, value, F(Math.Max(8, d / K * 0.24f), true), white, ring, StringAlignment.Center);
            return;
        }
        if (style == "graph" && frac >= 0 || w.Str("type") == "net" && style == "graph")
        {
            // Temsili eğri: geçmiş grafiği telefonda çizilir.
            var pts = new List<PointF>();
            float[] shape = { 0.35f, 0.5f, 0.42f, 0.7f, 0.55f, 0.8f, 0.6f, 0.45f, 0.65f, 0.5f };
            for (int i = 0; i < shape.Length; i++)
                pts.Add(new PointF(body.X + body.Width * i / (shape.Length - 1), body.Bottom - body.Height * 0.75f * shape[i]));
            using var pen = new Pen(color, Math.Max(1.5f, S(2) * k)) { LineJoin = LineJoin.Round };
            g.DrawCurve(pen, pts.ToArray(), 0.4f);
            Txt(g, value, F(15 * k, true), white, new RectangleF(body.X, body.Y, body.Width, S(22) * k));
            return;
        }

        float vh = Math.Min(body.Height * 0.6f, S(34) * k);
        Txt(g, value, F(Math.Max(9, vh / K * 0.72f), true), white, new RectangleF(body.X, body.Y, body.Width, vh));
        if (body.Height - vh > S(12))
        {
            bool bar = frac >= 0 && (style == "bar" || w.Str("type") == "volume");
            Txt(g, sub, F(10.5f * k), dim, new RectangleF(body.X, body.Y + vh, body.Width, body.Height - vh - (bar ? S(8) : 0)),
                StringAlignment.Near, StringAlignment.Near, wrap: true);
            if (bar)
            {
                var track = new RectangleF(body.X, body.Bottom - S(5), body.Width, S(5));
                Fill(g, track, 3, Color.FromArgb(alpha * 0x33 / 255, 255, 255, 255));
                float fwid = track.Width * Math.Clamp(frac, 0, 1);
                if (fwid >= 2) Fill(g, new RectangleF(track.X, track.Y, fwid, track.Height), 3, color);
            }
        }
    }

    /// <summary>Widget'ın önizlemede gösterilecek değeri, alt satırı ve (varsa) 0–1 doluluk oranı.</summary>
    (string value, string sub, float frac) Preview(string type, JsonObject w)
    {
        var st = _stats;
        var tr = new System.Globalization.CultureInfo("tr-TR");
        switch (type)
        {
            case "clock":
                return (DateTime.Now.ToString("HH:mm"), w.Str("style") == "big" ? DateTime.Now.ToString("d MMMM dddd", tr) : "", -1);
            case "cpu":
            {
                double u = st?["cpu"].Dbl("usage") ?? 0;
                return ($"{u:0}%", $"{st?["cpu"].Int("threads") ?? 0} iş parçacığı", (float)u / 100);
            }
            case "gpu":
            {
                var gpu = st?["gpu"];
                return gpu == null ? ("—", "Veri yok", 0) : ($"{gpu.Dbl("usage"):0}%", ProcessPanel.Bytes(gpu.Dbl("memUsed")), (float)gpu.Dbl("usage") / 100);
            }
            case "ram":
            {
                double used = st?["ram"].Dbl("used") ?? 0, total = st?["ram"].Dbl("total") ?? 0;
                return (total > 0 ? $"{used / total * 100:0}%" : "—", $"{ProcessPanel.Bytes(used)} / {ProcessPanel.Bytes(total)}", total > 0 ? (float)(used / total) : 0);
            }
            case "net":
                return ("↓ " + ProcessPanel.Speed(st?["net"].Dbl("down") ?? 0), "↑ " + ProcessPanel.Speed(st?["net"].Dbl("up") ?? 0), -1);
            case "disk":
            {
                var d = (st?["disks"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault();
                if (d == null) return ("—", "", 0);
                double total = d.Dbl("total"), free = d.Dbl("free");
                return (d.Str("name"), $"{ProcessPanel.Bytes(free)} boş", total > 0 ? (float)(1 - free / total) : 0);
            }
            case "weather":
            {
                var we = _weather;
                if (we?["ok"]?.GetValue<bool>() != true) return ("—", we.Str("err") is { Length: > 0 } err ? err : "Konum seçilmedi", -1);
                return ($"{we.Dbl("temp"):0}°", $"{WeatherService.Describe(we.Int("code"))} · {we.Str("place")}", -1);
            }
            case "media": return ("♪", "Parça, sanatçı ve oynatma düğmeleri", -1);
            case "volume": return ("Ses", "Ana ses düzeyi", 0.6f);
            case "procs": return (w.Str("style") == "ram" ? "Bellek" : "İşlemci", "En çok kullanan uygulamalar", -1);
            case "sysinfo": return (Environment.MachineName, "Açık kalma süresi, IP", -1);
            case "note": return (w.Str("text") is { Length: > 0 } text ? text : "Not", "", -1);
            case "display":
            {
                string target = w.Str("display") switch { "" => "Birincil ekran", "*" => "Ekran telefonda seçilir", var id => id.Replace(@"\\.\DISPLAY", "Ekran ") };
                if (w.Str("style") == "button")
                    return (w.Int("rw") > 0 ? $"{w.Int("rw")}×{w.Int("rh")}" : "Seçilmedi", target + " · tek dokunuşla geçer", -1);
                return ("Çözünürlük", target + " · desteklenen çözünürlükler listelenir", -1);
            }
            default: return ("", "", -1);
        }
    }
}

/// <summary>Sayfa adı, simgesi ve rengi.</summary>
sealed class PageDialog : DarkForm
{
    readonly TextBox _name = new() { BorderStyle = BorderStyle.FixedSingle, BackColor = Ui.Field, ForeColor = Color.White };
    readonly List<RoundButton> _icons = new();

    public string PageName => _name.Text.Trim().Length > 0 ? _name.Text.Trim() : "Sayfa";
    public string IconName { get; private set; }
    public int ColorIndex { get; private set; }

    public PageDialog(string name, string icon, int color)
    {
        IconName = icon;
        ColorIndex = color;
        Text = "Sayfa";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(S(430), S(470));
        Padding = new Padding(S(16));

        var root = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        _name.Text = name;
        _name.Width = S(396);
        root.Controls.Add(Ui.Section("Ad"));
        root.Controls.Add(_name);
        root.Controls.Add(Ui.Section("Renk"));
        root.Controls.Add(Ui.ColorPicker(color, i => ColorIndex = i, S(30)));
        root.Controls.Add(Ui.Section("Simge"));

        var grid = new FlowLayoutPanel { Width = S(400), Height = S(220), AutoScroll = true };
        foreach (var (symbol, glyph, code) in Ui.Symbols)
        {
            var id = symbol;
            var b = new RoundButton
            {
                Width = S(36), Height = S(36), FlatStyle = FlatStyle.Flat, BackColor = Ui.Field, ForeColor = Color.White,
                UseVisualStyleBackColor = false, Margin = new Padding(0, 0, S(5), S(5)), TabStop = false, Tag = id,
                Text = code != 0 ? char.ConvertFromUtf32(code) : glyph,
                Font = code != 0 ? new Font(Ui.IconFont, 12f) : new Font("Segoe UI Emoji", 10f),
            };
            b.Click += (_, _) => { IconName = id; Mark(); };
            _icons.Add(b);
            grid.Controls.Add(b);
        }
        root.Controls.Add(grid);

        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Width = S(400), Margin = new Padding(0, S(12), 0, 0) };
        var ok = Ui.Btn("Kaydet", Ui.Blue);
        var cancel = Ui.Btn("Vazgeç");
        ok.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        root.Controls.Add(buttons);
        Controls.Add(root);
        AcceptButton = ok;
        CancelButton = cancel;
        Mark();
    }

    void Mark()
    {
        foreach (var b in _icons)
        {
            b.BackColor = (string)b.Tag! == IconName ? Ui.Blue : Ui.Field;
            b.Invalidate();
        }
    }
}

/// <summary>Hava durumu konumu: şehir aranır, sonuçlardan biri seçilir.</summary>
sealed class WeatherDialog : DarkForm
{
    readonly Server _server;
    readonly TextBox _query = new() { BorderStyle = BorderStyle.FixedSingle, BackColor = Ui.Field, ForeColor = Color.White };
    readonly ListBox _results = new() { BorderStyle = BorderStyle.None, BackColor = Ui.Card, ForeColor = Color.White, IntegralHeight = false };
    readonly Label _status = Ui.Lbl("", dim: true, size: 9f);
    readonly CheckBox _fahrenheit = new() { Text = "Fahrenheit (°F) kullan", AutoSize = true, ForeColor = Color.White };
    List<WeatherService.Place> _places = new();

    public static void Open(Control owner, Server server)
    {
        using var d = new WeatherDialog(server);
        d.ShowDialog(owner.FindForm());
    }

    WeatherDialog(Server server)
    {
        _server = server;
        Text = "Hava durumu konumu";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(S(420), S(400));
        Padding = new Padding(S(16));

        var root = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        var current = server.Cfg.WeatherPlace;
        root.Controls.Add(Ui.Lbl(string.IsNullOrWhiteSpace(current) ? "Henüz konum seçilmedi." : "Seçili konum: " + current));
        root.Controls.Add(Ui.Section("Şehir ara"));

        var searchRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        _query.Width = S(300);
        _query.Margin = new Padding(0, S(3), S(8), 0);
        var search = Ui.Btn("Ara", Ui.Blue);
        search.Click += async (_, _) => await Search();
        searchRow.Controls.Add(_query);
        searchRow.Controls.Add(search);
        root.Controls.Add(searchRow);

        _results.Width = S(388);
        _results.Height = S(150);
        _results.Margin = new Padding(0, S(8), 0, 0);
        _results.DoubleClick += (_, _) => Pick();
        root.Controls.Add(_results);
        root.Controls.Add(_status);

        _fahrenheit.Checked = server.Cfg.WeatherFahrenheit;
        _fahrenheit.Margin = new Padding(0, S(6), 0, 0);
        root.Controls.Add(_fahrenheit);
        root.Controls.Add(Ui.Lbl("Veri Open-Meteo'dan alınır; yalnızca seçtiğiniz konumun koordinatları gönderilir.", dim: true, size: 8.5f));

        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Width = S(388), Margin = new Padding(0, S(10), 0, 0) };
        var ok = Ui.Btn("Kaydet", Ui.Blue);
        var cancel = Ui.Btn("Vazgeç");
        var clear = Ui.Btn("Konumu kaldır");
        ok.Click += (_, _) => Pick();
        cancel.Click += (_, _) => Close();
        clear.Click += (_, _) => { _server.SetWeather(null, _fahrenheit.Checked, clear: true); Close(); };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        if (!string.IsNullOrWhiteSpace(current)) buttons.Controls.Add(clear);
        root.Controls.Add(buttons);
        Controls.Add(root);
        CancelButton = cancel;
        _query.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await Search();
        };
    }

    async Task Search()
    {
        var q = _query.Text.Trim();
        if (q.Length < 2) return;
        _status.Text = "Aranıyor…";
        try
        {
            _places = await WeatherService.Search(q);
            if (IsDisposed) return;
            _results.Items.Clear();
            foreach (var p in _places) _results.Items.Add(p.Label);
            if (_places.Count > 0) _results.SelectedIndex = 0;
            _status.Text = _places.Count == 0 ? "Sonuç bulunamadı." : "";
        }
        catch (Exception e)
        {
            if (!IsDisposed) _status.Text = "Arama yapılamadı: " + e.Message;
        }
    }

    /// <summary>Seçili sonucu (yoksa yalnızca birim değişikliğini) kaydeder.</summary>
    void Pick()
    {
        int i = _results.SelectedIndex;
        _server.SetWeather(i >= 0 && i < _places.Count ? _places[i] : null, _fahrenheit.Checked);
        Close();
    }
}

/// <summary>Çözünürlük widget'ı: hangi ekranı yöneteceği ve "tek dokunuş" görünümünde geçilecek çözünürlük.</summary>
sealed class DisplayWidgetDialog : DarkForm
{
    readonly ComboBox _display = new() { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
    readonly ComboBox _mode = new() { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
    readonly List<DisplayService.Display> _displays = DisplayService.List();
    readonly List<string> _ids = new();
    List<DisplayService.Mode> _modes = new();

    public string DisplayId => _ids[Math.Max(0, _display.SelectedIndex)];
    public int PresetW { get; private set; }
    public int PresetH { get; private set; }

    public DisplayWidgetDialog(string display, int rw, int rh, bool button)
    {
        PresetW = rw;
        PresetH = rh;
        Text = "Çözünürlük widget'ı";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(S(420), S(button ? 300 : 230));
        Padding = new Padding(S(16));

        var root = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        foreach (var c in new[] { _display, _mode })
        {
            c.Width = S(388);
            c.BackColor = Ui.Field;
            c.ForeColor = Color.White;
        }

        _ids.Add("*");
        _display.Items.Add("Telefonda seçilsin (bağlı tüm ekranlar)");
        _ids.Add("");
        _display.Items.Add("Birincil ekran");
        foreach (var d in _displays)
        {
            _ids.Add(d.id);
            _display.Items.Add($"{d.name}{(d.primary ? " (birincil)" : "")} · {d.w}×{d.h}");
        }
        if (!_ids.Contains(display))
        {
            _ids.Add(display);
            _display.Items.Add(display.Replace(@"\\.\DISPLAY", "Ekran ") + " (şu an bağlı değil)");
        }
        root.Controls.Add(Ui.Section("Ekran"));
        root.Controls.Add(_display);

        if (button)
        {
            root.Controls.Add(Ui.Section("Dokununca geçilecek çözünürlük"));
            root.Controls.Add(_mode);
            var hint = Ui.Lbl("Telefonda widget'a dokununca ekran bu çözünürlüğe geçer; yeniden dokununca önceki çözünürlüğe döner.", dim: true, size: 9f);
            hint.MaximumSize = new Size(S(388), 0);
            root.Controls.Add(hint);
        }
        else
        {
            var hint = Ui.Lbl("Widget, seçilen ekranın Windows'un bildirdiği çözünürlüklerini listeler; dokunulan çözünürlüğe geçilir.", dim: true, size: 9f);
            hint.MaximumSize = new Size(S(388), 0);
            hint.Margin = new Padding(0, S(10), 0, 0);
            root.Controls.Add(hint);
        }

        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Width = S(388), Margin = new Padding(0, S(14), 0, 0) };
        var ok = Ui.Btn("Kaydet", Ui.Blue);
        var cancel = Ui.Btn("Vazgeç");
        ok.Click += (_, _) =>
        {
            if (button && _mode.SelectedIndex >= 0 && _mode.SelectedIndex < _modes.Count)
            {
                PresetW = _modes[_mode.SelectedIndex].w;
                PresetH = _modes[_mode.SelectedIndex].h;
            }
            DialogResult = DialogResult.OK;
            Close();
        };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        root.Controls.Add(buttons);
        Controls.Add(root);
        AcceptButton = ok;
        CancelButton = cancel;

        _display.SelectedIndexChanged += (_, _) => FillModes();
        _display.SelectedIndex = Math.Max(0, _ids.IndexOf(display));
        FillModes();
    }

    /// <summary>Seçili ekranın çözünürlükleri; "telefonda seçilsin" ve "birincil" için birincil ekranınkiler.</summary>
    void FillModes()
    {
        string id = DisplayId;
        var d = _displays.FirstOrDefault(x => x.id == id) ?? _displays.FirstOrDefault(x => x.primary);
        _modes = d?.modes.ToList() ?? new();
        if (PresetW > 0 && !_modes.Any(m => m.w == PresetW && m.h == PresetH)) _modes.Insert(0, new DisplayService.Mode(PresetW, PresetH));
        _mode.Items.Clear();
        foreach (var m in _modes) _mode.Items.Add($"{m.w} × {m.h}{(d != null && m.w == d.w && m.h == d.h ? "  (şu anki)" : "")}");
        int sel = _modes.FindIndex(m => m.w == PresetW && m.h == PresetH);
        if (_mode.Items.Count > 0) _mode.SelectedIndex = Math.Max(0, sel);
    }
}
