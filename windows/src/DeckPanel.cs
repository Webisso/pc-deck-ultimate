using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Text.Json.Nodes;
using System.Windows.Forms;

namespace PCDeck;

/// <summary>PC'den deck yönetimi: profiller, ızgara boyutu ve butonlar. Her değişiklik telefona anında gider.</summary>
sealed class DeckPanel : UserControl
{
    readonly Server _server;
    // Sekme hiç açılmadıysa denetimin tutamacı yoktur; bu yüzden BeginInvoke yerine arayüz bağlamı kullanılır.
    readonly SynchronizationContext _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
    readonly ListBox _list = new()
    {
        Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, IntegralHeight = false,
        BackColor = Ui.Card, ForeColor = Color.White, Font = new Font("Segoe UI", 11f),
    };
    readonly NumericUpDown _rows = new() { Minimum = 1, Maximum = 6, Width = 60 };
    readonly NumericUpDown _cols = new() { Minimum = 1, Maximum = 8, Width = 60 };
    readonly GridView _grid;
    readonly List<string> _ids = new();
    JsonObject _doc = Empty();
    string _sel = "";
    bool _loading;

    static JsonObject Empty() => new() { ["current"] = "", ["profiles"] = new JsonArray() };

    public DeckPanel(Server server)
    {
        _server = server;
        Dock = DockStyle.Fill;
        BackColor = Ui.Bg;
        int S(int v) => LogicalToDeviceUnits(v);

        _grid = new GridView(() => Selected, EditCell) { Dock = DockStyle.Fill };

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(S(12), 0, 0, S(10)), WrapContents = false };
        var show = Ui.Btn("Telefonda göster", Ui.Blue);
        show.Margin = new Padding(S(12), 0, 0, 0);
        _rows.Margin = _cols.Margin = new Padding(0, 3, S(14), 0);
        top.Controls.AddRange(new Control[] { Ui.Lbl("Satır", true), _rows, Ui.Lbl("Sütun", true), _cols, show });

        var left = new Panel { Dock = DockStyle.Left, Width = S(200) };
        var leftButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, S(8), 0, 0) };
        Button add = Ui.Btn("Yeni"), rename = Ui.Btn("Ad"), del = Ui.Btn("Sil");
        leftButtons.Controls.AddRange(new Control[] { add, rename, del });
        left.Controls.Add(_list);
        left.Controls.Add(leftButtons);
        left.Controls.Add(new Label { Text = "PROFİLLER", Dock = DockStyle.Top, Height = S(24), ForeColor = Ui.Gray, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold) });

        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(_grid);
        right.Controls.Add(top);
        Controls.Add(right);
        Controls.Add(left);

        _list.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _list.SelectedIndex < 0) return;
            _sel = _ids[_list.SelectedIndex];
            ShowSize();
            _grid.Invalidate();
        };
        _rows.ValueChanged += (_, _) => Resize2();
        _cols.ValueChanged += (_, _) => Resize2();
        add.Click += (_, _) => AddProfile();
        rename.Click += (_, _) => RenameProfile();
        del.Click += (_, _) => DeleteProfile();
        show.Click += (_, _) =>
        {
            if (Selected == null) return;
            _doc["current"] = _sel;
            Commit();
            _server.Navigate(2, _sel);
        };

        _server.Store.Changed += OnStoreChanged;
        Disposed += (_, _) => _server.Store.Changed -= OnStoreChanged;
        Reload();
    }

    void OnStoreChanged(string kind, object? source)
    {
        if (kind != "deck" || ReferenceEquals(source, this)) return;
        _ui.Post(_ => { if (!IsDisposed) Reload(); }, null);
    }

    JsonArray Profiles
    {
        get
        {
            if (_doc["profiles"] is JsonArray a) return a;
            var created = new JsonArray();
            _doc["profiles"] = created;
            return created;
        }
    }

    JsonObject? Selected => Profiles.OfType<JsonObject>().FirstOrDefault(p => p.Str("id") == _sel);

    void Reload()
    {
        try { _doc = JsonNode.Parse(_server.Store.Get("deck") ?? "")?.AsObject() ?? Empty(); }
        catch { _doc = Empty(); }
        Refill();
    }

    void Refill()
    {
        _loading = true;
        _list.Items.Clear();
        _ids.Clear();
        foreach (var p in Profiles.OfType<JsonObject>())
        {
            _ids.Add(p.Str("id"));
            _list.Items.Add(p.Str("name", "Profil"));
        }
        if (!_ids.Contains(_sel)) _sel = _doc.Str("current");
        if (!_ids.Contains(_sel)) _sel = _ids.FirstOrDefault() ?? "";
        _list.SelectedIndex = _ids.IndexOf(_sel);
        _loading = false;
        ShowSize();
        _grid.Invalidate();
    }

    void ShowSize()
    {
        _loading = true;
        var p = Selected;
        _rows.Enabled = _cols.Enabled = p != null;
        _rows.Value = Math.Clamp(p.Int("rows", 3), 1, 6);
        _cols.Value = Math.Clamp(p.Int("cols", 4), 1, 8);
        _loading = false;
    }

    void Resize2()
    {
        var p = Selected;
        if (_loading || p == null) return;
        p["rows"] = (int)_rows.Value;
        p["cols"] = (int)_cols.Value;
        Commit();
        _grid.Invalidate();
    }

    void Commit() => _server.Store.Set("deck", _doc.ToJsonString(), this);

    void AddProfile()
    {
        var name = PromptDialog.Ask(this, "Yeni profil", $"Profil {Profiles.Count + 1}");
        if (name == null) return;
        var id = Guid.NewGuid().ToString();
        Profiles.Add(new JsonObject { ["id"] = id, ["name"] = name, ["rows"] = 3, ["cols"] = 4, ["buttons"] = new JsonObject() });
        if (_doc.Str("current") == "") _doc["current"] = id;
        _sel = id;
        Commit();
        Refill();
    }

    void RenameProfile()
    {
        var p = Selected;
        if (p == null) return;
        var name = PromptDialog.Ask(this, "Profil adı", p.Str("name"));
        if (name == null) return;
        p["name"] = name;
        Commit();
        Refill();
    }

    void DeleteProfile()
    {
        var p = Selected;
        if (p == null) return;
        if (Profiles.Count <= 1) { MessageBox.Show(this, "En az bir profil kalmalı.", "PC Deck"); return; }
        if (MessageBox.Show(this, $"\"{p.Str("name")}\" profili ve içindeki tüm butonlar silinsin mi?", "Profili sil",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        Profiles.Remove(p);
        if (_doc.Str("current") == _sel) _doc["current"] = Profiles.OfType<JsonObject>().First().Str("id");
        _sel = "";
        Commit();
        Refill();
    }

    void EditCell(string key)
    {
        var p = Selected;
        if (p == null) return;
        if (p["buttons"] is not JsonObject buttons)
        {
            buttons = new JsonObject();
            p["buttons"] = buttons;
        }
        var existing = buttons[key] as JsonObject;
        using var d = new ButtonDialog(existing, Profiles.OfType<JsonObject>().Select(x => (x.Str("id"), x.Str("name"))));
        if (d.ShowDialog(this) != DialogResult.OK) return;
        if (d.Deleted) buttons.Remove(key);
        else if (d.Result != null) buttons[key] = d.Result;
        Commit();
        _grid.Invalidate();
    }

    /// <summary>Seçili profilin ızgarasını çizer; bir hücreye tıklanınca düzenleyiciyi açar.</summary>
    sealed class GridView : Control
    {
        readonly Func<JsonObject?> _profile;
        readonly Action<string> _onCell;
        readonly Dictionary<string, Image?> _icons = new();

        public GridView(Func<JsonObject?> profile, Action<string> onCell)
        {
            _profile = profile;
            _onCell = onCell;
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Ui.Bg;
            Cursor = Cursors.Hand;
        }

        (int rows, int cols, float w, float h, float gap, float left) Layout2(JsonObject p)
        {
            int rows = Math.Clamp(p.Int("rows", 3), 1, 6), cols = Math.Clamp(p.Int("cols", 4), 1, 8);
            float gap = LogicalToDeviceUnits(8), left = LogicalToDeviceUnits(12);
            float w = (Width - left - gap * (cols - 1)) / cols, h = (Height - gap * (rows - 1)) / rows;
            return (rows, cols, w, h, gap, left);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            var p = _profile();
            if (p == null) return;
            var (rows, cols, w, h, gap, left) = Layout2(p);
            int c = (int)((e.X - left) / (w + gap)), r = (int)(e.Y / (h + gap));
            if (e.X >= left && c < cols && r < rows) _onCell($"{r},{c}");
        }

        Image? Icon(string path)
        {
            if (_icons.TryGetValue(path, out var img)) return img;
            _icons[path] = null;
            Task.Run(() =>
            {
                var b64 = Shell.IconPng(path);
                if (b64 == "") return;
                var loaded = Image.FromStream(new MemoryStream(Convert.FromBase64String(b64)));
                try { BeginInvoke(() => { _icons[path] = loaded; Invalidate(); }); } catch { }
            });
            return null;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var p = _profile();
            using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
            if (p == null)
            {
                using var f = new Font("Segoe UI", 11f);
                using var b = new SolidBrush(Ui.Gray);
                g.DrawString("Henüz profil yok. Telefon bağlanınca profiller buraya gelir;\nya da soldan \"Yeni\" ile bir profil oluşturun.", f, b, ClientRectangle, center);
                return;
            }
            var (rows, cols, w, h, gap, left) = Layout2(p);
            float radius = LogicalToDeviceUnits(14);
            float glyphSize = Math.Clamp(Math.Min(w, h) * 0.26f, 10f, 40f);
            using var glyphFont = new Font("Segoe UI Emoji", glyphSize, GraphicsUnit.Pixel);
            using var labelFont = new Font("Segoe UI", 9f, FontStyle.Bold);
            using var white = new SolidBrush(Color.White);
            var buttons = p["buttons"] as JsonObject;

            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    var rect = new RectangleF(left + c * (w + gap), r * (h + gap), w, h);
                    using var path = Ui.Rounded(rect, radius);
                    var b = buttons?[$"{r},{c}"] as JsonObject;
                    if (b == null)
                    {
                        using var fill = new SolidBrush(Color.FromArgb(36, 36, 38));
                        using var pen = new Pen(Color.FromArgb(70, 70, 74)) { DashStyle = DashStyle.Dash };
                        using var plus = new SolidBrush(Color.FromArgb(110, 110, 116));
                        g.FillPath(fill, path);
                        g.DrawPath(pen, path);
                        g.DrawString("+", glyphFont, plus, rect, center);
                        continue;
                    }

                    string iconType = b.Str("iconType", "sym"), icon = b.Str("icon"), label = b.Str("label");
                    var color = iconType == "app" ? Color.FromArgb(72, 72, 76) : Ui.PaletteAt(b.Int("color"));
                    using (var grad = new LinearGradientBrush(rect, ControlPaint.Light(color, 0.15f), ControlPaint.Dark(color, 0.12f), 90f))
                        g.FillPath(grad, path);

                    bool hasLabel = label.Length > 0 && h > LogicalToDeviceUnits(54);
                    float labelH = hasLabel ? labelFont.GetHeight(g) * 1.3f : 0;
                    var iconArea = new RectangleF(rect.X, rect.Y + 4, rect.Width, rect.Height - labelH - 8);
                    var img = iconType == "app" ? Icon(icon) : null;
                    if (img != null)
                    {
                        float s = Math.Min(iconArea.Width, iconArea.Height) * 0.55f;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(img, iconArea.X + (iconArea.Width - s) / 2, iconArea.Y + (iconArea.Height - s) / 2, s, s);
                    }
                    else
                    {
                        string glyph = iconType == "emoji" ? icon : iconType == "app" ? "▦" : Ui.Glyph(icon);
                        g.DrawString(glyph, glyphFont, white, iconArea, center);
                    }
                    if (hasLabel)
                        g.DrawString(label, labelFont, white, new RectangleF(rect.X + 4, rect.Bottom - labelH - 6, rect.Width - 8, labelH), center);
                }
        }
    }
}
