using System.Drawing;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Forms;

namespace WebiDeck;

/// <summary>
/// Yedekleme: ekran düzeni, deck profilleri, soundpad listesi ve ayarlar tek bir .webipc dosyasına
/// (okunabilir JSON) yazılır ve oradan geri yüklenir. PIN ve bağlantı bilgileri dosyaya girmez.
/// </summary>
static class Backup
{
    public const string Extension = ".webipc";
    public const string Filter = "WebiDeck yedeği (*.webipc)|*.webipc|Tüm dosyalar (*.*)|*.*";
    const string Format = "webideck-backup";
    const int Version = 1;

    /// <summary>Yedeğin bölümleri: anahtar, görünen ad.</summary>
    public static readonly (string key, string name)[] Parts =
    {
        ("layout", "Ekran düzeni (sayfalar ve widget'lar)"),
        ("deck", "Deck (profiller ve butonlar)"),
        ("sounds", "Soundpad (ses listesi)"),
        ("settings", "Ayarlar (soundpad aygıtları, hava durumu konumu)"),
    };

    static readonly JsonSerializerOptions Compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static JsonObject Build(Server server)
    {
        var cfg = server.Cfg;
        var doc = new JsonObject
        {
            ["format"] = Format,
            ["version"] = Version,
            ["app"] = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "",
            ["created"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:sszzz"),
        };
        foreach (var kind in SyncStore.Kinds)
        {
            try { if (server.Store.Get(kind) is { Length: > 0 } json) doc[kind] = JsonNode.Parse(json); }
            catch { }
        }
        doc["settings"] = new JsonObject
        {
            ["soundpad"] = new JsonObject
            {
                ["device"] = cfg.SoundpadDevice ?? "", ["monitor"] = cfg.SoundpadMonitor, ["volume"] = cfg.SoundpadVolume,
                ["mic"] = cfg.SoundpadMic ?? "", ["micVolume"] = cfg.SoundpadMicVolume,
            },
            ["weather"] = new JsonObject
            {
                ["place"] = cfg.WeatherPlace ?? "", ["lat"] = cfg.WeatherLat, ["lon"] = cfg.WeatherLon, ["fahrenheit"] = cfg.WeatherFahrenheit,
            },
        };
        return doc;
    }

    public static void Export(Server server, string path) => File.WriteAllText(path, Build(server).ToJsonString(Pretty));

    /// <summary>Dosyayı okur ve doğrular. Geçersizse açıklayıcı bir hata fırlatır.</summary>
    public static JsonObject Read(string path)
    {
        if (new FileInfo(path).Length > 32 * 1024 * 1024) throw new InvalidDataException("Dosya bir WebiDeck yedeği olamayacak kadar büyük.");
        JsonObject? doc;
        try { doc = JsonNode.Parse(File.ReadAllText(path)) as JsonObject; }
        catch (JsonException) { doc = null; }
        if (doc == null || doc.Str("format") != Format) throw new InvalidDataException("Bu dosya bir WebiDeck yedeği değil.");
        if (doc.Int("version") > Version) throw new InvalidDataException("Bu yedek WebiDeck'in daha yeni bir sürümüyle oluşturulmuş. Önce uygulamayı güncelleyin.");
        return doc;
    }

    public static bool Has(JsonObject doc, string part) => part == "sounds" ? doc[part] is JsonArray or JsonObject : doc[part] is JsonObject;

    /// <summary>Bölümün içeriğinin kısa özeti ("3 sayfa", "2 profil"…).</summary>
    public static string Describe(JsonObject doc, string part)
    {
        try
        {
            switch (part)
            {
                case "layout":
                {
                    var pages = (doc["layout"]?["pages"] as JsonArray)?.OfType<JsonObject>().ToList() ?? new();
                    int widgets = pages.SelectMany(p => (p["slides"] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>())
                        .Sum(s => (s["widgets"] as JsonArray)?.Count ?? 0);
                    return $"{pages.Count} sayfa, {widgets} widget";
                }
                case "deck":
                {
                    var profiles = (doc["deck"]?["profiles"] as JsonArray)?.OfType<JsonObject>().ToList() ?? new();
                    return $"{profiles.Count} profil, {profiles.Sum(p => (p["buttons"] as JsonObject)?.Count ?? 0)} buton";
                }
                case "sounds":
                {
                    var list = doc["sounds"] as JsonArray ?? doc["sounds"]?["sounds"] as JsonArray;
                    return $"{list?.Count ?? 0} ses";
                }
                case "settings":
                {
                    var place = doc["settings"]?["weather"].Str("place") ?? "";
                    return place.Length > 0 ? "hava durumu: " + place : "soundpad ayarları";
                }
            }
        }
        catch { }
        return "";
    }

    /// <summary>Seçilen bölümleri mevcut verinin yerine yazar; telefonlara ve açık sayfalara anında yayılır.</summary>
    public static void Apply(Server server, JsonObject doc, IEnumerable<string> parts)
    {
        foreach (var part in parts)
        {
            if (!Has(doc, part)) continue;
            if (part != "settings")
            {
                server.Store.Set(part, doc[part]!.ToJsonString(Compact), null);
                continue;
            }
            var cfg = server.Cfg;
            if (doc["settings"]?["soundpad"] is JsonObject sp)
            {
                cfg.SoundpadDevice = sp.Str("device");
                cfg.SoundpadMonitor = sp["monitor"]?.GetValueKind() != JsonValueKind.False;
                cfg.SoundpadVolume = (float)Math.Clamp(sp.Dbl("volume", 1), 0, 1);
                cfg.SoundpadMic = sp.Str("mic");
                cfg.SoundpadMicVolume = (float)Math.Clamp(sp.Dbl("micVolume", 1), 0, 2);
            }
            if (doc["settings"]?["weather"] is JsonObject we)
            {
                var place = we.Str("place");
                double lat = we.Dbl("lat"), lon = we.Dbl("lon");
                bool valid = place.Length > 0 && Math.Abs(lat) <= 90 && Math.Abs(lon) <= 180;
                cfg.WeatherPlace = valid ? place : null;
                if (valid) { cfg.WeatherLat = lat; cfg.WeatherLon = lon; }
                cfg.WeatherFahrenheit = we["fahrenheit"]?.GetValueKind() == JsonValueKind.True;
            }
            cfg.Save();
            server.SettingsImported();
        }
    }

    // --- Pencereler

    public static void ExportWithDialog(Control owner, Server server)
    {
        using var d = new SaveFileDialog
        {
            Title = "Dışa aktar", Filter = Filter, DefaultExt = "webipc", AddExtension = true,
            FileName = $"WebiDeck-{DateTime.Now:yyyy-MM-dd}{Extension}",
        };
        if (d.ShowDialog(owner.FindForm()) != DialogResult.OK) return;
        try
        {
            Export(server, d.FileName);
            MessageBox.Show(owner, "Yedek kaydedildi:\n" + d.FileName +
                "\n\nSoundpad sesleri dosya yolu olarak kaydedilir; ses dosyalarının kendisi yedeğe girmez.", "WebiDeck");
        }
        catch (Exception e) { MessageBox.Show(owner, "Yedek kaydedilemedi: " + e.Message, "WebiDeck", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    public static void ImportWithDialog(Control owner, Server server)
    {
        using var open = new OpenFileDialog { Title = "İçe aktar", Filter = Filter };
        if (open.ShowDialog(owner.FindForm()) != DialogResult.OK) return;
        try
        {
            var doc = Read(open.FileName);
            using var pick = new ImportDialog(doc, Path.GetFileName(open.FileName));
            if (pick.ShowDialog(owner.FindForm()) != DialogResult.OK || pick.Selected.Count == 0) return;
            // Geri dönülebilsin diye mevcut durum önce otomatik yedeklenir.
            string safety = "";
            try
            {
                var dir = Path.Combine(Config.Dir, "backups");
                Directory.CreateDirectory(dir);
                safety = Path.Combine(dir, $"ice-aktarma-oncesi-{DateTime.Now:yyyyMMdd-HHmmss}{Extension}");
                Export(server, safety);
            }
            catch (Exception e) { Log.Write("safety backup: " + e.Message); safety = ""; }
            Apply(server, doc, pick.Selected);
            MessageBox.Show(owner, "İçe aktarıldı." + (safety.Length > 0 ? "\n\nÖnceki durumunuz şuraya yedeklendi:\n" + safety : ""), "WebiDeck");
        }
        catch (Exception e) { MessageBox.Show(owner, "İçe aktarılamadı: " + e.Message, "WebiDeck", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}

/// <summary>İçe aktarılacak bölümlerin seçimi.</summary>
sealed class ImportDialog : DarkForm
{
    readonly List<(string key, CheckBox box)> _boxes = new();

    public List<string> Selected => _boxes.Where(b => b.box.Checked).Select(b => b.key).ToList();

    public ImportDialog(JsonObject doc, string fileName)
    {
        Text = "İçe aktar";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(S(460), S(330));
        Padding = new Padding(S(16));

        var root = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        root.Controls.Add(Ui.Lbl(fileName, size: 11f, style: FontStyle.Bold));
        var created = doc.Str("created");
        var info = DateTime.TryParse(created, out var when) ? $"{when:d MMMM yyyy HH:mm} tarihinde oluşturuldu" : "";
        if (doc.Str("app").Length > 0) info += (info.Length > 0 ? " · " : "") + "sürüm " + doc.Str("app");
        if (info.Length > 0) root.Controls.Add(Ui.Lbl(info, dim: true, size: 9f));
        root.Controls.Add(Ui.Section("Neler içe aktarılsın?"));

        foreach (var (key, name) in Backup.Parts)
        {
            bool has = Backup.Has(doc, key);
            var box = new CheckBox
            {
                Text = has ? $"{name} — {Backup.Describe(doc, key)}" : $"{name} — yedekte yok",
                AutoSize = true, Checked = has, Enabled = has, ForeColor = Color.White, Margin = new Padding(0, S(4), 0, S(4)),
            };
            _boxes.Add((key, box));
            root.Controls.Add(box);
        }
        var warn = Ui.Lbl("Seçilen bölümler şu anki verinizin yerine geçer ve bağlı telefona hemen gönderilir. Mevcut durumunuz önce otomatik olarak yedeklenir.",
            dim: true, size: 9f);
        warn.MaximumSize = new Size(S(428), 0);
        warn.Margin = new Padding(0, S(10), 0, 0);
        root.Controls.Add(warn);

        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Width = S(428), Margin = new Padding(0, S(14), 0, 0) };
        var ok = Ui.Btn("İçe aktar", Ui.Blue);
        var cancel = Ui.Btn("Vazgeç");
        ok.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        root.Controls.Add(buttons);
        Controls.Add(root);
        AcceptButton = ok;
        CancelButton = cancel;
    }
}
