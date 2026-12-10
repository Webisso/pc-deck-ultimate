using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace WebiDeck;

/// <summary>Klavye girdisi (kısayol / metin yazma) ve deck butonu eylemleri.</summary>
static class Input
{
    static readonly Dictionary<string, ushort> Keys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ctrl"] = 0x11, ["control"] = 0x11, ["shift"] = 0x10, ["alt"] = 0x12, ["win"] = 0x5B,
        ["enter"] = 0x0D, ["esc"] = 0x1B, ["escape"] = 0x1B, ["tab"] = 0x09, ["space"] = 0x20,
        ["backspace"] = 0x08, ["delete"] = 0x2E, ["del"] = 0x2E, ["insert"] = 0x2D,
        ["home"] = 0x24, ["end"] = 0x23, ["pageup"] = 0x21, ["pagedown"] = 0x22,
        ["up"] = 0x26, ["down"] = 0x28, ["left"] = 0x25, ["right"] = 0x27,
        ["printscreen"] = 0x2C, ["capslock"] = 0x14, ["pause"] = 0x13, ["menu"] = 0x5D,
        ["plus"] = 0xBB, ["minus"] = 0xBD, ["comma"] = 0xBC, ["period"] = 0xBE,
        ["media_play_pause"] = 0xB3, ["media_next"] = 0xB0, ["media_prev"] = 0xB1, ["media_stop"] = 0xB2,
        ["volume_mute"] = 0xAD, ["volume_down"] = 0xAE, ["volume_up"] = 0xAF,
        ["num0"] = 0x60, ["num1"] = 0x61, ["num2"] = 0x62, ["num3"] = 0x63, ["num4"] = 0x64,
        ["num5"] = 0x65, ["num6"] = 0x66, ["num7"] = 0x67, ["num8"] = 0x68, ["num9"] = 0x69,
    };

    static readonly HashSet<ushort> Extended = new()
    {
        0x2E, 0x2D, 0x24, 0x23, 0x21, 0x22, 0x25, 0x26, 0x27, 0x28, 0x5B, 0x5D, 0x2C,
    };

    static ushort Resolve(string k)
    {
        k = k.Trim();
        if (k.Length == 0) return 0;
        if (Keys.TryGetValue(k, out var vk)) return vk;
        if (k.Length >= 2 && (k[0] == 'f' || k[0] == 'F') && int.TryParse(k[1..], out var fn) && fn is >= 1 and <= 24)
            return (ushort)(0x70 + fn - 1);
        if (k.Length == 1)
        {
            char c = char.ToUpperInvariant(k[0]);
            if (c is >= 'A' and <= 'Z' or >= '0' and <= '9') return c;
            short r = VkKeyScan(k[0]);
            if (r != -1) return (ushort)(r & 0xFF);
        }
        return 0;
    }

    /// <summary>"ctrl+shift+s" biçimindeki kombinasyonu basar.</summary>
    public static void Hotkey(string combo)
    {
        var vks = combo.Split('+', StringSplitOptions.RemoveEmptyEntries).Select(Resolve).Where(v => v != 0).ToList();
        if (vks.Count == 0) return;
        var inputs = new List<INPUT>();
        foreach (var vk in vks) inputs.Add(Key(vk, false));
        for (int i = vks.Count - 1; i >= 0; i--) inputs.Add(Key(vks[i], true));
        SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
    }

    public static void TypeText(string text)
    {
        var inputs = new List<INPUT>();
        foreach (char ch in text.Replace("\r\n", "\n"))
        {
            if (ch == '\n') { inputs.Add(Key(0x0D, false)); inputs.Add(Key(0x0D, true)); continue; }
            inputs.Add(Unicode(ch, false));
            inputs.Add(Unicode(ch, true));
        }
        // Bazı uygulamalar çok büyük tek seferlik girdiyi düşürür; parça parça gönder.
        for (int i = 0; i < inputs.Count; i += 40)
        {
            var chunk = inputs.Skip(i).Take(40).ToArray();
            SendInput((uint)chunk.Length, chunk, Marshal.SizeOf<INPUT>());
            Thread.Sleep(5);
        }
    }

    static INPUT Key(ushort vk, bool up)
    {
        uint flags = 0;
        if (up) flags |= 0x0002;
        if (Extended.Contains(vk)) flags |= 0x0001;
        return new INPUT
        {
            type = 1,
            U = new InputUnion { ki = new KEYBDINPUT { wVk = vk, wScan = (ushort)MapVirtualKey(vk, 0), dwFlags = flags } },
        };
    }

    static INPUT Unicode(char c, bool up) => new()
    {
        type = 1,
        U = new InputUnion { ki = new KEYBDINPUT { wVk = 0, wScan = c, dwFlags = 0x0004 | (up ? 0x0002u : 0u) } },
    };

    /// <summary>Telefondan gelen deck eylemini çalıştırır.</summary>
    public static void RunAction(JsonElement a, MediaService media)
    {
        string type = Str(a, "type"), p = Str(a, "a"), q = Str(a, "b");
        try
        {
            switch (type)
            {
                case "hotkey": Hotkey(p); break;
                case "text": TypeText(p); break;
                case "open":
                case "web":
                    if (p.Length == 0) break;
                    if (type == "web" && !p.Contains("://")) p = "https://" + p;
                    if (p.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
                        Process.Start(new ProcessStartInfo("explorer.exe", p) { UseShellExecute = true });
                    else
                        Process.Start(new ProcessStartInfo(p, q) { UseShellExecute = true });
                    break;
                case "cmd":
                    if (p.Length == 0) break;
                    Process.Start(new ProcessStartInfo("cmd.exe", "/c " + p) { UseShellExecute = false, CreateNoWindow = true });
                    break;
                case "media":
                    switch (p)
                    {
                        case "volup": Hotkey("volume_up"); break;
                        case "voldown": Hotkey("volume_down"); break;
                        case "mute": Hotkey("volume_mute"); break;
                        default: _ = media.Command(p); break;
                    }
                    break;
                case "system":
                    switch (p)
                    {
                        case "lock": LockWorkStation(); break;
                        case "sleep": SetSuspendState(false, false, false); break;
                        case "monitoroff": PostMessage((IntPtr)0xFFFF, 0x0112, (IntPtr)0xF170, (IntPtr)2); break;
                    }
                    break;
            }
        }
        catch (Exception e) { Log.Write($"action {type}: {e.Message}"); }
    }

    static string Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    [StructLayout(LayoutKind.Sequential)]
    struct INPUT { public uint type; public InputUnion U; }

    [StructLayout(LayoutKind.Explicit)]
    struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }

    [StructLayout(LayoutKind.Sequential)]
    struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern short VkKeyScan(char ch);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);
    [DllImport("user32.dll")] static extern bool LockWorkStation();
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr w, IntPtr l);
    [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool force, bool wakeupEventsDisabled);
}
