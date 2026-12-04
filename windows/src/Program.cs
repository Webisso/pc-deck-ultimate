using System.Drawing;
using System.Drawing.Drawing2D;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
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
        var cfg = Config.Load();
        var server = new Server(cfg);
        server.Start();
        Application.Run(new MainForm(server, cfg, startHidden: args.Contains("--tray")));
        server.Stop();
    }
}

/// <summary>Küçük durum penceresi + sistem tepsisi simgesi.</summary>
sealed class MainForm : Form
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    readonly Server _server;
    readonly Config _cfg;
    readonly NotifyIcon _tray;
    readonly Label _status, _addr, _pin, _usb;
    readonly CheckBox _autostart;
    readonly System.Windows.Forms.Timer _timer;
    readonly bool _startHidden;
    bool _exiting;

    public MainForm(Server server, Config cfg, bool startHidden)
    {
        _server = server;
        _cfg = cfg;
        _startHidden = startHidden;

        Text = "PC Deck";
        Icon = MakeIcon();
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(28, 28, 30);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10f);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(LogicalToDeviceUnits(400), LogicalToDeviceUnits(430));

        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Padding = new Padding(LogicalToDeviceUnits(24)), AutoScroll = false,
        };
        Controls.Add(panel);

        Label Mk(string text, float size, Color color, FontStyle style = FontStyle.Regular, int top = 0) => new()
        {
            Text = text, AutoSize = true, ForeColor = color, Font = new Font("Segoe UI", size, style),
            Margin = new Padding(0, LogicalToDeviceUnits(top), 0, 0), MaximumSize = new Size(LogicalToDeviceUnits(352), 0),
        };
        var gray = Color.FromArgb(152, 152, 159);

        panel.Controls.Add(Mk("PC Deck", 20f, Color.White, FontStyle.Bold));
        _status = Mk("Başlatılıyor…", 10f, Color.FromArgb(48, 209, 88), top: 2);
        panel.Controls.Add(_status);

        panel.Controls.Add(Mk("EŞLEŞTİRME PIN'İ (Wi-Fi)", 8.5f, gray, FontStyle.Bold, 22));
        _pin = Mk("", 30f, Color.White, FontStyle.Bold);
        panel.Controls.Add(_pin);

        panel.Controls.Add(Mk("WI-FI ADRESİ", 8.5f, gray, FontStyle.Bold, 14));
        _addr = Mk("", 11f, Color.White);
        panel.Controls.Add(_addr);

        panel.Controls.Add(Mk("USB", 8.5f, gray, FontStyle.Bold, 14));
        _usb = Mk("", 11f, Color.White);
        panel.Controls.Add(_usb);

        _autostart = new CheckBox
        {
            Text = "Windows açılışında başlat", AutoSize = true, ForeColor = Color.White,
            Margin = new Padding(0, LogicalToDeviceUnits(22), 0, 0), Checked = IsAutostart(),
        };
        _autostart.CheckedChanged += (_, _) => SetAutostart(_autostart.Checked);
        panel.Controls.Add(_autostart);

        var newPin = new Button
        {
            Text = "PIN'i yenile", AutoSize = true, FlatStyle = FlatStyle.Flat, ForeColor = Color.White,
            BackColor = Color.FromArgb(58, 58, 60), Margin = new Padding(0, LogicalToDeviceUnits(10), 0, 0),
            Padding = new Padding(LogicalToDeviceUnits(8), LogicalToDeviceUnits(3), LogicalToDeviceUnits(8), LogicalToDeviceUnits(3)),
        };
        newPin.FlatAppearance.BorderSize = 0;
        newPin.Click += (_, _) => { _cfg.NewPin(); Refresh2(); };
        panel.Controls.Add(newPin);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Pencereyi göster", null, (_, _) => ShowWindow());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Çıkış", null, (_, _) => { _exiting = true; Close(); });
        _tray = new NotifyIcon { Icon = Icon, Text = "PC Deck", Visible = true, ContextMenuStrip = menu };
        _tray.DoubleClick += (_, _) => ShowWindow();

        _timer = new System.Windows.Forms.Timer { Interval = 1000 };
        _timer.Tick += (_, _) => Refresh2();
        _timer.Start();
        Refresh2();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int dark = 1;
        try { DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)); } catch { }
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

    void Refresh2()
    {
        var names = _server.ClientNames();
        if (_server.ListenError != null)
        {
            _status.ForeColor = Color.FromArgb(255, 69, 58);
            _status.Text = _server.ListenError;
        }
        else
        {
            _status.ForeColor = names.Count > 0 ? Color.FromArgb(48, 209, 88) : Color.FromArgb(152, 152, 159);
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
            using var path = Rounded(new Rectangle(2, 2, 60, 60), 15);
            g.FillPath(bg, path);
            using var w = new SolidBrush(Color.White);
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 3; c++)
                {
                    using var cell = Rounded(new Rectangle(11 + c * 15, 18 + r * 15, 12, 12), 3);
                    g.FillPath(w, cell);
                }
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    static GraphicsPath Rounded(Rectangle r, int radius)
    {
        int d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
