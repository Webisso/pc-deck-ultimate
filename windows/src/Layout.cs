using System.Text.Json.Nodes;

namespace WebiDeck;

/// <summary>
/// Telefonun ekran düzeni ("layout" belgesi): dock'taki sayfalar ve widget sayfalarının içerikleri.
/// PC'de düzenlenir, telefona eşitlenir. Biçim telefondaki LayoutStore.kt ile aynıdır:
/// { v, pages:[ { id, name, type, icon, color, cols, rows, slides:[ { id, widgets:[ { id, type, style, x, y, w, h, text } ] } ] } ] }
/// </summary>
static class Layouts
{
    /// <summary>Sayfa türleri: widget sayfası ya da hazır tam sayfalar.</summary>
    public static readonly (string id, string name, string icon, int color)[] PageTypes =
    {
        ("widgets", "Widget sayfası", "dashboard", 1),
        ("audio", "Ses", "music", 6),
        ("deck", "Deck", "apps", 0),
        ("soundpad", "Soundpad", "equalizer", 2),
        ("procs", "İşlemler", "memory", 4),
    };

    public sealed record WidgetType(string Id, string Name, string Icon, int Color, int W, int H, (string id, string name)[] Styles);

    // Widgets'tan önce tanımlanmalı: statik alanlar yazıldıkları sırayla kurulur.
    static readonly (string id, string name)[] Metric = { ("card", "Kart"), ("ring", "Halka"), ("graph", "Grafik"), ("bar", "Çubuk") };

    /// <summary>Widget türleri, varsayılan boyutları (12×8 ızgaraya göre) ve görünümleri.</summary>
    public static readonly WidgetType[] Widgets =
    {
        new("clock", "Saat", "timer", 8, 4, 3, new[] { ("digital", "Dijital"), ("big", "Büyük + tarih"), ("analog", "Analog") }),
        new("cpu", "İşlemci", "memory", 0, 4, 4, Metric),
        new("gpu", "Ekran kartı", "monitor", 1, 4, 4, Metric),
        new("ram", "Bellek", "layers", 4, 4, 4, Metric),
        new("net", "Ağ", "wifi", 5, 6, 4, new[] { ("card", "Kart"), ("graph", "Grafik") }),
        new("disk", "Depolama", "storage", 2, 6, 4, new[] { ("list", "Liste"), ("ring", "Halkalar") }),
        new("weather", "Hava durumu", "public", 5, 4, 4, new[] { ("now", "Şu an"), ("hourly", "Saatlik"), ("daily", "Günlük") }),
        new("media", "Şu an çalan", "music", 6, 6, 3, new[] { ("card", "Kart") }),
        new("volume", "Ses düzeyi", "volume_up", 9, 6, 2, new[] { ("slider", "Kaydırıcı") }),
        new("procs", "İşlemler", "dashboard", 4, 6, 4, new[] { ("cpu", "İşlemciye göre"), ("ram", "Belleğe göre") }),
        new("sysinfo", "Sistem bilgisi", "desktop", 9, 4, 2, new[] { ("card", "Kart") }),
        new("note", "Not", "note", 7, 4, 2, new[] { ("card", "Kart") }),
        new("display", "Çözünürlük", "monitor", 8, 4, 4, new[] { ("list", "Liste"), ("button", "Tek dokunuş") }),
    };

    public static WidgetType? Widget(string id) => Widgets.FirstOrDefault(w => w.Id == id);

    public static string NewId() => Guid.NewGuid().ToString("N")[..10];

    public static JsonObject NewWidget(string type, int x, int y, int? w = null, int? h = null, string? style = null)
    {
        var t = Widget(type)!;
        return new JsonObject
        {
            ["id"] = NewId(), ["type"] = type, ["style"] = style ?? t.Styles[0].id,
            ["x"] = x, ["y"] = y, ["w"] = w ?? t.W, ["h"] = h ?? t.H,
        };
    }

    public static JsonObject NewSlide(params JsonObject[] widgets)
    {
        var arr = new JsonArray();
        foreach (var w in widgets) arr.Add(w);
        return new JsonObject { ["id"] = NewId(), ["widgets"] = arr };
    }

    public static JsonObject NewPage(string type, string? name = null)
    {
        var t = PageTypes.First(p => p.id == type);
        var page = new JsonObject { ["id"] = NewId(), ["name"] = name ?? t.name, ["type"] = type, ["icon"] = t.icon, ["color"] = t.color };
        if (type == "widgets")
        {
            page["cols"] = 12;
            page["rows"] = 8;
            page["slides"] = new JsonArray { NewSlide() };
        }
        return page;
    }

    /// <summary>İlk kurulumdaki düzen: eski dört sayfa + İşlemler; Sistem sayfasında ikinci bir slayt.</summary>
    public static JsonObject Default()
    {
        var system = NewPage("widgets", "Sistem");
        system["icon"] = "speed";
        system["slides"] = new JsonArray
        {
            NewSlide(
                NewWidget("cpu", 0, 0), NewWidget("gpu", 4, 0), NewWidget("ram", 8, 0),
                NewWidget("net", 0, 4), NewWidget("disk", 6, 4)),
            NewSlide(
                NewWidget("clock", 0, 0, 5, 4, "big"), NewWidget("weather", 5, 0, 7, 4, "hourly"),
                NewWidget("procs", 0, 4, 7, 4), NewWidget("media", 7, 4, 5, 2), NewWidget("volume", 7, 6, 5, 2)),
        };
        return new JsonObject
        {
            ["v"] = 1,
            ["pages"] = new JsonArray { system, NewPage("audio"), NewPage("deck"), NewPage("soundpad"), NewPage("procs") },
        };
    }

    /// <summary>Belgeyi okur; bozuksa ya da hiç sayfası yoksa varsayılanı döndürür.</summary>
    public static JsonObject Parse(string? json)
    {
        try
        {
            if (JsonNode.Parse(json ?? "") is JsonObject o && o["pages"] is JsonArray { Count: > 0 }) return o;
        }
        catch { }
        return Default();
    }
}
