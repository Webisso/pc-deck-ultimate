using System.Diagnostics;

namespace WebiDeck;

/// <summary>
/// USB bağlantısı: telefon takıldığında "adb reverse" ile telefonun 127.0.0.1:port adresini
/// PC'deki sunucuya yönlendirir. Böylece Wi-Fi olmadan kablo üzerinden çalışır.
/// </summary>
sealed class AdbBridge
{
    readonly Config _cfg;
    public string? AdbPath { get; private set; }
    public int Devices { get; private set; }
    public string Status { get; private set; } = "adb aranıyor…";

    public AdbBridge(Config cfg) => _cfg = cfg;

    public void Start() => Task.Run(Loop);

    async Task Loop()
    {
        AdbPath = Find();
        if (AdbPath == null)
        {
            Status = "adb bulunamadı (USB için Android platform-tools gerekli)";
            Log.Write("adb not found");
            return;
        }
        Log.Write("adb: " + AdbPath);
        while (true)
        {
            try
            {
                await Refresh();
                // Cihaz tak/çıkar olaylarını bekle; her değişiklikte yönlendirmeyi yenile.
                var psi = new ProcessStartInfo(AdbPath, "track-devices")
                { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
                using var p = Process.Start(psi)!;
                var buf = new char[512];
                while (await p.StandardOutput.ReadAsync(buf, 0, buf.Length) > 0)
                {
                    await Task.Delay(400);
                    await Refresh();
                }
            }
            catch (Exception e) { Log.Write("adb loop: " + e.Message); }
            await Task.Delay(8000);
        }
    }

    async Task Refresh()
    {
        var output = await Run("devices");
        int ok = 0, unauthorized = 0;
        foreach (var line in output.Split('\n').Skip(1))
        {
            var parts = line.Trim().Split('\t', ' ').Where(s => s.Length > 0).ToArray();
            if (parts.Length < 2) continue;
            if (parts[1] == "device")
            {
                await Run($"-s {parts[0]} reverse tcp:{_cfg.Port} tcp:{_cfg.Port}");
                ok++;
            }
            else if (parts[1] == "unauthorized") unauthorized++;
        }
        Devices = ok;
        Status = ok > 0 ? $"USB köprüsü etkin ({ok} cihaz)"
            : unauthorized > 0 ? "Telefonda USB hata ayıklama iznini onaylayın"
            : "USB ile bağlı telefon yok";
    }

    async Task<string> Run(string args)
    {
        var psi = new ProcessStartInfo(AdbPath!, args)
        { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        using var p = Process.Start(psi)!;
        var outTask = p.StandardOutput.ReadToEndAsync();
        _ = p.StandardError.ReadToEndAsync();
        using var cts = new CancellationTokenSource(15000);
        try { await p.WaitForExitAsync(cts.Token); } catch { try { p.Kill(); } catch { } }
        return await outTask;
    }

    string? Find()
    {
        var candidates = new List<string?>
        {
            _cfg.AdbPath,
            Path.Combine(AppContext.BaseDirectory, "adb.exe"),
            Path.Combine(AppContext.BaseDirectory, "platform-tools", "adb.exe"),
        };
        foreach (var env in new[] { "ANDROID_HOME", "ANDROID_SDK_ROOT" })
        {
            var v = Environment.GetEnvironmentVariable(env);
            if (!string.IsNullOrEmpty(v)) candidates.Add(Path.Combine(v, "platform-tools", "adb.exe"));
        }
        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Android", "Sdk", "platform-tools", "adb.exe"));
        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Android", "android-sdk", "platform-tools", "adb.exe"));
        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Android", "android-sdk", "platform-tools", "adb.exe"));
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            if (dir.Trim().Length > 0) candidates.Add(Path.Combine(dir.Trim(), "adb.exe"));
        foreach (var c in candidates)
        {
            try { if (!string.IsNullOrEmpty(c) && File.Exists(c)) return c; } catch { }
        }
        return null;
    }
}
