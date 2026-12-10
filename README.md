# PC Deck

**English** · [Türkçe](README.tr.md)

Turn an Android phone into a control surface for your Windows PC: live system stats, a full audio mixer with media controls, a customizable shortcut deck, and a soundpad — over USB or Wi-Fi, in a dark, CarPlay-inspired interface.

Open source under the [MIT License](LICENSE) · Made by [Webisso LLC](https://webisso.com)

![System page in landscape](docs/screenshots/system-landscape.png)

> The app's interface is currently in Turkish. The screenshots below show it as it ships.

## Contents

- [Features](#features)
- [How it works](#how-it-works)
- [Requirements](#requirements)
- [Getting started](#getting-started)
- [Connecting](#connecting)
- [Using the deck](#using-the-deck)
- [Using the soundpad](#using-the-soundpad)
- [Managing from the PC](#managing-from-the-pc)
- [Building from source](#building-from-source)
- [Project layout](#project-layout)
- [Protocol](#protocol)
- [Security](#security)
- [Troubleshooting](#troubleshooting)
- [Known limitations](#known-limitations)
- [Roadmap](#roadmap)
- [About Webisso](#about-webisso)
- [License](#license)

## Features

The app has four pages. Swipe between them, or tap the icons in the dock (on the left in landscape, at the bottom in portrait). The dock also shows the time and the connection state.

### 1. System

Live readings, refreshed every second, each with a history graph:

- **CPU** — usage, model, thread count
- **GPU** — usage, VRAM used/total, temperature
- **Memory** — used, total, free
- **Network** — download and upload speed, adapter name, local IP
- **Storage** — free space per drive, disk read/write speed

<p>
  <img src="docs/screenshots/system-portrait.png" width="260" alt="System page in portrait">
</p>

### 2. Audio

![Audio page in landscape](docs/screenshots/audio-landscape.png)

- **Now playing** — cover art, title, artist, progress, and previous / play-pause / next for whatever Windows reports as the current media session (Spotify, a browser tab, etc.)
- **Output and input devices** — tap the device name to switch the default speaker or microphone
- **Master and microphone volume** — thick, Control-Center-style sliders with mute buttons
- **Per-app mixer** — every app that is playing audio gets its own slider and mute button, shown with the app's real icon

<p>
  <img src="docs/screenshots/audio-portrait.png" width="260" alt="Audio page in portrait">
</p>

### 3. Deck

A Stream-Deck-style grid of buttons that you design yourself.

![Deck page in landscape](docs/screenshots/deck-landscape.png)

- **Profiles** — as many as you like, each with its own grid
- **Grid size** — 1–6 rows by 1–8 columns per profile
- **Eight action types** — keyboard shortcut, launch app, open website, media key, type text, system action, shell command, switch profile
- **Per-button look** — label, one of ~80 symbols or any emoji, ten colours; app buttons use the app's own icon pulled from the PC

<p>
  <img src="docs/screenshots/deck-portrait.png" width="240" alt="Deck page in portrait">
  <img src="docs/screenshots/deck-edit-portrait.png" width="240" alt="Deck in edit mode">
  <img src="docs/screenshots/deck-editor-portrait.png" width="240" alt="Button editor">
</p>

### 4. Soundpad

Tap a pad on the phone and the sound plays on the PC — into a virtual microphone, so the people on your call hear it.

![Soundpad page in landscape](docs/screenshots/soundpad-landscape.png)

- **Pick files from the PC** — the phone browses the PC's drives and folders; nothing is copied to the phone
- **Per-sound settings** — name, volume, colour
- **Global settings** — overall volume, which device counts as the "microphone", and whether you hear the sound yourself
- **Stop button** — cuts every sound that is playing

<p>
  <img src="docs/screenshots/soundpad-portrait.png" width="260" alt="Soundpad page in portrait">
  <img src="docs/screenshots/soundpad-settings-portrait.png" width="260" alt="Soundpad settings">
</p>

## How it works

There are two programs:

| Part | Folder | Stack | Role |
| --- | --- | --- | --- |
| PC server | `windows/` | C# / .NET 10, WinForms tray app, NAudio | Reads stats, controls audio and media, presses keys, plays sounds |
| Phone app | `android/` | Kotlin, Jetpack Compose, OkHttp | The interface; stores your deck profiles and sound list |

```mermaid
flowchart LR
    subgraph Phone["Android phone"]
        App["PC Deck app"]
    end
    subgraph PC["Windows PC"]
        Server["PCDeck.exe (tray)"]
        Server --> Stats["Performance counters / nvidia-smi"]
        Server --> Audio["Windows audio (WASAPI)"]
        Server --> Media["Media session"]
        Server --> Input["Keyboard / launch / commands"]
    end
    App -- "USB: adb reverse → 127.0.0.1:8765" --> Server
    App -- "Wi-Fi: WebSocket :8765 + PIN" --> Server
    App -. "Wi-Fi discovery: UDP :8766" .-> Server
```

The phone and the PC talk over a single WebSocket carrying small JSON messages. The server pushes stats every second and pushes audio and media state whenever it changes; the phone sends commands.

## Requirements

**PC**

- Windows 10 (version 2004 or later) or Windows 11
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) to run, or the .NET 10 SDK to build
- For USB mode: `adb` (Android platform-tools) installed somewhere on the PC
- For the soundpad's microphone output: a virtual audio cable such as [VB-CABLE](https://vb-audio.com/Cable/) or [Voicemeeter](https://vb-audio.com/Voicemeeter/)

**Phone**

- Android 8.0 (API 26) or later
- For USB mode: USB debugging enabled in Developer options

## Getting started

1. **Build and start the PC server** (see [Building from source](#building-from-source)), then run `PCDeck.exe`. Its **Durum** (Status) page shows the pairing PIN, the PC's Wi-Fi address and the USB status; closing the window keeps it running in the system tray.
2. **Install the app** on the phone with `gradlew installDebug`, or copy over `app-debug.apk`.
3. **Open the app.** With a USB cable attached it connects by itself within a couple of seconds. On Wi-Fi it finds the PC by itself and asks for the PIN once.

Tick **"Windows açılışında başlat"** (start with Windows) in the server window to have it launch into the tray at sign-in.

## Connecting

The app tries, in order: USB, a manually entered address, the last PC it connected to, and any PC it discovers on the network. If the connection drops it keeps retrying.

| | USB | Wi-Fi |
| --- | --- | --- |
| Setup | Plug in the cable, allow USB debugging on the phone | Phone and PC on the same network |
| PIN | Not needed | 6 digits, shown in the server window |
| How | The server runs `adb reverse` so the phone's `127.0.0.1:8765` reaches the PC | The phone broadcasts on UDP 8766, then opens a WebSocket to TCP 8765 |
| Dock icon | USB symbol | Wi-Fi symbol |

Tap the round status icon in the dock to open connection settings, where you can type the PIN or a fixed IP address. Green means connected, orange means searching, red means the PIN is missing or wrong.

The server looks for `adb.exe` next to `PCDeck.exe`, in `ANDROID_HOME` / `ANDROID_SDK_ROOT`, in the usual Android SDK locations, and on `PATH`. To point it somewhere else, set `AdbPath` in the config file.

## Using the deck

Tap **Düzenle** (Edit) to enter edit mode. Tap any cell to create or change a button, use the steppers to change rows and columns, and use the chips to add, rename or delete a profile. Tap **Bitti** (Done) when finished.

| Action | What you enter | What happens on the PC |
| --- | --- | --- |
| Kısayol (Shortcut) | Modifiers + a key, e.g. `ctrl+shift+s` | The key combination is pressed |
| Uygulama (App) | Pick from the PC's Start menu list, or type a path | The app, file or `ms-settings:` link is opened |
| Web | An address, e.g. `youtube.com` | Opens in the default browser |
| Medya (Media) | Play/pause, next, previous, volume up/down, mute | Sent to the current media session |
| Metin (Text) | Any text | Typed into the focused window |
| Sistem (System) | Lock, sleep, turn the display off | The PC does that |
| Komut (Command) | A command line | Run hidden with `cmd /c` |
| Profil (Profile) | Another profile | Switches profile on the phone (nothing is sent to the PC) |

Shrinking the grid hides the buttons that no longer fit rather than deleting them; they come back when you enlarge it.

## Using the soundpad

Windows does not let a program inject audio into a physical microphone, so the soundpad plays into a **virtual audio cable**, and your chat app listens to the other end of that cable.

1. Install VB-CABLE or Voicemeeter on the PC.
2. In the app, open the soundpad page, tap the sliders icon and choose the cable's playback end under **"Mikrofona giden aygıt"** — `CABLE Input` or `Voicemeeter Input`.
3. In Discord, your game, or whatever you use, set the microphone to the cable's recording end — `CABLE Output` or `Voicemeeter Out B1`.
4. To send your own voice down the same path, route your real microphone into the cable too (in Voicemeeter, send the hardware input to B1).

**Your own microphone on the same device.** On the PC app's Soundpad page, open **Ayarlar** (settings) and pick your real microphone under **"Mikrofonum"**. PC Deck then feeds your voice into the cable as well, so the cable's recording end carries both you and the soundpad and you only need to select one microphone in your chat app. If a cable is installed, PC Deck selects it by itself; if none is found, the settings window shows a link to download VB-CABLE.

Leave **"Kendim de duyayım"** on to hear the sound yourself through your default speakers. With no cable selected, sounds simply play through the speakers.

To add a sound, tap **Ses ekle** (or **Düzenle** then **+**), browse to the file on the PC and tap it. Supported formats are whatever Windows Media Foundation can decode: mp3, wav, m4a, aac, wma and flac. Playing a sound stops whatever was playing and starts the new one from the beginning, so sounds never pile up.

## Managing from the PC

You do not need the phone in your hand to set things up. The PC window looks like the phone app — the same wallpaper, dock and tiles — and has three pages, picked from the dock on the left:

![Deck page of the PC app](docs/screenshots/pc-deck.png)

<p align="center">
  <img src="docs/screenshots/pc-soundpad.png" width="520" alt="Soundpad page of the PC app">
  <img src="docs/screenshots/pc-button-editor.png" width="300" alt="Button editor on the PC">
</p>
- **Durum** (Status) — connection state, pairing PIN, Wi-Fi address, USB state and the autostart switch.
- **Deck** — create, rename and delete profiles, change the grid size, and click any cell to edit its button (label, action, icon, colour). Drag a button onto another cell to move it; dropping it on an occupied cell swaps the two. Right-click a button to edit or delete it. Shortcuts can be captured by pressing them, and apps can be picked from the Start menu list or browsed to.
- **Soundpad** — the same pad grid as on the phone: click a pad to play it, drag pads to reorder them, right-click (or switch on **Düzenle**) to edit name, volume and colour. Add sounds with a normal file dialog (several at once). **Ayarlar** opens the settings window: cable device, microphone passthrough, monitoring and master volume.

Everything is kept in sync in both directions:

- A change made on the PC appears on every connected phone immediately, and a change made on a phone appears in the PC window and on the other phones.
- The PC keeps the master copy, so a phone that connects later receives the current profiles and sounds automatically.
- If you edit on the phone while it is disconnected, those edits are sent to the PC the next time it connects.
- **Telefonda göster** (Show on phone) switches the connected phones to that profile, or to the soundpad page.

Edits replace the whole profile set or sound list, and the last one wins — if you change things on the PC and on a disconnected phone at the same time, the phone's version is the one that survives when it reconnects.

## Building from source
**PC server** — needs the .NET 10 SDK:

```powershell
cd windows
dotnet build -c Release
```

The result is `windows\bin\Release\net10.0-windows10.0.19041.0\PCDeck.exe`. Quit the running copy from the tray first, or the build cannot overwrite it.

**Android app** — needs JDK 17 or newer and the Android SDK (platform 35, build-tools 36.0.0):

```powershell
cd android
.\gradlew.bat installDebug
```

Gradle needs to know where the Android SDK is: set the `ANDROID_HOME` environment variable, or create `android/local.properties` containing `sdk.dir=<path to your SDK>`. It runs on the JDK that `JAVA_HOME` points to.

For a release APK, run `.\gradlew.bat assembleRelease`. No release keystore is checked in, so release builds are signed with your local debug key; add your own signing config in `android/app/build.gradle.kts` before publishing to a store.

Prebuilt binaries are on the [Releases](https://github.com/Webisso/pc-deck-ultimate/releases) page.

## Project layout

```
windows/
  PCDeck.csproj
  src/
    Program.cs     tray icon and the main window (status, deck and soundpad tabs)
    DeckPanel.cs   deck page: profiles, grid, drag-and-drop buttons
    SoundPanel.cs  soundpad page: pad grid and the settings window
    Dialogs.cs     button editor, sound editor, app picker
    Ui.cs          shared colours and controls for the PC window
    SyncStore.cs   master copy of profiles and sounds, synced with phones    Server.cs      WebSocket server, message dispatch, broadcast loops, UDP discovery
    Stats.cs       CPU / GPU / RAM / disk / network sampling
    Audio.cs       devices, volumes, per-app sessions, default-device switching
    Media.cs       now-playing info, cover art, transport controls
    Input.cs       key presses, text typing, deck actions
    Shell.cs       app icons and the Start menu app list
    Soundpad.cs    sound playback and the file browser
    AdbBridge.cs   keeps `adb reverse` alive for USB mode
    Config.cs      settings and log file

android/app/src/main/java/com/pcdeck/app/
  MainActivity.kt
  net/DeckClient.kt       connection, discovery, reconnection, all live state
  data/Models.kt          message parsing and formatting helpers
  data/DeckStore.kt       deck profiles (local copy, synced with the PC)
  data/SoundStore.kt      soundpad list (local copy, synced with the PC)
  ui/Root.kt              dock, pager, connection sheet
  ui/StatsScreen.kt       page 1
  ui/AudioScreen.kt       page 2
  ui/DeckScreen.kt        page 3
  ui/DeckEditor.kt        button editor and app picker
  ui/SoundpadScreen.kt    page 4, file browser, soundpad settings
  ui/Components.kt        cards, sliders, gauges, sheets
  ui/Symbols.kt           the symbol set for deck buttons
```

Server settings live in `%APPDATA%\PCDeck\config.json`, the deck profiles in `deck.json`, the sound list in `sounds.json` and the log in `log.txt`, all in the same folder.

## Protocol

Every message is a JSON object whose `t` field names its type. The connection starts with `hello` from the phone and `welcome` or `denied` from the server.

| Direction | `t` | Purpose |
| --- | --- | --- |
| phone → PC | `hello` | Name and PIN |
| PC → phone | `stats` | System readings, once a second |
| PC → phone | `audio` | Devices, volumes and app sessions, on change |
| PC → phone | `media`, `art` | Now-playing info and cover art |
| phone → PC | `vol`, `mute`, `setDevice` | Audio control |
| phone → PC | `media` | Transport command |
| phone → PC | `action` | Run a deck action |
| both | `apps`, `icon` | Start menu list and app icons |
| both | `ls` | List a folder for the file browser |
| phone → PC | `sp_play`, `sp_stop`, `sp_set` | Soundpad playback and settings |
| PC → phone | `sp_cfg`, `sp_err` | Soundpad settings and playback errors |
| PC → phone | `sync` | The full deck profile set or sound list (on connect and on every change) |
| phone → PC | `sync_set` | The phone's edited profile set or sound list |
| PC → phone | `nav` | Show a page, and optionally switch to a profile |

## Security

PC Deck is built for a home network you trust. It can press keys, run commands and read folder listings on the PC, so:

- Wi-Fi connections must present the 6-digit PIN. Use **"PIN'i yenile"** in the server window to replace it.
- USB connections arrive through `adb reverse` on the loopback address and are trusted without a PIN.
- The server refuses any connection that carries a browser `Origin` header, so a web page cannot reach it.
- Traffic is **not encrypted**. Do not expose port 8765 to the internet or use it on a network you do not control.

## Troubleshooting

| Symptom | Things to check |
| --- | --- |
| Stuck on "PC'ye bağlanılıyor…" over USB | Is `PCDeck.exe` running? Is USB debugging allowed on the phone? Does the server window's USB line say the bridge is active? |
| Cannot connect over Wi-Fi | Allow `PCDeck.exe` through Windows Firewall on private networks; check both devices are on the same network; try typing the PC's IP address in connection settings |
| "PIN gerekli" | Enter the PIN from the server window |
| Server says the port could not be opened | Something else is using 8765; change `Port` in the config file |
| No CPU temperature | Expected — see below |
| Soundpad plays but nobody hears it | The chat app's microphone must be the cable's recording end, and a cable device must be selected in soundpad settings |
| The "hear it myself" switch does nothing, or you hear your own voice | The soundpad's device is also Windows' default speaker (common with Voicemeeter), so the soundpad shares a channel with all other PC audio. Make your real speakers or headset the Windows default and keep the virtual device for the soundpad only — in Voicemeeter, turn **B** on and **A** off on the Virtual Input strip. The soundpad settings window shows an orange warning in this situation |
| Discord drops or garbles soundpad sounds | Its noise suppression (Krisp) treats anything that is not speech as noise. In Voice & Video set noise suppression to none, turn off echo cancellation and automatic gain control, and set the input sensitivity by hand |
| A sound will not play | A red error line appears at the top of the soundpad page; the format may not be supported by Windows |
| Build fails with "Unable to establish loopback connection" | Set `TEMP` and `TMP` to a short path without spaces before running Gradle |

## Known limitations

- **CPU temperature** is usually unavailable; Windows does not expose it without a kernel driver. GPU temperature is shown for NVIDIA cards.
- **GPU details** are most complete on NVIDIA (via `nvidia-smi`); other vendors get usage and memory from Windows performance counters.
- **Deck buttons cannot be dragged** to reorder; edit the cell you want instead.
- **Interface language** is Turkish only.
- **ogg / opus** files appear in the file browser but may not play, depending on the codecs installed in Windows.

## Roadmap

PC Deck currently pairs an Android phone with a Windows PC. Planned for future releases:

- **macOS support** — a server for Mac, so the same phone app can control a Mac
- **iOS support** — an iPhone and iPad version of the app

## About Webisso

PC Deck is built and maintained by **Webisso LLC**.

Need a domain for your own project? Get one at [webisso.com](https://webisso.com).

## License

PC Deck is open source software released under the [MIT License](LICENSE).

Copyright © 2026 [Webisso LLC](https://webisso.com)
