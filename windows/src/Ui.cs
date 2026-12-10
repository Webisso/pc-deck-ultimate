using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WebiDeck;

/// <summary>PC penceresinin ortak renkleri, çizim yardımcıları ve telefon sembollerinin PC'deki karşılıkları.</summary>
static class Ui
{
    public static readonly Color Bg = Color.FromArgb(28, 28, 30);
    public static readonly Color Card = Color.FromArgb(44, 44, 46);
    public static readonly Color Field = Color.FromArgb(58, 58, 60);
    public static readonly Color Gray = Color.FromArgb(152, 152, 159);
    public static readonly Color Blue = Color.FromArgb(10, 132, 255);
    public static readonly Color Green = Color.FromArgb(48, 209, 88);
    public static readonly Color Orange = Color.FromArgb(255, 159, 10);
    public static readonly Color Red = Color.FromArgb(255, 69, 58);

    // Telefondaki C.Label2 / C.Label3 / C.Fill karşılıkları (saydam).
    public static readonly Color Label2 = Color.FromArgb(0x99, 0xEB, 0xEB, 0xF5);
    public static readonly Color Label3 = Color.FromArgb(0x4D, 0xEB, 0xEB, 0xF5);
    public static readonly Color Fill = Color.FromArgb(0x33, 0x78, 0x78, 0x80);

    /// <summary>Telefondaki C.Palette ile aynı sıra; butonların "color" alanı bu listeye indekstir.</summary>
    public static readonly Color[] Palette =
    {
        Color.FromArgb(10, 132, 255), Color.FromArgb(48, 209, 88), Color.FromArgb(255, 159, 10), Color.FromArgb(255, 69, 58),
        Color.FromArgb(191, 90, 242), Color.FromArgb(64, 200, 224), Color.FromArgb(255, 55, 95), Color.FromArgb(255, 214, 10),
        Color.FromArgb(94, 92, 230), Color.FromArgb(99, 99, 102),
    };

    public static Color PaletteAt(int i) => Palette[((i % Palette.Length) + Palette.Length) % Palette.Length];

    /// <summary>Simge yazı tipi: Windows 11'de Segoe Fluent Icons, Windows 10'da Segoe MDL2 Assets (kodlar ortaktır).</summary>
    public static readonly string IconFont = PickIconFont();

    static string PickIconFont()
    {
        try
        {
            using var fonts = new InstalledFontCollection();
            if (fonts.Families.Any(f => f.Name == "Segoe Fluent Icons")) return "Segoe Fluent Icons";
        }
        catch { }
        return "Segoe MDL2 Assets";
    }

    // Arayüzde kullanılan simge kodları
    public const int IcAdd = 0xE710, IcRemove = 0xE738, IcEdit = 0xE70F, IcDelete = 0xE74D, IcCheck = 0xE73E, IcStop = 0xE71A,
        IcTune = 0xE9E9, IcPhone = 0xE8EA, IcSpeed = 0xEC4A, IcGrid = 0xF0E2, IcWifi = 0xE701, IcLinkOff = 0xE8CD,
        IcRefresh = 0xE72C, IcPlay = 0xE768, IcApps = 0xF0E2, IcMusic = 0xEC4F, IcPrev = 0xE892, IcNext = 0xE893,
        IcPlayFill = 0xF5B0, IcPauseFill = 0xF8AE, IcHeadphones = 0xE7F6, IcMic = 0xE720, IcMicOff = 0xEC54,
        IcVolume = 0xE995, IcMute = 0xE74F, IcChevron = 0xE70D, IcBell = 0xEA8F;

    /// <summary>
    /// Telefondaki sembol adları (Symbols.kt) ve PC'deki karşılıkları: "icon" simge yazı tipindeki kod,
    /// yoksa (0) "glyph" işareti çizilir. Telefonda asıl Material simgesi çizilir.
    /// </summary>
    public static readonly (string name, string glyph, int icon)[] Symbols =
    {
        ("bolt", "⚡", 0xE945), ("star", "★", 0xE735), ("favorite", "♥", 0xEB52), ("home", "🏠", 0xE80F), ("apps", "▦", 0xF0E2), ("rocket", "🚀", 0),
        ("copy", "📄", 0xE8C8), ("paste", "📋", 0xE77F), ("cut", "✂", 0xE8C6), ("undo", "↶", 0xE7A7), ("redo", "↷", 0xE7A6), ("save", "💾", 0xE74E),
        ("delete", "🗑", 0xE74D), ("edit", "✎", 0xE70F), ("search", "🔍", 0xE721), ("refresh", "⟳", 0xE72C), ("add", "+", 0xE710), ("close", "✕", 0xE711),
        ("check", "✓", 0xE73E), ("screenshot", "📸", 0xF7ED), ("fullscreen", "⛶", 0xE740), ("zoom_in", "⊕", 0xE8A3), ("zoom_out", "⊖", 0xE71F), ("tab", "⇥", 0xE7FD),
        ("open", "↗", 0xE8A7), ("desktop", "🖥", 0xE977), ("monitor", "🖵", 0xE7F4), ("folder", "📁", 0xE8B7), ("terminal", ">_", 0xE756), ("code", "</>", 0xE943),
        ("keyboard", "⌨", 0xE765), ("mouse", "🖱", 0xE962), ("settings", "⚙", 0xE713), ("tune", "🎚", 0xE9E9), ("speed", "⏲", 0xEC4A), ("memory", "▣", 0xE950),
        ("storage", "🗄", 0xEDA2), ("lock", "🔒", 0xE72E), ("power", "⏻", 0xE7E8), ("sleep", "☾", 0xE708), ("timer", "⏱", 0xE916), ("notifications", "🔔", 0xEA8F),
        ("play", "▶", 0xE768), ("pause", "⏸", 0xE769), ("next", "⏭", 0xE893), ("prev", "⏮", 0xE892), ("volume_up", "🔊", 0xE995), ("volume_down", "🔉", 0xE993),
        ("volume_off", "🔇", 0xE74F), ("music", "♪", 0xEC4F), ("equalizer", "🎛", 0xE9E9), ("headphones", "🎧", 0xE7F6), ("speaker", "🔈", 0xE7F5), ("mic", "🎤", 0xE720),
        ("mic_off", "🎙", 0xEC54), ("videocam", "🎥", 0xE714), ("videocam_off", "📵", 0), ("record", "⏺", 0xE7C8), ("screen_share", "📺", 0xEC15), ("live_tv", "📺", 0xE7F4),
        ("movie", "🎬", 0xE8B2), ("camera", "📷", 0xE722), ("image", "🖼", 0xE8B9), ("game", "🎮", 0xE7FC), ("chat", "💬", 0xE8BD), ("forum", "🗨", 0xE8F2),
        ("mail", "✉", 0xE715), ("call", "📞", 0xE717), ("send", "➤", 0xE724), ("web", "🌐", 0xE774), ("public", "🌍", 0xE909), ("link", "🔗", 0xE71B),
        ("download", "⬇", 0xE896), ("upload", "⬆", 0xE898), ("wifi", "📶", 0xE701), ("calculate", "🖩", 0xE8EF), ("note", "📝", 0xE70B), ("dashboard", "▤", 0xF246),
        ("layers", "❖", 0xE81E), ("brush", "🖌", 0xE771), ("palette", "🎨", 0xE790),
    };

    public static (string glyph, int icon) Symbol(string name)
    {
        foreach (var s in Symbols) if (s.name == name) return (s.glyph, s.icon);
        return ("⚡", 0xE945);
    }

    public static Button Btn(string text, Color? back = null)
    {
        var b = new RoundButton
        {
            Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlatStyle = FlatStyle.Flat,
            BackColor = back ?? Field, ForeColor = Color.White, UseVisualStyleBackColor = false,
            Padding = new Padding(12, 5, 12, 5), Margin = new Padding(0, 0, 8, 0),
            Font = new Font("Segoe UI Semibold", 9.75f),
        };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }

    public static Label Lbl(string text, bool dim = false, float size = 10f, FontStyle style = FontStyle.Regular) => new()
    {
        Text = text, AutoSize = true, ForeColor = dim ? Gray : Color.White, Font = new Font("Segoe UI", size, style),
        Margin = new Padding(0, 6, 8, 0),
    };

    /// <summary>Telefondaki SectionLabel: küçük, kalın, büyük harfli başlık.</summary>
    public static Label Section(string text) => new()
    {
        Text = text.ToUpper(new System.Globalization.CultureInfo("tr-TR")), AutoSize = true, ForeColor = Gray,
        Font = new Font("Segoe UI Semibold", 8.5f), Margin = new Padding(0, 14, 0, 6),
    };

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var p = new GraphicsPath();
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static Color Mix(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    // --- Duvar kâğıdı (telefondaki Wallpaper ile aynı renk lekeleri)

    static Bitmap? _wall;

    static Bitmap Wallpaper(Size size)
    {
        size = new Size(Math.Max(1, size.Width), Math.Max(1, size.Height));
        if (_wall != null && _wall.Size == size) return _wall;
        _wall?.Dispose();
        var bmp = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Black);
        float r = Math.Max(size.Width, size.Height);
        void Blob(int argb, float x, float y, float radius)
        {
            var c = Color.FromArgb(argb);
            float cx = size.Width * x, cy = size.Height * y, rr = r * radius;
            using var path = new GraphicsPath();
            path.AddEllipse(cx - rr, cy - rr, rr * 2, rr * 2);
            using var brush = new PathGradientBrush(path)
            {
                CenterColor = c, SurroundColors = new[] { Color.FromArgb(0, c) }, CenterPoint = new PointF(cx, cy),
            };
            g.FillPath(brush, path);
        }
        Blob(0x590A84FF, 0.05f, 0.0f, 0.65f);
        Blob(0x4DBF5AF2, 1.0f, 0.15f, 0.55f);
        Blob(0x3830D158, 0.75f, 1.05f, 0.5f);
        Blob(0x33FF375F, 0.1f, 1.0f, 0.45f);
        return _wall = bmp;
    }

    /// <summary>Denetimin arkasına, pencerenin tamamına yayılan duvar kâğıdının o denetime düşen parçasını çizer.</summary>
    public static void PaintWallpaper(Graphics g, Control c)
    {
        var form = c.FindForm();
        if (form == null || !form.IsHandleCreated) { g.Clear(Bg); return; }
        var o = ReferenceEquals(form, c) ? Point.Empty : form.PointToClient(c.PointToScreen(Point.Empty));
        var bmp = Wallpaper(form.ClientSize);
        var mode = g.CompositingMode;
        g.CompositingMode = CompositingMode.SourceCopy;
        g.DrawImage(bmp, new Rectangle(-o.X, -o.Y, bmp.Width, bmp.Height));
        g.CompositingMode = mode;
    }

    /// <summary>Renk paletinden seçim yapan yuvarlak düğme sırası.</summary>
    public static FlowLayoutPanel ColorPicker(int selected, Action<int> onPick, int size)
    {
        var flow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 2) };
        var buttons = new List<RoundButton>();
        void Mark(int sel)
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                buttons[i].Ring = i == sel;
                buttons[i].Text = i == sel ? "✓" : "";
                buttons[i].Invalidate();
            }
        }
        for (int i = 0; i < Palette.Length; i++)
        {
            int idx = i;
            var b = new RoundButton
            {
                Width = size, Height = size, FlatStyle = FlatStyle.Flat, BackColor = Palette[i], ForeColor = Color.White,
                UseVisualStyleBackColor = false, Margin = new Padding(0, 0, 8, 0), TabStop = false,
            };
            b.Click += (_, _) => { Mark(idx); onPick(idx); };
            buttons.Add(b);
            flow.Controls.Add(b);
        }
        Mark(((selected % Palette.Length) + Palette.Length) % Palette.Length);
        return flow;
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public static void DarkTitleBar(IntPtr handle)
    {
        int dark = 1;
        try { DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int)); } catch { }
    }
}

/// <summary>Koyu temalı pencere tabanı.</summary>
class DarkForm : Form
{
    public DarkForm()
    {
        BackColor = Ui.Bg;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10f);
        AutoScaleMode = AutoScaleMode.Dpi;
    }

    /// <summary>96 dpi'ye göre verilen ölçüyü pencerenin dpi'sine çevirir.</summary>
    protected int S(int v) => LogicalToDeviceUnits(v);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Ui.DarkTitleBar(Handle);
    }
}

/// <summary>Hap biçimli, kenarları yumuşatılmış düğme (telefondaki FilledAction / Chip görünümü).</summary>
sealed class RoundButton : Button
{
    bool _hot, _pressed;

    /// <summary>Seçili renk düğmesinin beyaz halkası.</summary>
    public bool Ring { get; set; }

    protected override void OnMouseEnter(EventArgs e) { _hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hot = _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _pressed = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Ui.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var color = BackColor;
        if (!Enabled) color = Ui.Mix(color, Ui.Bg, 0.6f);
        else if (_pressed) color = Ui.Mix(color, Color.Black, 0.18f);
        else if (_hot) color = Ui.Mix(color, Color.White, 0.12f);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        using (var path = Ui.Rounded(r, Height / 2f))
        using (var fill = new SolidBrush(color))
            g.FillPath(fill, path);
        if (Ring || (Focused && ShowFocusCues))
        {
            float w = Ring ? LogicalToDeviceUnits(3) : 1.5f;
            r.Inflate(-w / 2, -w / 2);
            using var path = Ui.Rounded(r, Height / 2f);
            using var pen = new Pen(Ring ? Color.White : Color.FromArgb(150, 255, 255, 255), w);
            g.DrawPath(pen, path);
        }
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? ForeColor : Ui.Gray,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }
}

/// <summary>Kontrol Merkezi tarzı kalın kaydırıcı (telefondaki IosSlider).</summary>
sealed class SlimSlider : Control
{
    int _value;
    public int Minimum { get; set; }
    public int Maximum { get; set; } = 100;
    public event EventHandler? ValueChanged;

    public int Value
    {
        get => _value;
        set
        {
            value = Math.Clamp(value, Minimum, Maximum);
            if (value == _value) return;
            _value = value;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public SlimSlider()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = 30;
        Cursor = Cursors.Hand;
    }

    void Track(int x) => Value = Minimum + (int)Math.Round((Maximum - Minimum) * Math.Clamp(x / (float)Math.Max(1, Width), 0f, 1f));

    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Track(e.X); base.OnMouseDown(e); }
    protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Track(e.X); base.OnMouseMove(e); }
    protected override void OnMouseWheel(MouseEventArgs e) { Value += Math.Sign(e.Delta) * Math.Max(1, (Maximum - Minimum) / 20); base.OnMouseWheel(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Ui.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0, 0, Width, Height);
        using var path = Ui.Rounded(r, Height * 0.32f);
        using (var back = new SolidBrush(Ui.Field)) g.FillPath(back, path);
        float f = Maximum > Minimum ? (_value - Minimum) / (float)(Maximum - Minimum) : 0;
        g.SetClip(path);
        using (var fill = new SolidBrush(Enabled ? Color.White : Color.FromArgb(120, 120, 124)))
            g.FillRectangle(fill, 0, 0, Width * f, Height);
        g.ResetClip();
    }
}

/// <summary>
/// Tamamı elle çizilen sayfa tabanı: duvar kâğıdını boyar, çizim sırasında kaydedilen
/// tıklama bölgelerini ve sürükle-bırakı yönetir. Ölçüler 96 dpi'ye göre verilir.
/// </summary>
abstract class Canvas : Control
{
    protected sealed class Hit
    {
        public RectangleF Rect;
        public Action? Click, Right;
        public object? Tag;
        public bool Drag;
        public Action<float>? Slide;
    }

    readonly List<Hit> _hits = new();
    readonly Dictionary<(string, float, FontStyle), Font> _fonts = new();
    Hit? _down, _slide;
    RectangleF _hotRect;

    protected Point MouseAt { get; private set; } = new(-1, -1);
    protected Point DownAt { get; private set; }
    /// <summary>Sürükleme sürerken sürüklenen öğenin etiketi.</summary>
    protected object? DragTag { get; private set; }

    protected Canvas()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected float K => DeviceDpi / 96f;
    protected float S(float v) => v * K;

    protected abstract void Draw(Graphics g);
    protected virtual void OnDrop(object source, object target) { }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Ui.PaintWallpaper(g, this);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        _hits.Clear();
        Draw(g);
    }

    // --- Girdi

    protected Hit AddHit(RectangleF r, Action? click, Action? right = null, object? tag = null, bool drag = false)
    {
        var h = new Hit { Rect = r, Click = click, Right = right, Tag = tag, Drag = drag };
        _hits.Add(h);
        return h;
    }

    Hit? HitAt(Point p, bool tagged = false)
    {
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].Rect.Contains(p) && (!tagged || _hits[i].Tag != null)) return _hits[i];
        return null;
    }

    protected bool Hot(RectangleF r) => DragTag == null && _slide == null && r.Contains(MouseAt);

    void SlideTo(int x)
    {
        var r = _slide!.Rect;
        _slide.Slide!(Math.Clamp((x - r.X) / Math.Max(1, r.Width), 0f, 1f));
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        _down = HitAt(e.Location);
        DownAt = e.Location;
        if (e.Button == MouseButtons.Left && _down?.Slide != null)
        {
            _slide = _down;
            SlideTo(e.X);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        MouseAt = e.Location;
        if (_slide != null) { SlideTo(e.X); return; }
        if (DragTag == null && _down is { Drag: true } && e.Button == MouseButtons.Left &&
            (Math.Abs(e.X - DownAt.X) > S(6) || Math.Abs(e.Y - DownAt.Y) > S(6)))
            DragTag = _down.Tag;
        if (DragTag != null)
        {
            Cursor = Cursors.SizeAll;
            Invalidate();
            return;
        }
        var h = HitAt(e.Location);
        Cursor = h?.Click != null || h?.Slide != null ? Cursors.Hand : Cursors.Default;
        var rect = h?.Rect ?? RectangleF.Empty;
        if (rect != _hotRect) { _hotRect = rect; Invalidate(); }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_slide != null) { _slide = null; _down = null; Invalidate(); return; }
        var down = _down;
        _down = null;
        if (DragTag != null)
        {
            var source = DragTag;
            DragTag = null;
            Cursor = Cursors.Default;
            var target = HitAt(e.Location, tagged: true);
            if (target?.Tag != null && !Equals(target.Tag, source)) OnDrop(source, target.Tag);
            Invalidate();
            return;
        }
        var h = HitAt(e.Location);
        if (h == null || down == null || h.Rect != down.Rect) return;
        if (e.Button == MouseButtons.Left) h.Click?.Invoke();
        else if (e.Button == MouseButtons.Right) h.Right?.Invoke();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (DragTag != null) return;
        MouseAt = new Point(-1, -1);
        _hotRect = RectangleF.Empty;
        Invalidate();
    }

    // --- Çizim yardımcıları

    protected Font F(float size, bool bold = false, string family = "Segoe UI")
    {
        if (bold && family == "Segoe UI") family = "Segoe UI Semibold";
        var key = (family, (float)Math.Round(size * K, 1), FontStyle.Regular);
        if (!_fonts.TryGetValue(key, out var f))
            _fonts[key] = f = new Font(family, Math.Max(1f, key.Item2), FontStyle.Regular, GraphicsUnit.Pixel);
        return f;
    }

    static StringFormat Format(StringAlignment h, StringAlignment v, bool wrap)
    {
        var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = h, LineAlignment = v, Trimming = StringTrimming.EllipsisCharacter };
        // Tek satırda LineLimit kapalı: satır yüksekliği dikdörtgeni biraz aşsa da (simge, emoji) çizilsin.
        if (!wrap) sf.FormatFlags = (sf.FormatFlags | StringFormatFlags.NoWrap) & ~StringFormatFlags.LineLimit;
        sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
        return sf;
    }

    protected void Txt(Graphics g, string s, Font f, Color c, RectangleF r,
        StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center, bool wrap = false)
    {
        using var sf = Format(h, v, wrap);
        using var b = new SolidBrush(c);
        g.DrawString(s, f, b, r, sf);
    }

    protected SizeF Measure(Graphics g, string s, Font f, float width = 100000)
    {
        using var sf = Format(StringAlignment.Near, StringAlignment.Near, width < 100000);
        return g.MeasureString(s, f, new SizeF(width, 100000), sf);
    }

    protected void Icon(Graphics g, int code, float size, Color c, RectangleF r) =>
        Txt(g, char.ConvertFromUtf32(code), F(size, false, Ui.IconFont), c, r, StringAlignment.Center);

    protected void Fill(Graphics g, RectangleF r, float radius, Color c)
    {
        using var path = Ui.Rounded(r, S(radius));
        using var b = new SolidBrush(c);
        g.FillPath(b, path);
    }

    protected void Stroke(Graphics g, RectangleF r, float radius, Color c, float width = 1)
    {
        using var path = Ui.Rounded(r, S(radius));
        using var pen = new Pen(c, width);
        g.DrawPath(pen, path);
    }

    protected void Gradient(Graphics g, RectangleF r, float radius, Color top, Color bottom)
    {
        if (r.Width < 1 || r.Height < 1) return;
        using var path = Ui.Rounded(r, S(radius));
        using var b = new LinearGradientBrush(r, top, bottom, 90f) { WrapMode = WrapMode.TileFlipXY };
        g.FillPath(b, path);
    }

    /// <summary>Telefondaki GlassCard.</summary>
    protected void Glass(Graphics g, RectangleF r, float radius = 26)
    {
        Gradient(g, r, radius, Color.FromArgb(0x2E, 255, 255, 255), Color.FromArgb(0x17, 255, 255, 255));
        Stroke(g, r, radius, Color.FromArgb(0x24, 255, 255, 255));
    }

    /// <summary>Deck butonu / soundpad tuşu zemini (telefondaki renk geçişi).</summary>
    protected void Tile(Graphics g, RectangleF r, Color color, bool neutral = false, float radius = 22)
    {
        if (neutral) Gradient(g, r, radius, Color.FromArgb(0x3D, 255, 255, 255), Color.FromArgb(0x1F, 255, 255, 255));
        else Gradient(g, r, radius, Ui.Mix(color, Color.White, 0.12f), Ui.Mix(color, Color.Black, 0.22f));
    }

    /// <summary>Boş hücre: kesiksiz ince çerçeve ve artı işareti.</summary>
    protected void EmptyTile(Graphics g, RectangleF r, bool hot, float radius = 22)
    {
        Fill(g, r, radius, Color.FromArgb(hot ? 0x30 : 0x1A, 255, 255, 255));
        Stroke(g, r, radius, Color.FromArgb(0x40, 255, 255, 255));
        Icon(g, Ui.IcAdd, 22, Ui.Label2, r);
    }

    /// <summary>Ses dalgası simgesi (telefondaki GraphicEq).</summary>
    protected void Wave(Graphics g, RectangleF r, Color c)
    {
        float[] heights = { 0.25f, 0.62f, 1f, 0.62f, 0.25f };
        float size = Math.Min(r.Width, r.Height), bar = size * 0.1f, step = size * 0.19f;
        float x = r.X + r.Width / 2 - (step * 4 + bar) / 2, cy = r.Y + r.Height / 2;
        using var b = new SolidBrush(c);
        foreach (var h in heights)
        {
            float bh = size * 0.8f * h;
            using var path = Ui.Rounded(new RectangleF(x, cy - bh / 2, bar, bh), bar / 2);
            g.FillPath(b, path);
            x += step;
        }
    }

    /// <summary>Telefondaki IosSlider: kalın, beyaz dolgulu kaydırıcı. Tıklanan ya da sürüklenen konum değeri belirler.</summary>
    protected void Slider(Graphics g, RectangleF r, float value, Action<float> onChange, int icon = 0, bool dimmed = false)
    {
        value = Math.Clamp(value, 0f, 1f);
        using (var path = Ui.Rounded(r, r.Height * 0.32f))
        {
            using (var back = new SolidBrush(Ui.Fill)) g.FillPath(back, path);
            // Dolgu, aynı yuvarlak şeklin dikey bir çizgiyle kesilmiş hali: köşeler yumuşak kalır.
            var state = g.Save();
            g.SetClip(new RectangleF(r.X, r.Y, r.Width * value, r.Height), CombineMode.Intersect);
            using (var fill = new SolidBrush(dimmed ? Color.FromArgb(0x80, 255, 255, 255) : Color.White)) g.FillPath(fill, path);
            g.Restore(state);
        }
        if (icon != 0)
            Icon(g, icon, r.Height / K * 0.42f, value > 0.12f ? Color.FromArgb(0x3A, 0x3A, 0x3C) : Ui.Label2,
                new RectangleF(r.X + r.Height * 0.14f, r.Y, r.Height * 0.8f, r.Height));
        AddHit(r, null).Slide = onChange;
    }

    public const float ChipH = 36;

    /// <summary>
    /// Telefondaki Chip. x, sol kenardır; fromRight ise sağ kenardır. Çizilen dikdörtgeni döndürür.
    /// </summary>
    protected RectangleF Chip(Graphics g, float x, float y, string text, bool selected, Action? click,
        int icon = 0, bool fromRight = false, Action? right = null)
    {
        var font = F(14, true);
        float pad = S(14), gap = S(6), iconW = icon != 0 ? S(16) : 0;
        float textW = text.Length > 0 ? (float)Math.Ceiling(Measure(g, text, font).Width) : 0;
        float w = pad * 2 + iconW + textW + (iconW > 0 && textW > 0 ? gap : 0);
        var r = new RectangleF(fromRight ? x - w : x, y, w, S(ChipH));
        bool hot = click != null && Hot(r);
        Fill(g, r, ChipH / 2, selected ? (hot ? Color.FromArgb(230, 230, 235) : Color.White)
            : Color.FromArgb(hot ? 0x5C : 0x33, 0x78, 0x78, 0x80));
        var fg = selected ? Color.Black : Color.White;
        float cx = r.X + pad;
        if (icon != 0)
        {
            Icon(g, icon, 15, fg, new RectangleF(cx, r.Y, iconW, r.Height));
            cx += iconW + gap;
        }
        if (textW > 0) Txt(g, text, font, fg, new RectangleF(cx, r.Y - S(1), textW + 2, r.Height));
        if (click != null || right != null) AddHit(r, click, right);
        return r;
    }

    /// <summary>Telefondaki Stepper: − etiket değer +.</summary>
    protected RectangleF Stepper(Graphics g, float x, float y, string label, int value, int min, int max, Action<int> onChange)
    {
        var font = F(14, true);
        string text = $"{label}  {value}";
        float textW = (float)Math.Ceiling(Measure(g, text, font).Width), b = S(28), pad = S(6), gap = S(8);
        var r = new RectangleF(x, y, pad * 2 + b * 2 + gap * 2 + textW, S(ChipH));
        Fill(g, r, ChipH / 2, Ui.Fill);
        void Step(float bx, int icon, bool enabled, int next)
        {
            var br = new RectangleF(bx, r.Y + (r.Height - b) / 2, b, b);
            Fill(g, br, 14, Color.FromArgb(enabled && Hot(br) ? 0x66 : 0x33, 255, 255, 255));
            Icon(g, icon, 12, enabled ? Color.White : Ui.Label3, br);
            if (enabled) AddHit(br, () => onChange(next));
        }
        Step(r.X + pad, Ui.IcRemove, value > min, value - 1);
        Txt(g, text, font, Color.White, new RectangleF(r.X + pad + b + gap, r.Y - S(1), textW + 2, r.Height));
        Step(r.Right - pad - b, Ui.IcAdd, value < max, value + 1);
        return r;
    }
}

/// <summary>Uygulama simgeleri (Shell.IconPng) için arayüz tarafı önbelleği. Simge arka planda yüklenir, hazır olunca <see cref="Loaded"/> tetiklenir.</summary>
static class IconCache
{
    static readonly Dictionary<string, Image?> Icons = new(StringComparer.OrdinalIgnoreCase);
    static SynchronizationContext? _ui;

    /// <summary>Arayüz iş parçacığında tetiklenir.</summary>
    public static event Action? Loaded;

    /// <summary>Yalnızca arayüz iş parçacığından çağrılır. Simge henüz yoksa null döner.</summary>
    public static Image? Get(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (Icons.TryGetValue(path, out var img)) return img;
        Icons[path] = null;
        _ui ??= SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        var ui = _ui;
        Task.Run(() =>
        {
            var b64 = Shell.IconPng(path);
            if (b64 == "") return;
            var loaded = Image.FromStream(new MemoryStream(Convert.FromBase64String(b64)));
            ui.Post(_ => { Icons[path] = loaded; Loaded?.Invoke(); }, null);
        });
        return null;
    }
}
