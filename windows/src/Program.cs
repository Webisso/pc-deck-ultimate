using System.Drawing;
using System.Drawing.Drawing2D;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PCDeck;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        using var mutex = new Mutex(true, "PCDeck.Server.SingleInstance", out bool first);
        if (!first)
        {
            MessageBox.Show("PC Deck zaten çalışıyor (sistem tepsisine bakın).", "PC Deck");
            return;
        }
        ApplicationConfiguration.Initialize();
        try { Application.SetColorMode(SystemColorMode.Dark); } catch { }
        var cfg = Config.Load();
        var server = new Server(cfg);
        server.Start();
        Application.Run(new MainForm(server, cfg, startHidden: args.Contains("--tray")));
        server.Stop();
    }
}

/// <summary>Ana pencere (Durum / Deck / Soundpad sekmeleri) + sistem tepsisi simgesi.</summary>
sealed class MainForm : DarkForm
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    readonly Server _server;
    readonly Config _cfg;
    readonly NotifyIcon _tray;
    readonly Label _status, _addr, _pin, _usb;
    readonly System.Windows.Forms.Timer _timer;
    readonly bool _startHidden;
    readonly Button[] _tabs;
    readonly Control[] _pages;
    bool _exiting;

    public MainForm(Server server, Config cfg, bool startHidden)
    {
        _server = server;
        _cfg = cfg;
        _startHidden = startHidden;

        Text = "PC Deck";
        Icon = MakeIcon();
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(S(900), S(620));
        MinimumSize = new Size(S(720), S(520));

        // --- Sekme çubuğu
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(S(16), S(14), S(16), S(10)), WrapContents = false };
        bar.Controls.Add(new Label
        {
            Text = "PC Deck", AutoSize = true, Font = new Font("Segoe UI", 15f, FontStyle.Bold), ForeColor = Color.White,
            Margin = new Padding(0, 0, S(24), 0),
        });
        _tabs = new[] { Ui.Btn("Durum"), Ui.Btn("Deck"), Ui.Btn("Soundpad") };
        foreach (var t in _tabs)
        {
            t.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            t.Margin = new Padding(0, S(3), S(8), 0);
            bar.Controls.Add(t);
        }

        // --- Durum sayfası
        var statusPage = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        Label Mk(string text, float size, Color color, FontStyle style = FontStyle.Regular, int top = 0) => new()
        {
            Text = text, AutoSize = true, ForeColor = color, Font = new Font("Segoe UI", size, style),
            Margin = new Padding(0, S(top), 0, 0), MaximumSize = new Size(S(600), 0),
        };
        _status = Mk("Başlatılıyor…", 11f, Ui.Green);
        statusPage.Controls.Add(_status);
        statusPage.Controls.Add(Mk("EŞLEŞTİRME PIN'İ (Wi-Fi)", 8.5f, Ui.Gray, FontStyle.Bold, 22));
        _pin = Mk("", 30f, Color.White, FontStyle.Bold);
        statusPage.Controls.Add(_pin);
        statusPage.Controls.Add(Mk("WI-FI ADRESİ", 8.5f, Ui.Gray, FontStyle.Bold, 14));
        _addr = Mk("", 11f, Color.White);
        statusPage.Controls.Add(_addr);
        statusPage.Controls.Add(Mk("USB", 8.5f, Ui.Gray, FontStyle.Bold, 14));
        _usb = Mk("", 11f, Color.White);
        statusPage.Controls.Add(_usb);

        var autostart = new CheckBox
        {
            Text = "Windows açılışında başlat", AutoSize = true, ForeColor = Color.White,
            Margin = new Padding(0, S(22), 0, 0), Checked = IsAutostart(),
        };
        autostart.CheckedChanged += (_, _) => SetAutostart(autostart.Checked);
        statusPage.Controls.Add(autostart);

        var newPin = Ui.Btn("PIN'i yenile");
        newPin.Margin = new Padding(0, S(10), 0, 0);
        newPin.Click += (_, _) => { _cfg.NewPin(); RefreshStatus(); };
        statusPage.Controls.Add(newPin);
        statusPage.Controls.Add(Mk(
            "Deck ve Soundpad sekmelerinde yaptığınız değişiklikler bağlı telefona anında gider; " +
            "telefonda yapılanlar da buraya gelir.", 9f, Ui.Gray, top: 22));

        // --- Sayfalar
        var content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(S(16), S(4), S(16), S(16)) };
        _pages = new Control[] { statusPage, new DeckPanel(server), new SoundPanel(server) };
        foreach (var p in _pages) content.Controls.Add(p);
        Controls.Add(content);
        Controls.Add(bar);
        for (int i = 0; i < _tabs.Length; i++)
        {
            int idx = i;
            _tabs[i].Click += (_, _) => ShowPage(idx);
        }
        ShowPage(0);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Pencereyi göster", null, (_, _) => ShowWindow());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Çıkış", null, (_, _) => { _exiting = true; Close(); });
        _tray = new NotifyIcon { Icon = Icon, Text = "PC Deck", Visible = true, ContextMenuStrip = menu };
        _tray.DoubleClick += (_, _) => ShowWindow();

        _timer = new System.Windows.Forms.Timer { Interval = 1000 };
        _timer.Tick += (_, _) => RefreshStatus();
        _timer.Start();
        RefreshStatus();
    }

    void ShowPage(int index)
    {
        for (int i = 0; i < _pages.Length; i++)
        {
            _pages[i].Visible = i == index;
            _tabs[i].BackColor = i == index ? Ui.Blue : Ui.Field;
        }
    }

    protected override void SetVisibleCore(bool value)
    {
        // --tray ile başlatıldığında pencere hiç görünmeden tepside başlar.
        if (_startHidden && !IsHandleCreated) { CreateHandle(); value = false; }
        base.SetVisibleCore(value);
    }

    void ShowWindow()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_exiting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            _tray.ShowBalloonTip(2500, "PC Deck", "Arka planda çalışmaya devam ediyor.", ToolTipIcon.None);
            return;
        }
        _tray.Visible = false;
        base.OnFormClosing(e);
    }

    void RefreshStatus()
    {
        var names = _server.ClientNames();
        if (_server.ListenError != null)
        {
            _status.ForeColor = Ui.Red;
            _status.Text = _server.ListenError;
        }
        else
        {
            _status.ForeColor = names.Count > 0 ? Ui.Green : Ui.Gray;
            _status.Text = names.Count > 0 ? "Bağlı: " + string.Join(", ", names) : "Telefon bekleniyor…";
        }
        _pin.Text = _cfg.Pin[..3] + " " + _cfg.Pin[3..];
        var ips = LocalIps();
        _addr.Text = ips.Count > 0 ? string.Join("\n", ips.Select(i => $"{i}  (port {_cfg.Port})")) : "Ağ bağlantısı yok";
        _usb.Text = _server.Adb.Status;
        _tray.Text = names.Count > 0 ? $"PC Deck — {names.Count} cihaz bağlı" : "PC Deck — bekleniyor";
    }

    static List<string> LocalIps()
    {
        var list = new List<string>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                var p = ni.GetIPProperties();
                if (p.GatewayAddresses.Count == 0) continue;
                foreach (var a in p.UnicastAddresses)
                    if (a.Address.AddressFamily == AddressFamily.InterNetwork) list.Add(a.Address.ToString());
            }
        }
        catch { }
        return list;
    }

    static bool IsAutostart()
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue("PCDeck") != null;
    }

    static void SetAutostart(bool on)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (on) k.SetValue("PCDeck", $"\"{Environment.ProcessPath}\" --tray");
            else k.DeleteValue("PCDeck", false);
        }
        catch (Exception e) { Log.Write("autostart: " + e.Message); }
    }

    static Icon MakeIcon()
    {
        using var bmp = new Bitmap(64, 64);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var bg = new LinearGradientBrush(new Rectangle(0, 0, 64, 64), Color.FromArgb(10, 132, 255), Color.FromArgb(94, 92, 230), 45f);
            using var path = Ui.Rounded(new RectangleF(2, 2, 60, 60), 15);
            g.FillPath(bg, path);
            using var w = new SolidBrush(Color.White);
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 3; c++)
                {
                    using var cell = Ui.Rounded(new RectangleF(11 + c * 15, 18 + r * 15, 12, 12), 3);
                    g.FillPath(w, cell);
                }
        }
        return Icon.FromHandle(bmp.GetHicon());
    }
}
