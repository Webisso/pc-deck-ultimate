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
        var hint = Ui.Lbl("Sesin mikrofondan duyulması için bir sanal kablo seçin (Voicemeeter Input, CABLE Input). " +
                          "Sohbet uygulamasında mikrofon olarak kablonun çıkışını kullanın.", true, 8.5f);
        hint.MaximumSize = new Size(S(560), 0);
        void Row(Control l, Control r)
        {
            int i = settings.RowCount++;
            settings.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            settings.Controls.Add(l, 0, i);
            settings.Controls.Add(r, 1, i);
        }
        Row(Ui.Lbl("Mikrofona giden aygıt", true), _device);
        Row(new Label { AutoSize = true }, hint);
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
        string current = _server.Cfg.SoundpadDevice ?? "";
        bool was = _loading;
        _loading = true;
        _device.Items.Clear();
        _deviceIds.Clear();
        _device.Items.Add("Yok (yalnızca hoparlör)");
        _deviceIds.Add("");
        try
        {
            using var en = new MMDeviceEnumerator();
            foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                _device.Items.Add(d.FriendlyName);
                _deviceIds.Add(d.ID);
                d.Dispose();
            }
        }
        catch (Exception e) { Log.Write("soundpad devices: " + e.Message); }
        _device.SelectedIndex = Math.Max(0, _deviceIds.IndexOf(current));
        _loading = was;
    }

    void LoadSettings()
    {
        _loading = true;
        LoadDevices();
        _monitor.Checked = _server.Cfg.SoundpadMonitor;
        _volume.Value = Math.Clamp((int)Math.Round(_server.Cfg.SoundpadVolume * 100), 0, 100);
        _volumeLabel.Text = $"Genel ses düzeyi  {_volume.Value}%";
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
