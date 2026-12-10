using System.Drawing;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using NAudio.CoreAudioApi;

namespace WebiDeck;

/// <summary>
/// PC'den soundpad yönetimi; telefondaki Soundpad sayfasıyla aynı düzen: renkli tuş ızgarası,
/// üstte durdur / ayarlar / düzenle. Tuşa tıklayınca ses çalar; düzenleme kipinde ya da sağ tıkla
/// düzenlenir, sürükleyerek sıralanır. Değişiklikler telefona anında gider.
/// </summary>
sealed class SoundPanel : Canvas
{
    public const string AudioFilter = "Ses dosyaları|*.mp3;*.wav;*.m4a;*.aac;*.wma;*.flac;*.ogg;*.opus;*.mp4|Tüm dosyalar|*.*";

    readonly Server _server;
    readonly SynchronizationContext _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
    readonly ContextMenuStrip _menu = new();
    JsonArray _doc = new();
    bool _editing;
    float _scroll, _maxScroll;

    public SoundPanel(Server server)
    {
        _server = server;
        _server.Store.Changed += OnStoreChanged;
        Disposed += (_, _) => _server.Store.Changed -= OnStoreChanged;
        Reload();
    }

    void OnStoreChanged(string kind, object? source)
    {
        if (kind != "sounds" || ReferenceEquals(source, this)) return;
        _ui.Post(_ => { if (!IsDisposed) Reload(); }, null);
    }

    void Reload()
    {
        try { _doc = JsonNode.Parse(_server.Store.Get("sounds") ?? "")?.AsArray() ?? new JsonArray(); }
        catch { _doc = new JsonArray(); }
        Invalidate();
    }

    void Commit()
    {
        _server.Store.Set("sounds", _doc.ToJsonString(), this);
        Invalidate();
    }

    JsonObject? Find(string id) => _doc.OfType<JsonObject>().FirstOrDefault(s => s.Str("id") == id);

    // --- İşlemler

    void AddSounds()
    {
        using var d = new OpenFileDialog { Title = "Ses dosyası seç", Filter = AudioFilter, Multiselect = true };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        foreach (var file in d.FileNames)
        {
            var name = Path.GetFileNameWithoutExtension(file);
            _doc.Add(new JsonObject
            {
                ["id"] = Guid.NewGuid().ToString(), ["name"] = name.Length > 30 ? name[..30] : name, ["path"] = file,
                ["vol"] = 1.0, ["color"] = _doc.Count,
            });
        }
        _scroll = float.MaxValue; // yeni eklenenler görünsün
        Commit();
    }

    void Edit(string id)
    {
        var s = Find(id);
        if (s == null) return;
        using var d = new SoundDialog(s, _server);
        if (d.ShowDialog(this) != DialogResult.OK) return;
        int i = _doc.IndexOf(s);
        if (d.Deleted) _doc.RemoveAt(i);
        else _doc[i] = d.Result;
        Commit();
    }

    void Delete(string id)
    {
        var s = Find(id);
        if (s == null) return;
        if (MessageBox.Show(this, $"\"{s.Str("name")}\" kaldırılsın mı? (Dosya silinmez.)", "Sesi kaldır",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        _doc.Remove(s);
        Commit();
    }

    void Play(string id)
    {
        var s = Find(id);
        if (s == null) return;
        string path = s.Str("path");
        float vol = (float)s.Dbl("vol", 1);
        Task.Run(() =>
        {
            var err = _server.Sound.Play(path, vol);
            if (err != null) _ui.Post(_ => { if (!IsDisposed) MessageBox.Show(this, err, "Ses çalınamadı"); }, null);
        });
    }

    void PadMenu(string id)
    {
        _menu.Items.Clear();
        _menu.Items.Add("Çal", null, (_, _) => Play(id));
        _menu.Items.Add("Düzenle", null, (_, _) => Edit(id));
        _menu.Items.Add("Kaldır", null, (_, _) => Delete(id));
        _menu.Show(this, MouseAt);
    }

    void OpenSettings()
    {
        using var d = new SoundSettingsDialog(_server);
        d.ShowDialog(this);
    }

    /// <summary>Sürüklenen tuş, bırakıldığı tuşun sırasına geçer.</summary>
    protected override void OnDrop(object source, object target)
    {
        if (source is not string from || target is not string to) return;
        var a = Find(from);
        var b = Find(to);
        if (a == null || b == null) return;
        int index = _doc.IndexOf(b);
        _doc.Remove(a);
        _doc.Insert(Math.Min(index, _doc.Count), a);
        Commit();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        _scroll -= e.Delta / 120f * S(60);
        Invalidate();
    }

    // --- Çizim

    protected override void Draw(Graphics g)
    {
        float gap = S(10), top = S(ChipH) + gap;

        Txt(g, "Soundpad", F(22, true), Color.White, new RectangleF(S(6), 0, S(200), S(ChipH)));
        float x = Width;
        x = Chip(g, x, 0, _editing ? "Bitti" : "Düzenle", _editing, () => { _editing = !_editing; Invalidate(); }, fromRight: true).X - S(8);
        x = Chip(g, x, 0, "Ayarlar", false, OpenSettings, Ui.IcTune, fromRight: true).X - S(8);
        x = Chip(g, x, 0, "Durdur", false, _server.Sound.StopAll, Ui.IcStop, fromRight: true).X - S(8);
        if (x > S(360)) Chip(g, x, 0, "Telefonda göster", false, () => _server.Navigate("soundpad"), Ui.IcPhone, fromRight: true);

        var sounds = _doc.OfType<JsonObject>().ToList();
        if (sounds.Count == 0)
        {
            float cy = top + (Height - top) / 2;
            Wave(g, new RectangleF(0, cy - S(96), Width, S(48)), Ui.Label3);
            Txt(g, "Henüz ses yok", F(20, true), Color.White, new RectangleF(0, cy - S(36), Width, S(30)), StringAlignment.Center);
            Txt(g, "PC'deki bir ses dosyasını seçerek başlayın", F(14), Ui.Label2, new RectangleF(0, cy - S(4), Width, S(24)), StringAlignment.Center);
            var size = Measure(g, "Ses ekle", F(14, true));
            float w = S(14) * 2 + S(16) + S(6) + size.Width;
            Chip(g, (Width - w) / 2, cy + S(36), "Ses ekle", true, AddSounds, Ui.IcAdd);
            return;
        }

        // Izgara: telefondaki gibi en az 120 genişlikte, 1.2 oranlı tuşlar; sonda "ekle" tuşu.
        int cols = Math.Max(1, (int)((Width + gap) / (S(120) + gap)));
        float cw = (Width - gap * (cols - 1)) / cols, ch = cw / 1.2f;
        int count = sounds.Count + 1, rows = (count + cols - 1) / cols;
        var view = new RectangleF(0, top, Width, Height - top);
        _maxScroll = Math.Max(0, rows * (ch + gap) - gap - view.Height);
        _scroll = Math.Clamp(_scroll, 0, _maxScroll);

        string? dragId = DragTag as string;
        RectangleF dragRect = default;
        JsonObject? dragged = null;
        g.SetClip(view);
        for (int i = 0; i < count; i++)
        {
            var rect = new RectangleF(i % cols * (cw + gap), top - _scroll + i / cols * (ch + gap), cw, ch);
            if (rect.Bottom < view.Top || rect.Top > view.Bottom) continue;
            var hit = RectangleF.Intersect(rect, view);
            if (i == sounds.Count)
            {
                EmptyTile(g, rect, Hot(hit));
                AddHit(hit, AddSounds);
                continue;
            }
            var s = sounds[i];
            string id = s.Str("id");
            bool target = dragId != null && dragId != id && hit.Contains(MouseAt);
            if (id == dragId)
            {
                dragRect = rect;
                dragged = s;
                Fill(g, rect, 22, Color.FromArgb(0x0D, 255, 255, 255));
            }
            else
            {
                DrawPad(g, rect, s);
                if (Hot(hit)) Fill(g, rect, 22, Color.FromArgb(0x1C, 255, 255, 255));
            }
            if (target) Stroke(g, RectangleF.Inflate(rect, -S(1), -S(1)), 21, Color.White, S(2.5f));
            AddHit(hit, () => { if (_editing) Edit(id); else Play(id); }, () => PadMenu(id), id, drag: true);
        }
        g.ResetClip();

        if (dragged != null)
        {
            var ghost = dragRect;
            ghost.Offset(MouseAt.X - DownAt.X, MouseAt.Y - DownAt.Y);
            ghost.Inflate(-cw * 0.03f, -ch * 0.03f);
            Fill(g, RectangleF.Inflate(ghost, S(3), S(3)), 24, Color.FromArgb(0x50, 0, 0, 0));
            DrawPad(g, ghost, dragged);
            Stroke(g, ghost, 22, Color.FromArgb(0xB0, 255, 255, 255), S(1.5f));
        }
    }

    void DrawPad(Graphics g, RectangleF rect, JsonObject s)
    {
        Tile(g, rect, Ui.PaletteAt(s.Int("color")));
        var font = F(12, true);
        string name = s.Str("name");
        float labelH = Math.Min(Measure(g, name, font, rect.Width - S(16)).Height, font.GetHeight(g) * 2);
        float icon = S(30), total = icon + S(6) + labelH, y = rect.Y + (rect.Height - total) / 2;
        Wave(g, new RectangleF(rect.X, y, rect.Width, icon), Color.White);
        Txt(g, name, font, Color.White, new RectangleF(rect.X + S(8), y + icon + S(6), rect.Width - S(16), labelH + 1),
            StringAlignment.Center, StringAlignment.Near, wrap: true);
        if (_editing)
        {
            var badge = new RectangleF(rect.Right - S(28), rect.Y + S(6), S(22), S(22));
            Fill(g, badge, 11, Color.FromArgb(0x99, 0, 0, 0));
            Icon(g, Ui.IcEdit, 11, Color.White, badge);
        }
    }
}

/// <summary>Soundpad ayarları (telefondaki "Soundpad ayarları" sayfasının karşılığı): ses düzeyi, sanal mikrofon, mikrofon aktarımı.</summary>
sealed class SoundSettingsDialog : DarkForm
{
    readonly Server _server;
    readonly ComboBox _device = new() { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
    readonly ComboBox _mic = new() { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
    readonly CheckBox _monitor = new() { Text = "Kendim de duyayım (ses varsayılan hoparlörden de çalar)", AutoSize = true, ForeColor = Color.White };
    readonly SlimSlider _volume = new() { Minimum = 0, Maximum = 100 };
    readonly SlimSlider _micVolume = new() { Minimum = 0, Maximum = 200 };
    readonly Label _volumeLabel = Ui.Section(""), _micVolumeLabel = Ui.Section("");
    readonly Label _hint = Ui.Lbl("", true, 8.5f), _micHint = Ui.Lbl("", true, 8.5f);
    readonly Button _getCable = Ui.Btn("VB-CABLE indir (ücretsiz)…");
    readonly List<string> _deviceIds = new(), _micIds = new();
    bool _loading, _self;

    public SoundSettingsDialog(Server server)
    {
        _server = server;
        Text = "Soundpad ayarları";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        Padding = new Padding(S(20), S(6), S(20), S(18));
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        int width = S(500);
        var table = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Location = new Point(S(20), S(6)) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width));
        void Row(Control c)
        {
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(c, 0, table.RowCount++);
        }
        foreach (var c in new Control[] { _device, _mic, _volume, _micVolume })
        {
            c.Dock = DockStyle.Top;
            c.Margin = new Padding(0, 0, 0, 6);
        }
        _volume.Height = _micVolume.Height = S(30);
        _hint.MaximumSize = _micHint.MaximumSize = new Size(width, 0);
        _hint.Margin = _micHint.Margin = new Padding(0, 0, 0, 4);
        _getCable.Margin = new Padding(0, 4, 0, 0);
        _monitor.Margin = new Padding(0, S(16), 0, 0);
        var close = Ui.Btn("Kapat", Ui.Blue);
        close.DialogResult = DialogResult.OK;
        close.Margin = new Padding(0, S(18), 0, 0);

        Row(_volumeLabel);
        Row(_volume);
        Row(Ui.Section("Sanal mikrofon"));
        Row(_device);
        Row(_hint);
        Row(_getCable);
        Row(Ui.Section("Mikrofonum"));
        Row(_mic);
        Row(_micHint);
        Row(_micVolumeLabel);
        Row(_micVolume);
        Row(_monitor);
        Row(close);
        Controls.Add(table);
        AcceptButton = CancelButton = close;

        _getCable.Click += (_, _) =>
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://vb-audio.com/Cable/") { UseShellExecute = true }); }
            catch (Exception e) { Log.Write("open link: " + e.Message); }
        };
        _device.DropDown += (_, _) => LoadDevices();
        _device.SelectedIndexChanged += (_, _) =>
        {
            if (!_loading && _device.SelectedIndex >= 0) Apply(() => _server.ConfigureSoundpad(_deviceIds[_device.SelectedIndex], null, null), true);
        };
        _mic.DropDown += (_, _) => LoadDevices();
        _mic.SelectedIndexChanged += (_, _) =>
        {
            if (!_loading && _mic.SelectedIndex >= 0) Apply(() => _server.ConfigureSoundpad(null, null, null, _micIds[_mic.SelectedIndex]), true);
        };
        _monitor.CheckedChanged += (_, _) => { if (!_loading) Apply(() => _server.ConfigureSoundpad(null, _monitor.Checked, null)); };
        _volume.ValueChanged += (_, _) =>
        {
            ShowLabels();
            if (!_loading) Apply(() => _server.ConfigureSoundpad(null, null, _volume.Value / 100f));
        };
        _micVolume.ValueChanged += (_, _) =>
        {
            ShowLabels();
            if (!_loading) Apply(() => _server.ConfigureSoundpad(null, null, null, null, _micVolume.Value / 100f));
        };

        _server.SoundpadChanged += OnSettingsChanged;
        Disposed += (_, _) => _server.SoundpadChanged -= OnSettingsChanged;
        LoadSettings();
    }

    void OnSettingsChanged()
    {
        if (_self) return; // kendi değişikliğimizin yankısı
        try { BeginInvoke(() => { if (!IsDisposed && !_loading) LoadSettings(); }); } catch { }
    }

    /// <summary>Bu pencereden yapılan değişikliği uygular; sunucunun geri bildirimi pencereyi yeniden doldurmaz.</summary>
    void Apply(Action change, bool refreshHints = false)
    {
        _self = true;
        try { change(); } finally { _self = false; }
        if (refreshHints) ShowHints();
    }

    void ShowLabels()
    {
        _volumeLabel.Text = $"GENEL SES DÜZEYİ   {_volume.Value}%";
        _micVolumeLabel.Text = $"MİKROFON DÜZEYİ   {_micVolume.Value}%";
    }

    void LoadSettings()
    {
        _loading = true;
        LoadDevices();
        _monitor.Checked = _server.Cfg.SoundpadMonitor;
        _volume.Value = Math.Clamp((int)Math.Round(_server.Cfg.SoundpadVolume * 100), 0, 100);
        _micVolume.Value = Math.Clamp((int)Math.Round(_server.Cfg.SoundpadMicVolume * 100), 0, 200);
        ShowLabels();
        _loading = false;
    }

    void LoadDevices()
    {
        bool was = _loading;
        _loading = true;
        Fill(_device, _deviceIds, DataFlow.Render, "Yok (yalnızca hoparlör)", _server.Cfg.SoundpadDevice ?? "");
        Fill(_mic, _micIds, DataFlow.Capture, "Yok (yalnızca soundpad sesleri)", _server.Cfg.SoundpadMic ?? "");
        _loading = was;
        ShowHints();
    }

    static void Fill(ComboBox combo, List<string> ids, DataFlow flow, string none, string current)
    {
        combo.Items.Clear();
        ids.Clear();
        combo.Items.Add(none);
        ids.Add("");
        try
        {
            using var en = new MMDeviceEnumerator();
            foreach (var d in en.EnumerateAudioEndPoints(flow, DeviceState.Active))
            {
                // Kablonun kendi kayıt ucunu kabloya geri beslemek yankı döngüsü yaratır; listelenmez.
                bool cableEnd = flow == DataFlow.Capture &&
                    (d.FriendlyName.Contains("CABLE Output", StringComparison.OrdinalIgnoreCase) ||
                     d.FriendlyName.Contains("Voicemeeter Out", StringComparison.OrdinalIgnoreCase));
                if (!cableEnd)
                {
                    combo.Items.Add(d.FriendlyName);
                    ids.Add(d.ID);
                }
                d.Dispose();
            }
        }
        catch (Exception e) { Log.Write("soundpad devices: " + e.Message); }
        combo.SelectedIndex = Math.Max(0, ids.IndexOf(current));
    }

    static string DefaultRenderId()
    {
        try
        {
            using var en = new MMDeviceEnumerator();
            return en.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)
                ? en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia).ID : "";
        }
        catch { return ""; }
    }

    /// <summary>Seçime göre kullanıcıya ne yapması gerektiğini anlatır.</summary>
    void ShowHints()
    {
        bool hasCable = _device.SelectedIndex > 0;
        bool installed = SoundpadService.FindCable() != null;
        bool hasVbCable = _device.Items.Cast<string>().Any(n => n.Contains("CABLE Input", StringComparison.OrdinalIgnoreCase));
        // Seçilen aygıt Windows'un varsayılan çıkışıysa soundpad, PC'nin diğer bütün sesleriyle aynı hatta karışır.
        bool shared = hasCable && _deviceIds[_device.SelectedIndex] == DefaultRenderId();
        _getCable.Visible = (!hasCable && !installed) || (shared && !hasVbCable);
        _mic.Enabled = _micVolume.Enabled = hasCable && !shared;
        _monitor.Enabled = !shared;
        _hint.ForeColor = shared ? Ui.Orange : Ui.Gray;
        if (shared)
        {
            _hint.Text =
                $"\"{_device.Text}\" aynı zamanda Windows'un varsayılan hoparlörü. Bu yüzden soundpad sesi her zaman kulaklığınıza da gelir " +
                "(\"Kendim de duyayım\" kapatılamaz), mikrofon aktarımı kendinizi duymanıza yol açar ve PC'deki diğer sesler de mikrofona gidebilir. " +
                "Soundpad için ayrı bir sanal aygıt gerekir: " +
                (hasVbCable ? "yukarıdan \"CABLE Input\" seçin." : "VB-CABLE'ı kurun, sonra yukarıdan \"CABLE Input\" seçin.");
            _micHint.ForeColor = Ui.Gray;
            _micHint.Text = "Bu aygıtla mikrofon aktarımı kapalıdır (kendinizi duyardınız).";
        }
        else if (hasCable)
        {
            string name = SoundpadService.CableMicName(_device.Text);
            _hint.Text = $"Discord, oyun vb. uygulamada mikrofon olarak \"{name}\" seçin. Soundpad sesleri oradan duyulur.";
            string err = _server.Sound.MicError;
            _micHint.ForeColor = err != "" ? Ui.Red : Ui.Gray;
            _micHint.Text = err != "" ? "Mikrofon aktarılamadı: " + err
                : _mic.SelectedIndex > 0 ? $"Kendi sesiniz de \"{name}\" üzerinden gider; yani tek aygıttan hem siz hem soundpad duyulur."
                : "Kendi mikrofonunuzu seçin; sesiniz soundpad ile aynı aygıttan gitsin.";
        }
        else
        {
            _hint.Text = installed
                ? "Yukarıdan sanal mikrofon aygıtını seçin (CABLE Input ya da Voicemeeter Input)."
                : "Windows, bir uygulamanın gerçek mikrofona ses vermesine ya da kendi giriş aygıtını oluşturmasına izin vermez; " +
                  "bunun için bir sanal ses sürücüsü gerekir. Ücretsiz VB-CABLE'ı kurun; WebiDeck onu kendiliğinden bulup ayarlar. " +
                  "Kurulana kadar sesler yalnızca hoparlörden çalar.";
            _micHint.ForeColor = Ui.Gray;
            _micHint.Text = "Önce sanal mikrofon aygıtı gerekir.";
        }
    }
}
