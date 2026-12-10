using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WebiDeck;

/// <summary>
/// PC ile telefon arasında eşitlenen belgeler: "deck" (profiller), "sounds" (soundpad listesi) ve "layout" (telefonun ekran düzeni).
/// Belgeler telefonun kaydettiği JSON biçimiyle aynen saklanır; kim değiştirirse diğer tarafa yayınlanır.
/// </summary>
sealed class SyncStore
{
    public static readonly string[] Kinds = { "deck", "sounds", "layout" };

    readonly object _gate = new();
    readonly Dictionary<string, string?> _docs = new();

    /// <summary>Tür ve değişikliği yapan (bir <see cref="Client"/>, bir pencere ya da null).</summary>
    public event Action<string, object?>? Changed;

    public SyncStore()
    {
        foreach (var k in Kinds)
        {
            try { _docs[k] = File.Exists(PathOf(k)) ? File.ReadAllText(PathOf(k)) : null; }
            catch { _docs[k] = null; }
        }
        // Düzenin ana kopyası PC'dedir: ilk çalıştırmada varsayılan düzen yazılır.
        if (string.IsNullOrWhiteSpace(_docs["layout"]))
        {
            _docs["layout"] = Layouts.Default().ToJsonString();
            try { File.WriteAllText(PathOf("layout"), _docs["layout"]); } catch { }
        }
    }

    static string PathOf(string kind) => Path.Combine(Config.Dir, kind + ".json");

    public string? Get(string kind)
    {
        lock (_gate) return _docs.GetValueOrDefault(kind);
    }

    public void Set(string kind, string json, object? source)
    {
        if (!Kinds.Contains(kind)) return;
        try { using var _ = JsonDocument.Parse(json); }
        catch { return; }
        lock (_gate)
        {
            if (_docs.GetValueOrDefault(kind) == json) return;
            _docs[kind] = json;
            try { File.WriteAllText(PathOf(kind), json); }
            catch (Exception e) { Log.Write("sync save: " + e.Message); }
        }
        Changed?.Invoke(kind, source);
    }
}

/// <summary>JsonNode üzerinde hataya dayanıklı okuma kısayolları.</summary>
static class JX
{
    public static string Str(this JsonNode? n, string key, string def = "")
    {
        try { return n?[key]?.GetValue<string>() ?? def; } catch { return def; }
    }

    public static double Dbl(this JsonNode? n, string key, double def = 0)
    {
        try
        {
            var v = n?[key];
            return v == null ? def : double.Parse(v.ToJsonString(), CultureInfo.InvariantCulture);
        }
        catch { return def; }
    }

    public static int Int(this JsonNode? n, string key, int def = 0) => (int)Math.Round(n.Dbl(key, def));
}
