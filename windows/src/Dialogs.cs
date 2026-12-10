using System.Drawing;
using System.Text.Json.Nodes;
using System.Windows.Forms;

namespace WebiDeck;

/// <summary>Tek satırlık metin soran küçük pencere.</summary>
sealed class PromptDialog : DarkForm
{
    readonly TextBox _box = new();

    PromptDialog(string title, string initial)
    {
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(S(340), S(110));
        _box.SetBounds(S(16), S(18), S(308), S(28));
        _box.Text = initial;
        var ok = Ui.Btn("Tamam", Ui.Blue);
        ok.DialogResult = DialogResult.OK;
        ok.Location = new Point(S(16), S(62));
        var cancel = Ui.Btn("Vazgeç");
        cancel.DialogResult = DialogResult.Cancel;
        cancel.Location = new Point(S(110), S(62));
        Controls.AddRange(new Control[] { _box, ok, cancel });
        AcceptButton = ok;
        CancelButton = cancel;
    }

    public static string? Ask(IWin32Window owner, string title, string initial)
    {
        using var d = new PromptDialog(title, initial);
        return d.ShowDialog(owner) == DialogResult.OK && d._box.Text.Trim().Length > 0 ? d._box.Text.Trim() : null;
    }
}

/// <summary>Başlat menüsündeki uygulamalardan birini seçtirir.</summary>
sealed class AppPickerDialog : DarkForm
{
    readonly TextBox _search = new() { Dock = DockStyle.Top, PlaceholderText = "Ara" };
    readonly ListBox _list = new() { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None, BackColor = Ui.Card, ForeColor = Color.White };
    List<Shell.AppInfo> _all = new(), _shown = new();

    public Shell.AppInfo? Picked { get; private set; }

    public AppPickerDialog()
    {
        Text = "Uygulama seç";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        ClientSize = new Size(S(420), S(520));
        Padding = new Padding(S(12));
        Controls.Add(_list);
        Controls.Add(_search);
        _list.Items.Add("Uygulamalar yükleniyor…");
        _search.TextChanged += (_, _) => Filter();
        _list.DoubleClick += (_, _) => Choose();
        _list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) Choose(); };
        Shown += async (_, _) =>
        {
            _all = await Task.Run(Shell.Apps);
            if (!IsDisposed) Filter();
        };
    }

    void Filter()
    {
        var q = _search.Text.Trim();
        _shown = q.Length == 0 ? _all : _all.Where(a => a.name.Contains(q, StringComparison.CurrentCultureIgnoreCase)).ToList();
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var a in _shown) _list.Items.Add(a.name);
        _list.EndUpdate();
    }

    void Choose()
    {
        int i = _list.SelectedIndex;
        if (i < 0 || i >= _shown.Count) return;
        Picked = _shown[i];
        DialogResult = DialogResult.OK;
    }
}

/// <summary>Deck butonu düzenleyici. Sonuç: <see cref="Result"/> (kaydedildiyse) ya da <see cref="Deleted"/>.</summary>
sealed class ButtonDialog : DarkForm
{
    static readonly (string id, string name)[] Types =
    {
        ("hotkey", "Klavye kısayolu"), ("open", "Uygulama / dosya aç"), ("web", "Web adresi"), ("media", "Medya"),
        ("text", "Metin yaz"), ("system", "Sistem"), ("cmd", "Komut çalıştır"), ("profile", "Profile geç"),
    };
    static readonly (string id, string name)[] MediaOps =
    {
        ("toggle", "Oynat / Duraklat"), ("next", "Sonraki"), ("prev", "Önceki"), ("volup", "Ses +"), ("voldown", "Ses −"), ("mute", "Sessiz"),
    };
    static readonly (string id, string name)[] SystemOps = { ("lock", "Kilitle"), ("sleep", "Uyku"), ("monitoroff", "Ekranı kapat") };
    static readonly string[] IconTypes = { "sym", "emoji", "app" };

    readonly (string id, string name)[] _profiles;
    readonly TextBox _label = new(), _a = new(), _b = new(), _emoji = new();
    readonly ComboBox _type = Combo(), _option = Combo(), _iconType = Combo(), _symbol = Combo();
    readonly Label _aLabel = Ui.Lbl("", true), _bLabel = Ui.Lbl("Argümanlar", true), _hint = Ui.Lbl("", true, 8.5f);
    readonly Button _browse = Ui.Btn("Gözat…"), _apps = Ui.Btn("Uygulamalar…"), _capture = Ui.Btn("Tuşa basarak ayarla");
    readonly FlowLayoutPanel _aButtons = new() { AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
    readonly TableLayoutPanel _table = new() { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
    int _color;
    string _appIcon = "";
    bool _capturing;

    public JsonObject? Result { get; private set; }
    public bool Deleted { get; private set; }

    static ComboBox Combo() => new() { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };

    public ButtonDialog(JsonObject? existing, IEnumerable<(string id, string name)> profiles)
    {
        _profiles = profiles.ToArray();
        Text = existing == null ? "Yeni buton" : "Butonu düzenle";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(S(520), S(470));
        Padding = new Padding(S(16));
        KeyPreview = true;

        _table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(110)));
        _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(_table);

        foreach (var c in new Control[] { _label, _a, _b, _emoji, _type, _option, _iconType, _symbol })
        {
            c.Dock = DockStyle.Top;
            c.Margin = new Padding(0, 4, 0, 6);
        }
        _label.MaxLength = 30;
        _emoji.MaxLength = 4;
        foreach (var t in Types) _type.Items.Add(t.name);
        _iconType.Items.AddRange(new object[] { "Sembol", "Emoji / metin", "Uygulama simgesi" });
        foreach (var s in Ui.Symbols) _symbol.Items.Add($"{s.glyph}   {s.name}");
        _aButtons.Controls.AddRange(new Control[] { _browse, _apps, _capture });

        void Row(Control left, Control right)
        {
            int r = _table.RowCount++;
            _table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _table.Controls.Add(left, 0, r);
            _table.Controls.Add(right, 1, r);
        }
        Row(Ui.Lbl("Etiket", true), _label);
        Row(Ui.Lbl("Eylem", true), _type);
        Row(_aLabel, _a);
        Row(new Label { AutoSize = true }, _option);
        Row(new Label { AutoSize = true }, _aButtons);
        Row(_bLabel, _b);
        Row(new Label { AutoSize = true }, _hint);
        Row(Ui.Lbl("Simge", true), _iconType);
        Row(new Label { AutoSize = true }, _symbol);
        Row(new Label { AutoSize = true }, _emoji);

        // Mevcut değerler
        string type = existing.Str("type", "hotkey");
        if (type == "none") type = "hotkey";
        _label.Text = existing.Str("label");
        _a.Text = existing.Str("a");
        _b.Text = existing.Str("b");
        _color = existing.Int("color");
        string iconType = existing.Str("iconType", "sym"), icon = existing.Str("icon", "bolt");
        _type.SelectedIndex = Math.Max(0, Array.FindIndex(Types, t => t.id == type));
        _iconType.SelectedIndex = Math.Max(0, Array.IndexOf(IconTypes, iconType));
        _symbol.SelectedIndex = Math.Max(0, Array.FindIndex(Ui.Symbols, s => s.name == icon));
        if (iconType == "emoji") _emoji.Text = icon;
        if (iconType == "app") _appIcon = icon;

        Row(Ui.Lbl("Renk", true), Ui.ColorPicker(_color, i => _color = i, S(30)));

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, S(10), 0, 0) };
        var save = Ui.Btn("Kaydet", Ui.Blue);
        var cancel = Ui.Btn("Vazgeç");
        cancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        if (existing != null)
        {
            var del = Ui.Btn("Butonu sil", Color.FromArgb(110, 40, 36));
            del.Click += (_, _) => { Deleted = true; DialogResult = DialogResult.OK; };
            buttons.Controls.Add(del);
        }
        Controls.Add(buttons);
        CancelButton = cancel;

        save.Click += (_, _) => Save();
        _type.SelectedIndexChanged += (_, _) => { _a.Text = ""; _b.Text = ""; Arrange(); };
        _iconType.SelectedIndexChanged += (_, _) => Arrange();
        _browse.Click += (_, _) => Browse();
        _apps.Click += (_, _) => PickApp();
        _capture.Click += (_, _) => { _capturing = true; _capture.Text = "Kombinasyona basın…"; };
        Arrange();
        SelectOption(existing.Str("a"));
    }

    string TypeId => Types[Math.Max(0, _type.SelectedIndex)].id;

    (string id, string name)[] Options => TypeId switch
    {
        "media" => MediaOps, "system" => SystemOps, "profile" => _profiles, _ => Array.Empty<(string, string)>(),
    };

    void SelectOption(string id)
    {
        var o = Options;
        if (o.Length == 0) return;
        _option.SelectedIndex = Math.Max(0, Array.FindIndex(o, x => x.id == id));
    }

    /// <summary>Seçilen eylem ve simge türüne göre alanları gösterir/gizler.</summary>
    void Arrange()
    {
        string t = TypeId;
        bool usesOption = t is "media" or "system" or "profile";
        _a.Visible = !usesOption;
        _option.Visible = usesOption;
        if (usesOption)
        {
            _option.Items.Clear();
            foreach (var o in Options) _option.Items.Add(o.name);
            if (_option.Items.Count > 0) _option.SelectedIndex = 0;
        }
        _a.Multiline = t is "text" or "cmd";
        _a.Height = _a.Multiline ? S(70) : _label.Height;
        _aLabel.Text = t switch
        {
            "hotkey" => "Kısayol", "open" => "Hedef", "web" => "Adres", "text" => "Metin", "cmd" => "Komut",
            "media" => "İşlem", "system" => "İşlem", _ => "Profil",
        };
        _browse.Visible = _apps.Visible = t == "open";
        _capture.Visible = t == "hotkey";
        _aButtons.Visible = t is "open" or "hotkey";
        _bLabel.Visible = _b.Visible = t == "open";
        _hint.Text = t switch
        {
            "hotkey" => "Örnek: ctrl+shift+s, win+d, alt+f4, f5. Win tuşlu kısayolları elle yazın.",
            "open" => "Program, dosya, klasör ya da ms-settings: gibi bir bağlantı.",
            "web" => "Örnek: youtube.com",
            "cmd" => "cmd /c ile, pencere açmadan çalışır.",
            "text" => "Odaktaki pencereye yazılır.",
            "profile" => "Bu eylem telefonda çalışır; PC'ye bir şey gönderilmez.",
            _ => "",
        };
        _hint.Visible = _hint.Text.Length > 0;

        int it = Math.Max(0, _iconType.SelectedIndex);
        _symbol.Visible = it == 0;
        _emoji.Visible = it == 1;
    }

    void Browse()
    {
        using var d = new OpenFileDialog { Title = "Program ya da dosya seç", Filter = "Tüm dosyalar|*.*" };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        _a.Text = d.FileName;
        if (_label.Text.Trim().Length == 0) _label.Text = Clip(Path.GetFileNameWithoutExtension(d.FileName));
        _appIcon = d.FileName;
        _iconType.SelectedIndex = 2;
    }

    void PickApp()
    {
        using var d = new AppPickerDialog();
        if (d.ShowDialog(this) != DialogResult.OK || d.Picked == null) return;
        _a.Text = d.Picked.path;
        _b.Text = "";
        if (_label.Text.Trim().Length == 0) _label.Text = Clip(d.Picked.name);
        _appIcon = d.Picked.path;
        _iconType.SelectedIndex = 2;
    }

    static string Clip(string s) => s.Length > 30 ? s[..30] : s;

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (!_capturing) return base.ProcessCmdKey(ref msg, keyData);
        var key = keyData & Keys.KeyCode;
        if (key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin or Keys.None) return true;
        string? name = KeyName(key);
        if (name != null)
        {
            var parts = new List<string>();
            if ((keyData & Keys.Control) != 0) parts.Add("ctrl");
            if ((keyData & Keys.Shift) != 0) parts.Add("shift");
            if ((keyData & Keys.Alt) != 0) parts.Add("alt");
            parts.Add(name);
            _a.Text = string.Join("+", parts);
        }
        _capturing = false;
        _capture.Text = "Tuşa basarak ayarla";
        return true;
    }

    /// <summary>Sunucudaki Input.Keys sözlüğünün anladığı tuş adı.</summary>
    static string? KeyName(Keys k)
    {
        if (k is >= Keys.A and <= Keys.Z) return k.ToString().ToLowerInvariant();
        if (k is >= Keys.D0 and <= Keys.D9) return ((int)k - (int)Keys.D0).ToString();
        if (k is >= Keys.F1 and <= Keys.F24) return "f" + ((int)k - (int)Keys.F1 + 1);
        if (k is >= Keys.NumPad0 and <= Keys.NumPad9) return "num" + ((int)k - (int)Keys.NumPad0);
        return k switch
        {
            Keys.Enter => "enter", Keys.Escape => "esc", Keys.Tab => "tab", Keys.Space => "space", Keys.Back => "backspace",
            Keys.Delete => "delete", Keys.Insert => "insert", Keys.Home => "home", Keys.End => "end",
            Keys.PageUp => "pageup", Keys.PageDown => "pagedown", Keys.Up => "up", Keys.Down => "down",
            Keys.Left => "left", Keys.Right => "right", Keys.PrintScreen => "printscreen", Keys.Oemplus => "plus",
            Keys.OemMinus => "minus", Keys.Oemcomma => "comma", Keys.OemPeriod => "period", _ => null,
        };
    }

    void Save()
    {
        string t = TypeId;
        string a = Options.Length > 0 ? Options[Math.Max(0, _option.SelectedIndex)].id : _a.Text.Trim();
        int it = Math.Max(0, _iconType.SelectedIndex);
        string icon = it switch
        {
            0 => Ui.Symbols[Math.Max(0, _symbol.SelectedIndex)].name,
            1 => _emoji.Text.Trim().Length > 0 ? _emoji.Text.Trim() : "🚀",
            // Web butonunda simge adresi izler: sitenin kendi simgesi indirilir.
            _ => t != "web" && _appIcon.Length > 0 ? _appIcon : _a.Text.Trim(),
        };
        Result = new JsonObject
        {
            ["label"] = _label.Text.Trim(), ["iconType"] = IconTypes[it], ["icon"] = icon, ["color"] = _color,
            ["type"] = t, ["a"] = a, ["b"] = t == "open" ? _b.Text.Trim() : "",
        };
        DialogResult = DialogResult.OK;
    }
}

/// <summary>Soundpad sesi düzenleyici.</summary>
sealed class SoundDialog : DarkForm
{
    readonly TextBox _name = new() { MaxLength = 30 }, _path = new();
    readonly SlimSlider _vol = new() { Minimum = 0, Maximum = 100 };
    readonly Label _volLabel = Ui.Lbl("", true);
    int _color;

    public JsonObject Result { get; private set; }
    public bool Deleted { get; private set; }

    public SoundDialog(JsonObject sound, Server server)
    {
        Result = sound;
        Text = "Sesi düzenle";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(S(520), S(300));
        Padding = new Padding(S(16));

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(110)));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Row(Control l, Control r)
        {
            int i = table.RowCount++;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(l, 0, i);
            table.Controls.Add(r, 1, i);
        }
        _name.Dock = _path.Dock = DockStyle.Top;
        _name.Margin = _path.Margin = new Padding(0, 4, 0, 6);
        _name.Text = sound.Str("name");
        _path.Text = sound.Str("path");
        _color = sound.Int("color");
        _vol.Value = Math.Clamp((int)Math.Round(sound.Dbl("vol", 1) * 100), 0, 100);
        _vol.Height = S(30);
        _vol.Margin = new Padding(0, 6, 0, 8);
        _vol.Dock = DockStyle.Top;
        void ShowVol() => _volLabel.Text = $"Ses  {_vol.Value}%";
        _vol.ValueChanged += (_, _) => ShowVol();
        ShowVol();

        var browse = Ui.Btn("Gözat…");
        browse.Margin = new Padding(0, 0, 0, 6);
        browse.Click += (_, _) =>
        {
            using var d = new OpenFileDialog { Title = "Ses dosyası seç", Filter = SoundPanel.AudioFilter };
            if (d.ShowDialog(this) == DialogResult.OK) _path.Text = d.FileName;
        };

        Row(Ui.Lbl("Ad", true), _name);
        Row(Ui.Lbl("Dosya", true), _path);
        Row(new Label { AutoSize = true }, browse);
        Row(_volLabel, _vol);
        Row(Ui.Lbl("Renk", true), Ui.ColorPicker(_color, i => _color = i, S(30)));
        Controls.Add(table);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, S(10), 0, 0) };
        var save = Ui.Btn("Kaydet", Ui.Blue);
        var test = Ui.Btn("Dene");
        var cancel = Ui.Btn("Vazgeç");
        cancel.DialogResult = DialogResult.Cancel;
        var del = Ui.Btn("Kaldır", Color.FromArgb(110, 40, 36));
        del.Click += (_, _) => { Deleted = true; DialogResult = DialogResult.OK; };
        buttons.Controls.AddRange(new Control[] { save, test, cancel, del });
        Controls.Add(buttons);
        AcceptButton = save;
        CancelButton = cancel;

        test.Click += (_, _) => Task.Run(() => server.Sound.Play(_path.Text.Trim(), _vol.Value / 100f));
        save.Click += (_, _) =>
        {
            Result = new JsonObject
            {
                ["id"] = sound.Str("id", Guid.NewGuid().ToString()),
                ["name"] = _name.Text.Trim().Length > 0 ? _name.Text.Trim() : "Ses",
                ["path"] = _path.Text.Trim(), ["vol"] = _vol.Value / 100.0, ["color"] = _color,
            };
            DialogResult = DialogResult.OK;
        };
    }
}
