using System.Drawing;
using System.Text.Json.Nodes;
using System.Windows.Forms;

namespace WebiDeck;

/// <summary>
/// PC'den deck yönetimi; telefondaki Deck sayfasının düzenleme görünümüyle aynı düzen:
/// profil çipleri, satır/sütun ayarı ve buton ızgarası. Butonlar sürüklenerek taşınır.
/// Her değişiklik telefona anında gider.
/// </summary>
sealed class DeckPanel : Canvas
{
    readonly Server _server;
    // Sayfa hiç açılmadıysa denetimin tutamacı yoktur; bu yüzden BeginInvoke yerine arayüz bağlamı kullanılır.
    readonly SynchronizationContext _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
    readonly Dictionary<string, Image?> _icons = new();
    readonly ContextMenuStrip _menu = new();
    JsonObject _doc = Empty();
    string _sel = "";

    static JsonObject Empty() => new() { ["current"] = "", ["profiles"] = new JsonArray() };

    public DeckPanel(Server server)
    {
        _server = server;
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

    static JsonObject Buttons(JsonObject profile)
    {
        if (profile["buttons"] is JsonObject b) return b;
        var created = new JsonObject();
        profile["buttons"] = created;
        return created;
    }

    void Reload()
    {
        try { _doc = JsonNode.Parse(_server.Store.Get("deck") ?? "")?.AsObject() ?? Empty(); }
        catch { _doc = Empty(); }
        FixSelection();
        Invalidate();
    }

    void FixSelection()
    {
        var ids = Profiles.OfType<JsonObject>().Select(p => p.Str("id")).ToList();
        if (!ids.Contains(_sel)) _sel = _doc.Str("current");
        if (!ids.Contains(_sel)) _sel = ids.FirstOrDefault() ?? "";
    }

    void Commit()
    {
        _server.Store.Set("deck", _doc.ToJsonString(), this);
        Invalidate();
    }

    // --- Profil işlemleri

    void AddProfile()
    {
        var name = PromptDialog.Ask(this, "Yeni profil", $"Profil {Profiles.Count + 1}");
        if (name == null) return;
        var id = Guid.NewGuid().ToString();
        Profiles.Add(new JsonObject { ["id"] = id, ["name"] = name, ["rows"] = 3, ["cols"] = 4, ["buttons"] = new JsonObject() });
        if (_doc.Str("current") == "") _doc["current"] = id;
        _sel = id;
        Commit();
    }

    void RenameProfile()
    {
        var p = Selected;
        if (p == null) return;
        var name = PromptDialog.Ask(this, "Profil adı", p.Str("name"));
        if (name == null) return;
        p["name"] = name;
        Commit();
    }

    void DeleteProfile()
    {
        var p = Selected;
        if (p == null) return;
        if (Profiles.Count <= 1) { MessageBox.Show(this, "En az bir profil kalmalı.", "WebiDeck"); return; }
        if (MessageBox.Show(this, $"\"{p.Str("name")}\" profili ve içindeki tüm butonlar silinsin mi?", "Profili sil",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        Profiles.Remove(p);
        if (_doc.Str("current") == _sel) _doc["current"] = Profiles.OfType<JsonObject>().First().Str("id");
        _sel = "";
        FixSelection();
        Commit();
    }

    void SetSize(string field, int value)
    {
        var p = Selected;
        if (p == null) return;
        p[field] = value;
        Commit();
    }

    void ShowOnPhone()
    {
        if (Selected == null) return;
        _doc["current"] = _sel;
        Commit();
        _server.Navigate("deck", _sel);
    }

    // --- Buton işlemleri

    void EditCell(string key)
    {
        var p = Selected;
        if (p == null) return;
        var buttons = Buttons(p);
        using var d = new ButtonDialog(buttons[key] as JsonObject, Profiles.OfType<JsonObject>().Select(x => (x.Str("id"), x.Str("name"))));
        if (d.ShowDialog(this) != DialogResult.OK) return;
        if (d.Deleted) buttons.Remove(key);
        else if (d.Result != null) buttons[key] = d.Result;
        Commit();
    }

    void DeleteCell(string key)
    {
        var p = Selected;
        if (p == null) return;
        Buttons(p).Remove(key);
        Commit();
    }

    void CellMenu(string key)
    {
        var menu = _menu;
        menu.Items.Clear();
        menu.Items.Add("Düzenle", null, (_, _) => EditCell(key));
        menu.Items.Add("Sil", null, (_, _) => DeleteCell(key));
        menu.Show(this, MouseAt);
    }

    /// <summary>Sürüklenen buton bırakıldığı hücreye taşınır; hücre doluysa ikisi yer değiştirir.</summary>
    protected override void OnDrop(object source, object target)
    {
        var p = Selected;
        if (p == null || source is not string from || target is not string to) return;
        var buttons = Buttons(p);
        JsonNode? a = buttons[from], b = buttons[to];
        if (a == null) return;
        buttons.Remove(from);
        buttons.Remove(to);
        buttons[to] = a;
        if (b != null) buttons[from] = b;
        Commit();
    }

    Image? AppIcon(string path)
    {
        if (_icons.TryGetValue(path, out var img)) return img;
        _icons[path] = null;
        Task.Run(() =>
        {
            var b64 = Shell.IconPng(path);
            if (b64 == "") return;
            var loaded = Image.FromStream(new MemoryStream(Convert.FromBase64String(b64)));
            _ui.Post(_ => { if (!IsDisposed) { _icons[path] = loaded; Invalidate(); } }, null);
        });
        return null;
    }

    // --- Çizim

    protected override void Draw(Graphics g)
    {
        var p = Selected;
        float gap = S(10), y = 0;

        // 1. satır: profiller + telefonda göster
        var show = Chip(g, Width, y, "Telefonda göster", false, p != null ? ShowOnPhone : (Action?)null, Ui.IcPhone, fromRight: true);
        float x = 0, limit = show.X - S(8) - S(46);
        foreach (var prof in Profiles.OfType<JsonObject>())
        {
            string id = prof.Str("id");
            if (x > limit - S(60)) break;
            var r = Chip(g, x, y, prof.Str("name", "Profil"), id == _sel, () => { _sel = id; Invalidate(); });
            x = r.Right + S(8);
        }
        Chip(g, x, y, "", false, AddProfile, Ui.IcAdd);

        if (p == null)
        {
            var area = new RectangleF(0, S(60), Width, Height - S(60));
            Icon(g, Ui.IcGrid, 40, Ui.Label3, new RectangleF(0, area.Y + area.Height / 2 - S(90), Width, S(50)));
            Txt(g, "Henüz profil yok", F(20, true), Color.White, new RectangleF(0, area.Y + area.Height / 2 - S(34), Width, S(30)), StringAlignment.Center);
            Txt(g, "Telefon bağlanınca profiller buraya gelir; ya da + ile yeni bir profil oluşturun.", F(14), Ui.Label2,
                new RectangleF(0, area.Y + area.Height / 2, Width, S(24)), StringAlignment.Center);
            return;
        }

        // 2. satır: ızgara boyutu ve profil eylemleri
        y += S(ChipH) + gap;
        int rows = Math.Clamp(p.Int("rows", 3), 1, 6), cols = Math.Clamp(p.Int("cols", 4), 1, 8);
        x = Stepper(g, 0, y, "Satır", rows, 1, 6, v => SetSize("rows", v)).Right + gap;
        x = Stepper(g, x, y, "Sütun", cols, 1, 8, v => SetSize("cols", v)).Right + gap;
        x = Chip(g, x, y, "Yeniden adlandır", false, RenameProfile, Ui.IcEdit).Right + gap;
        if (Profiles.Count > 1) x = Chip(g, x, y, "Profili sil", false, DeleteProfile, Ui.IcDelete).Right + gap;
        if (Width - x > S(230))
            Txt(g, "Taşımak için butonu sürükleyin", F(13), Ui.Label3, new RectangleF(x, y, Width - x, S(ChipH)), StringAlignment.Far);

        // Izgara
        y += S(ChipH) + gap;
        float w = (Width - gap * (cols - 1)) / cols, h = (Height - y - gap * (rows - 1)) / rows;
        if (w < 4 || h < 4) return;
        var buttons = Buttons(p);
        string? dragKey = DragTag as string;
        RectangleF dragRect = default;

        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                string key = $"{r},{c}";
                var rect = new RectangleF(c * (w + gap), y + r * (h + gap), w, h);
                var b = buttons[key] as JsonObject;
                bool target = dragKey != null && dragKey != key && rect.Contains(MouseAt);
                if (key == dragKey)
                {
                    dragRect = rect;
                    Fill(g, rect, 22, Color.FromArgb(0x0D, 255, 255, 255));
                }
                else if (b == null) EmptyTile(g, rect, Hot(rect) || target);
                else
                {
                    DrawButton(g, rect, b);
                    if (Hot(rect)) Fill(g, rect, 22, Color.FromArgb(0x1C, 255, 255, 255));
                }
                if (target) Stroke(g, RectangleF.Inflate(rect, -S(1), -S(1)), 21, Color.White, S(2.5f));
                AddHit(rect, () => EditCell(key), b != null ? () => CellMenu(key) : null, key, drag: b != null);
            }

        // Sürüklenen buton imlecin altında, tutulduğu noktadan asılı çizilir.
        if (dragKey != null && buttons[dragKey] is JsonObject dragged && dragRect.Width > 0)
        {
            var ghost = dragRect;
            ghost.Offset(MouseAt.X - DownAt.X, MouseAt.Y - DownAt.Y);
            ghost.Inflate(-w * 0.03f, -h * 0.03f);
            Fill(g, RectangleF.Inflate(ghost, S(3), S(3)), 24, Color.FromArgb(0x50, 0, 0, 0));
            DrawButton(g, ghost, dragged);
            Stroke(g, ghost, 22, Color.FromArgb(0xB0, 255, 255, 255), S(1.5f));
        }
    }

    void DrawButton(Graphics g, RectangleF rect, JsonObject b)
    {
        string iconType = b.Str("iconType", "sym"), icon = b.Str("icon"), label = b.Str("label");
        Tile(g, rect, Ui.PaletteAt(b.Int("color")), neutral: iconType == "app");

        bool compact = rect.Height < S(76);
        float size = Math.Clamp(Math.Min(rect.Width, rect.Height) / K * (compact ? 0.5f : 0.4f), 20, 64);
        var labelFont = F(12, true);
        bool hasLabel = label.Trim().Length > 0 && !compact;
        float labelH = hasLabel ? Math.Min(Measure(g, label, labelFont, rect.Width - S(12)).Height, labelFont.GetHeight(g) * 2) : 0;
        float total = S(size) + (hasLabel ? S(6) + labelH : 0);
        var iconRect = new RectangleF(rect.X, rect.Y + (rect.Height - total) / 2, rect.Width, S(size));

        var img = iconType == "app" ? AppIcon(icon) : null;
        if (img != null)
        {
            float s = S(size) * 1.15f;
            g.DrawImage(img, iconRect.X + (iconRect.Width - s) / 2, iconRect.Y + (iconRect.Height - s) / 2, s, s);
        }
        else if (iconType == "emoji")
            Txt(g, icon, F(size * 0.8f, false, "Segoe UI Emoji"), Color.White, iconRect, StringAlignment.Center);
        else
        {
            var (glyph, code) = iconType == "app" ? ("", Ui.IcApps) : Ui.Symbol(icon);
            if (code != 0) Icon(g, code, size * 0.82f, Color.White, iconRect);
            else Txt(g, glyph, F(size * 0.8f, false, "Segoe UI Emoji"), Color.White, iconRect, StringAlignment.Center);
        }
        if (hasLabel)
            Txt(g, label, labelFont, Color.White, new RectangleF(rect.X + S(6), iconRect.Bottom + S(6), rect.Width - S(12), labelH + 1),
                StringAlignment.Center, StringAlignment.Near, wrap: true);
    }
}
