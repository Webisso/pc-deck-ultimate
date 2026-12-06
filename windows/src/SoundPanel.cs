using System.Drawing;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using NAudio.CoreAudioApi;

namespace PCDeck;

/// <summary>PC'den soundpad yönetimi: ses listesi ve çalma ayarları. Değişiklikler telefona anında gider.</summary>
sealed class SoundPanel : UserControl
{
    public const string AudioFilter = "Ses dosyaları|*.mp3;*.wav;*.m4a;*.aac;*.wma;*.flac;*.ogg;*.opus;*.mp4|Tüm dosyalar|*.*";

    readonly Server _server;
    readonly SynchronizationContext _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
    readonly ListView _list = new()
    {
        Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false,
        BorderStyle = BorderStyle.None, BackColor = Ui.Card, ForeColor = Color.White, HeaderStyle = ColumnHeaderStyle.Nonclickable,
    };
    readonly ComboBox _device = new() { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
    readonly CheckBox _monitor = new() { Text = "Kendim de duyayım", AutoSize = true, ForeColor = Color.White };
    readonly TrackBar _volume = new() { Minimum = 0, Maximum = 100, TickFrequency = 10, AutoSize = false };
    readonly Label _volumeLabel = Ui.Lbl("", true);
    readonly List<string> _deviceIds = new();
    // Giriş ayarları: sanal kabloya aktarılan gerçek mikrofon
    readonly ComboBox _mic = new() { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
    readonly TrackBar _micVolume = new() { Minimum = 0, Maximum = 200, TickFrequency = 20, AutoSize = false };
    readonly Label _micVolumeLabel = Ui.Lbl("", true);
    readonly List<string> _micIds = new();
    readonly Label _hint = Ui.Lbl("", true, 8.5f);
    readonly Label _micHint = Ui.Lbl("", true, 8.5f);
    readonly Button _getCable = Ui.Btn("VB-CABLE indir (ücretsiz)…");
    JsonArray _doc = new();
    bool _loading;

    public SoundPanel(Server server)
    {
        _server = server;
        Dock = DockStyle.Fill;
        BackColor = Ui.Bg;
        int S(int v) => LogicalToDeviceUnits(v);

        // --- Ayarlar
        var settings = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(0, 0, 0, S(10)) };
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(170)));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _device.Dock = DockStyle.Top;
        _device.Margin = new Padding(0, 4, 0, 6);
        _volume.Dock = DockStyle.Top;
        _volume.Height = S(34);
        _monitor.Margin = new Padding(0, 4, 0, 6);
        _hint.MaximumSize = _micHint.MaximumSize = new Size(S(640), 0);
        _mic.Dock = DockStyle.Top;
        _mic.Margin = new Padding(0, 4, 0, 6);
        _micVolume.Dock = DockStyle.Top;
        _micVolume.Height = S(34);
        _getCable.Margin = new Padding(0, 4, 0, 6);
        void Row(Control l, Control r)
        {
            int i = settings.RowCount++;
            settings.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            settings.Controls.Add(l, 0, i);
            settings.Controls.Add(r, 1, i);
        }
        Row(Ui.Lbl("Sanal mikrofon", true), _device);
        Row(new Label { AutoSize = true }, _hint);
        Row(new Label { AutoSize = true }, _getCable);
        Row(Ui.Lbl("Mikrofonum", true), _mic);
        Row(new Label { AutoSize = true }, _micHint);
        Row(_micVolumeLabel, _micVolume);
        Row(new Label { AutoSize = true }, _monitor);
        Row(_volumeLabel, _volume);

        // --- Liste
        _list.Columns.Add("Ad", S(190));
        _list.Columns.Add("Ses", S(60));
        _list.Columns.Add("Dosya", S(420));

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, S(10), 0, 0) };
        Button add = Ui.Btn("Ses ekle…", Ui.Blue), edit = Ui.Btn("Düzenle"), del = Ui.Btn("Sil"),
            play = Ui.Btn("▶  Çal"), stop = Ui.Btn("■  Durdur"), show = Ui.Btn("Telefonda göster");
        buttons.Controls.AddRange(new Control[] { add, edit, del, play, stop, show });

        Controls.Add(_list);
        Controls.Add(buttons);
        Controls.Add(settings);

        add.Click += (_, _) => AddSounds();
        edit.Click += (_, _) => EditSelected();
        del.Click += (_, _) => DeleteSelected();
        play.Click += (_, _) => PlaySelected();
        stop.Click += (_, _) => _server.Sound.StopAll();
        _getCable.Click += (_, _) =>
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://vb-audio.com/Cable/") { UseShellExecute = true }); }
            catch (Exception e) { Log.Write("open link: " + e.Message); }
        };
        _mic.DropDown += (_, _) => LoadDevices();
        _mic.SelectedIndexChanged += (_, _) =>
        {
            if (!_loading && _mic.SelectedIndex >= 0) _server.ConfigureSoundpad(null, null, null, _micIds[_mic.SelectedIndex]);
        };
        _micVolume.ValueChanged += (_, _) =>
        {
            _micVolumeLabel.Text = $"Mikrofon düzeyi  {_micVolume.Value}%";
            if (!_loading) _server.ConfigureSoundpad(null, null, null, null, _micVolume.Value / 100f);
        };
        show.Click += (_, _) => _server.Navigate(3);
        _list.DoubleClick += (_, _) => EditSelected();
        _list.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete) DeleteSelected();
            else if (e.KeyCode is Keys.Enter or Keys.Space) PlaySelected();
        };

        _device.DropDown += (_, _) => LoadDevices();
        _device.SelectedIndexChanged += (_, _) =>
        {
            if (!_loading && _device.SelectedIndex >= 0) _server.ConfigureSoundpad(_deviceIds[_device.SelectedIndex], null, null);
        };
        _monitor.CheckedChanged += (_, _) => { if (!_loading) _server.ConfigureSoundpad(null, _monitor.Checked, null); };
        _volume.ValueChanged += (_, _) =>
        {
            _volumeLabel.Text = $"Genel ses düzeyi  {_volume.Value}%";
            if (!_loading) _server.ConfigureSoundpad(null, null, _volume.Value / 100f);
        };

        _server.Store.Changed += OnStoreChanged;
        _server.SoundpadChanged += OnSettingsChanged;
        Disposed += (_, _) =>
        {
            _server.Store.Changed -= OnStoreChanged;
            _server.SoundpadChanged -= OnSettingsChanged;
        };
        LoadSettings();
        Reload();
        // Sekme her açıldığında aygıt listesi ve uyarılar tazelenir (ör. VB-CABLE yeni kurulduysa).
        VisibleChanged += (_, _) => { if (Visible) LoadSettings(); };
    }

    void OnStoreChanged(string kind, object? source)
    {
        if (kind != "sounds" || ReferenceEquals(source, this)) return;
        _ui.Post(_ => { if (!IsDisposed) Reload(); }, null);
    }

    void OnSettingsChanged()
    {
        _ui.Post(_ => { if (!IsDisposed) LoadSettings(); }, null);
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
        _hint.ForeColor = shared ? Color.FromArgb(255, 159, 10) : Ui.Gray;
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
                  "bunun için bir sanal ses sürücüsü gerekir. Ücretsiz VB-CABLE'ı kurun; PC Deck onu kendiliğinden bulup ayarlar. " +
                  "Kurulana kadar sesler yalnızca hoparlörden çalar.";
            _micHint.ForeColor = Ui.Gray;
            _micHint.Text = "Önce sanal mikrofon aygıtı gerekir.";
        }
    }

    void LoadSettings()
    {
        _loading = true;
        LoadDevices();
        _monitor.Checked = _server.Cfg.SoundpadMonitor;
        _volume.Value = Math.Clamp((int)Math.Round(_server.Cfg.SoundpadVolume * 100), 0, 100);
        _volumeLabel.Text = $"Genel ses düzeyi  {_volume.Value}%";
        _micVolume.Value = Math.Clamp((int)Math.Round(_server.Cfg.SoundpadMicVolume * 100), 0, 200);
        _micVolumeLabel.Text = $"Mikrofon düzeyi  {_micVolume.Value}%";
        _loading = false;
    }

    void Reload()
    {
        try { _doc = JsonNode.Parse(_server.Store.Get("sounds") ?? "")?.AsArray() ?? new JsonArray(); }
        catch { _doc = new JsonArray(); }
        Refill(null);
    }

    void Refill(string? selectId)
    {
        selectId ??= SelectedSound?.Str("id");
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var s in _doc.OfType<JsonObject>())
        {
            var item = new ListViewItem(s.Str("name")) { Tag = s.Str("id"), ForeColor = Ui.PaletteAt(s.Int("color")) };
            item.UseItemStyleForSubItems = false;
            item.SubItems.Add($"{Math.Round(s.Dbl("vol", 1) * 100)}%").ForeColor = Color.White;
            item.SubItems.Add(s.Str("path")).ForeColor = Ui.Gray;
            _list.Items.Add(item);
            if (s.Str("id") == selectId) item.Selected = true;
        }
        _list.EndUpdate();
    }

    JsonObject? SelectedSound
    {
        get
        {
            if (_list.SelectedItems.Count == 0) return null;
            var id = _list.SelectedItems[0].Tag as string;
            return _doc.OfType<JsonObject>().FirstOrDefault(s => s.Str("id") == id);
        }
    }

    void Commit() => _server.Store.Set("sounds", _doc.ToJsonString(), this);

    void AddSounds()
    {
        using var d = new OpenFileDialog { Title = "Ses dosyası seç", Filter = AudioFilter, Multiselect = true };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        string? last = null;
        foreach (var file in d.FileNames)
        {
            var name = Path.GetFileNameWithoutExtension(file);
            last = Guid.NewGuid().ToString();
            _doc.Add(new JsonObject
            {
                ["id"] = last, ["name"] = name.Length > 30 ? name[..30] : name, ["path"] = file, ["vol"] = 1.0, ["color"] = _doc.Count,
            });
        }
        Commit();
        Refill(last);
    }

    void EditSelected()
    {
        var s = SelectedSound;
        if (s == null) return;
        using var d = new SoundDialog(s, _server);
        if (d.ShowDialog(this) != DialogResult.OK) return;
        int i = _doc.IndexOf(s);
        _doc[i] = d.Result;
        Commit();
        Refill(d.Result.Str("id"));
    }

    void DeleteSelected()
    {
        var s = SelectedSound;
        if (s == null) return;
        if (MessageBox.Show(this, $"\"{s.Str("name")}\" listeden kaldırılsın mı? (Dosya silinmez.)", "Sesi kaldır",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        _doc.Remove(s);
        Commit();
        Refill(null);
    }

    void PlaySelected()
    {
        var s = SelectedSound;
        if (s == null) return;
        string path = s.Str("path");
        float vol = (float)s.Dbl("vol", 1);
        Task.Run(() =>
        {
            var err = _server.Sound.Play(path, vol);
            if (err != null) _ui.Post(_ => { if (!IsDisposed) MessageBox.Show(this, err, "Ses çalınamadı"); }, null);
        });
    }
}
