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

/// <summary>
/// Ana pencere: telefondaki düzenle aynı — solda dock (saat, sayfa simgeleri, bağlantı durumu),
/// sağda Durum / Deck / Soundpad sayfaları; hepsi aynı duvar kâğıdının üstünde. Ayrıca sistem tepsisi simgesi.
/// </summary>
sealed class MainForm : DarkForm
{
    readonly Server _server;
    readonly NotifyIcon _tray;
    readonly System.Windows.Forms.Timer _timer;
    readonly bool _startHidden;
    readonly DockBar _dock;
    readonly Control[] _pages;
    bool _exiting;

    public MainForm(Server server, Config cfg, bool startHidden)
    {
        _server = server;
        _startHidden = startHidden;

        Text = "PC Deck";
        Icon = MakeIcon();
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.Black;
        DoubleBuffered = true;
        ClientSize = new Size(S(960), S(640));
        MinimumSize = new Size(S(760), S(540));

        _dock = new DockBar(server, ShowPage);
        _pages = new Control[] { new StatusPage(server, cfg), new DeckPanel(server), new SoundPanel(server) };
        Controls.Add(_dock);
        foreach (var p in _pages) Controls.Add(p);
        ShowPage(0);
        Arrange();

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
        for (int i = 0; i < _pages.Length; i++) _pages[i].Visible = i == index;
        _dock.Selected = index;
    }

    /// <summary>Telefondaki yatay düzen: 12 boşluk, 68 genişliğinde dock, 12 boşluk, sayfa.</summary>
    void Arrange()
    {
        if (_dock == null) return;
        int pad = S(12), dock = S(68);
        var c = ClientSize;
        _dock.SetBounds(pad, pad, dock, Math.Max(0, c.Height - pad * 2));
        foreach (var p in _pages)
            p.SetBounds(pad * 2 + dock, pad, Math.Max(0, c.Width - pad * 3 - dock), Math.Max(0, c.Height - pad * 2));
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Arrange();
        Invalidate(true); // duvar kâğıdı pencere boyutuna bağlıdır
    }

    protected override void OnPaintBackground(PaintEventArgs e) => Ui.PaintWallpaper(e.Graphics, this);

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
        int n = _server.ClientNames().Count;
        _tray.Text = n > 0 ? $"PC Deck — {n} cihaz bağlı" : "PC Deck — bekleniyor";
        if (!Visible) return;
        _dock.Invalidate();
        if (_pages[0].Visible) _pages[0].Invalidate();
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

/// <summary>Telefondaki CarPlay tarzı dock: saat, sayfa simgeleri, bağlantı durumu.</summary>
sealed class DockBar : Canvas
{
    static readonly (int icon, Color a, Color b)[] Pages =
    {
        (Ui.IcSpeed, Color.FromArgb(0x34, 0xD5, 0x6A), Color.FromArgb(0x0B, 0x9E, 0x4A)),
        (Ui.IcGrid, Color.FromArgb(0x3B, 0x9B, 0xFF), Color.FromArgb(0x5E, 0x5C, 0xE6)),
        (0, Color.FromArgb(0xFF, 0xB3, 0x40), Color.FromArgb(0xF0, 0x7A, 0x0A)), // 0 = ses dalgası
    };

    readonly Server _server;
    readonly Action<int> _onPage;
    int _selected;

    public int Selected
    {
        get => _selected;
        set { _selected = value; Invalidate(); }
    }

    public DockBar(Server server, Action<int> onPage)
    {
        _server = server;
        _onPage = onPage;
    }

    protected override void Draw(Graphics g)
    {
        var all = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Fill(g, all, 24, Color.FromArgb(0x26, 255, 255, 255));
        Stroke(g, all, 24, Color.FromArgb(0x24, 255, 255, 255));

        Txt(g, DateTime.Now.ToString("HH:mm"), F(15, true), Color.White, new RectangleF(0, S(14), Width, S(22)), StringAlignment.Center);

        float size = S(46), gap = S(10);
        float y = (Height - (size * Pages.Length + gap * (Pages.Length - 1))) / 2, x = (Width - size) / 2;
        for (int i = 0; i < Pages.Length; i++)
        {
            int index = i;
            var (icon, a, b) = Pages[i];
            var r = new RectangleF(x, y, size, size);
            int alpha = i == _selected ? 255 : Hot(r) ? 180 : 115;
            Gradient(g, r, 13, Color.FromArgb(alpha, a), Color.FromArgb(alpha, b));
            var fg = Color.FromArgb(i == _selected ? 255 : 170, 255, 255, 255);
            if (icon != 0) Icon(g, icon, 24, fg, r);
            else Wave(g, RectangleF.Inflate(r, -S(9), -S(9)), fg);
            AddHit(r, () => _onPage(index));
            y += size + gap;
        }

        // Bağlantı durumu: tıklanınca Durum sayfasını açar.
        bool connected = _server.ClientNames().Count > 0;
        var color = _server.ListenError != null ? Ui.Red : connected ? Ui.Green : Ui.Orange;
        float d = S(40);
        var s = new RectangleF((Width - d) / 2, Height - S(14) - d, d, d);
        Fill(g, s, 20, Color.FromArgb(Hot(s) ? 90 : 56, color));
        Icon(g, connected ? Ui.IcPhone : Ui.IcLinkOff, 18, color, s);
        AddHit(s, () => _onPage(0));
    }
}

/// <summary>Durum sayfası: bağlantı, eşleştirme PIN'i, adresler ve açılışta başlatma — cam kartlar halinde.</summary>
sealed class StatusPage : Canvas
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    readonly Server _server;
    readonly Config _cfg;
    bool _autostart = IsAutostart();

    public StatusPage(Server server, Config cfg)
    {
        _server = server;
        _cfg = cfg;
    }

    protected override void Draw(Graphics g)
    {
        float gap = S(12), pad = S(18);
        Txt(g, "PC Deck", F(22, true), Color.White, new RectangleF(S(6), 0, S(300), S(ChipH)));
        float y = S(ChipH) + S(10);

        // Bağlantı
        var names = _server.ClientNames();
        var (text, color) = _server.ListenError != null ? (_server.ListenError, Ui.Red)
            : names.Count > 0 ? ("Bağlı: " + string.Join(", ", names), Ui.Green)
            : ("Telefon bekleniyor…", Ui.Orange);
        var card = new RectangleF(0, y, Width, S(64));
        Glass(g, card);
        Fill(g, new RectangleF(card.X + pad, card.Y + card.Height / 2 - S(5), S(10), S(10)), 5, color);
        Txt(g, text, F(16, true), Color.White, new RectangleF(card.X + pad + S(22), card.Y, card.Width - pad * 2 - S(22), card.Height));
        y = card.Bottom + gap;

        // PIN | adresler
        float half = (Width - gap) / 2, h = S(168);
        var left = new RectangleF(0, y, half, h);
        var right = new RectangleF(half + gap, y, half, h);
        Glass(g, left);
        Glass(g, right);

        Label(g, "Eşleştirme PIN'i (Wi-Fi)", left.X + pad, left.Y + pad);
        Txt(g, _cfg.Pin[..3] + " " + _cfg.Pin[3..], F(40, true), Color.White,
            new RectangleF(left.X + pad - S(2), left.Y + S(42), left.Width - pad * 2, S(56)));
        Chip(g, left.X + pad, left.Bottom - pad - S(ChipH), "PIN'i yenile", false, () => { _cfg.NewPin(); Invalidate(); }, Ui.IcRefresh);

        var ips = LocalIps();
        Label(g, "Wi-Fi adresi", right.X + pad, right.Y + pad);
        string addr = ips.Count > 0 ? string.Join("\n", ips.Take(2).Select(i => $"{i}  (port {_cfg.Port})")) : "Ağ bağlantısı yok";
        Txt(g, addr, F(15), Color.White, new RectangleF(right.X + pad, right.Y + S(40), right.Width - pad * 2, S(46)),
            StringAlignment.Near, StringAlignment.Near, wrap: true);
        Label(g, "USB", right.X + pad, right.Y + S(96));
        Txt(g, _server.Adb.Status, F(15), Color.White, new RectangleF(right.X + pad, right.Y + S(118), right.Width - pad * 2, S(40)),
            StringAlignment.Near, StringAlignment.Near, wrap: true);
        y = left.Bottom + gap;

        // Açılışta başlat
        var row = new RectangleF(0, y, Width, S(64));
        Glass(g, row);
        if (Hot(row)) Fill(g, row, 26, Color.FromArgb(0x12, 255, 255, 255));
        Txt(g, "Windows açılışında başlat", F(15, true), Color.White, new RectangleF(row.X + pad, row.Y + S(12), row.Width - S(80), S(22)));
        Txt(g, "PC Deck, oturum açıldığında sistem tepsisinde kendiliğinden başlar", F(12), Ui.Label2,
            new RectangleF(row.X + pad, row.Y + S(34), row.Width - S(80), S(20)));
        var check = new RectangleF(row.Right - pad - S(26), row.Y + (row.Height - S(26)) / 2, S(26), S(26));
        Fill(g, check, 13, _autostart ? Ui.Green : Color.FromArgb(0x33, 255, 255, 255));
        if (_autostart) Icon(g, Ui.IcCheck, 13, Color.White, check);
        AddHit(row, () => { SetAutostart(!_autostart); _autostart = IsAutostart(); Invalidate(); });
        y = row.Bottom + gap;

        Txt(g, "Deck ve Soundpad sayfalarında yaptığınız değişiklikler bağlı telefona anında gider; telefonda yapılanlar da buraya gelir.",
            F(13), Ui.Label2, new RectangleF(S(6), y, Width - S(12), S(44)), StringAlignment.Near, StringAlignment.Near, wrap: true);
    }

    void Label(Graphics g, string text, float x, float y) =>
        Txt(g, text.ToUpper(new System.Globalization.CultureInfo("tr-TR")), F(12, true), Ui.Label2, new RectangleF(x, y, S(400), S(18)));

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
}
