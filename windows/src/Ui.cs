using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PCDeck;

/// <summary>PC penceresinin ortak renkleri, denetim fabrikaları ve telefon sembollerinin PC'deki karşılıkları.</summary>
static class Ui
{
    public static readonly Color Bg = Color.FromArgb(28, 28, 30);
    public static readonly Color Card = Color.FromArgb(44, 44, 46);
    public static readonly Color Field = Color.FromArgb(58, 58, 60);
    public static readonly Color Gray = Color.FromArgb(152, 152, 159);
    public static readonly Color Blue = Color.FromArgb(10, 132, 255);
    public static readonly Color Green = Color.FromArgb(48, 209, 88);
    public static readonly Color Red = Color.FromArgb(255, 69, 58);

    /// <summary>Telefondaki C.Palette ile aynı sıra; butonların "color" alanı bu listeye indekstir.</summary>
    public static readonly Color[] Palette =
    {
        Color.FromArgb(10, 132, 255), Color.FromArgb(48, 209, 88), Color.FromArgb(255, 159, 10), Color.FromArgb(255, 69, 58),
        Color.FromArgb(191, 90, 242), Color.FromArgb(64, 200, 224), Color.FromArgb(255, 55, 95), Color.FromArgb(255, 214, 10),
        Color.FromArgb(94, 92, 230), Color.FromArgb(99, 99, 102),
    };

    public static Color PaletteAt(int i) => Palette[((i % Palette.Length) + Palette.Length) % Palette.Length];

    /// <summary>
    /// Telefondaki sembol adları (Symbols.kt) ve PC önizlemesinde kullanılan yaklaşık karşılıkları.
    /// Telefonda asıl Material simgesi çizilir; buradaki işaret yalnızca PC'de tanımak içindir.
    /// </summary>
    public static readonly (string name, string glyph)[] Symbols =
    {
        ("bolt", "⚡"), ("star", "★"), ("favorite", "♥"), ("home", "🏠"), ("apps", "▦"), ("rocket", "🚀"),
        ("copy", "📄"), ("paste", "📋"), ("cut", "✂"), ("undo", "↶"), ("redo", "↷"), ("save", "💾"),
        ("delete", "🗑"), ("edit", "✎"), ("search", "🔍"), ("refresh", "⟳"), ("add", "+"), ("close", "✕"),
        ("check", "✓"), ("screenshot", "📸"), ("fullscreen", "⛶"), ("zoom_in", "⊕"), ("zoom_out", "⊖"), ("tab", "⇥"),
        ("open", "↗"), ("desktop", "🖥"), ("monitor", "🖵"), ("folder", "📁"), ("terminal", ">_"), ("code", "</>"),
        ("keyboard", "⌨"), ("mouse", "🖱"), ("settings", "⚙"), ("tune", "🎚"), ("speed", "⏲"), ("memory", "▣"),
        ("storage", "🗄"), ("lock", "🔒"), ("power", "⏻"), ("sleep", "☾"), ("timer", "⏱"), ("notifications", "🔔"),
        ("play", "▶"), ("pause", "⏸"), ("next", "⏭"), ("prev", "⏮"), ("volume_up", "🔊"), ("volume_down", "🔉"),
        ("volume_off", "🔇"), ("music", "♪"), ("equalizer", "🎛"), ("headphones", "🎧"), ("speaker", "🔈"), ("mic", "🎤"),
        ("mic_off", "🎙"), ("videocam", "🎥"), ("videocam_off", "📵"), ("record", "⏺"), ("screen_share", "📺"), ("live_tv", "📺"),
        ("movie", "🎬"), ("camera", "📷"), ("image", "🖼"), ("game", "🎮"), ("chat", "💬"), ("forum", "🗨"),
        ("mail", "✉"), ("call", "📞"), ("send", "➤"), ("web", "🌐"), ("public", "🌍"), ("link", "🔗"),
        ("download", "⬇"), ("upload", "⬆"), ("wifi", "📶"), ("calculate", "🖩"), ("note", "📝"), ("dashboard", "▤"),
        ("layers", "❖"), ("brush", "🖌"), ("palette", "🎨"),
    };

    public static string Glyph(string name)
    {
        foreach (var s in Symbols) if (s.name == name) return s.glyph;
        return "⚡";
    }

    public static Button Btn(string text, Color? back = null)
    {
        var b = new Button
        {
            Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlatStyle = FlatStyle.Flat,
            BackColor = back ?? Field, ForeColor = Color.White, UseVisualStyleBackColor = false,
            Padding = new Padding(8, 3, 8, 3), Margin = new Padding(0, 0, 8, 0),
        };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }

    public static Label Lbl(string text, bool dim = false, float size = 10f, FontStyle style = FontStyle.Regular) => new()
    {
        Text = text, AutoSize = true, ForeColor = dim ? Gray : Color.White, Font = new Font("Segoe UI", size, style),
        Margin = new Padding(0, 6, 8, 0),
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

    /// <summary>Renk paletinden seçim yapan düğme sırası.</summary>
    public static FlowLayoutPanel ColorPicker(int selected, Action<int> onPick, int size)
    {
        var flow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        var buttons = new List<Button>();
        void Mark(int sel)
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                buttons[i].FlatAppearance.BorderSize = i == sel ? 3 : 0;
                buttons[i].Text = i == sel ? "✓" : "";
            }
        }
        for (int i = 0; i < Palette.Length; i++)
        {
            int idx = i;
            var b = new Button
            {
                Width = size, Height = size, FlatStyle = FlatStyle.Flat, BackColor = Palette[i], ForeColor = Color.White,
                UseVisualStyleBackColor = false, Margin = new Padding(0, 0, 6, 0), TabStop = false,
            };
            b.FlatAppearance.BorderColor = Color.White;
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
