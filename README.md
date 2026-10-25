# EVE MultiPreview

A Windows tool for EVE Online multiboxers. Shows live thumbnails of all your running EVE clients so you can keep an eye on everything and quickly switch between characters with a click or a hotkey.

Built in C# / WPF using the DWM Thumbnail API for efficient, native live previews.

This project is a ground-up rewrite inspired by [EVE-O Preview](https://github.com/Phrynohyas/eve-o-preview) and [EVE-X-Preview](https://github.com/g0nzo83/EVE-X-Preview). Thanks to both projects for paving the way.

**On Linux?** See the [Linux companion](#linux-companion-cachyos--arch-steam-proton): alerts, sounds and stats from your Proton EVE clients.

---

## What It Does

- **Live thumbnails** of every running EVE client
- **Click a thumbnail** to bring that client to the front
- **Hotkeys** to switch clients without touching the mouse (keyboard and mouse buttons both work)
- **Multiple profiles** so you can swap between setups quickly
- **Profile cycling hotkeys** — assign hotkeys to cycle forward/backward through profiles
- **Thumbnail grouping** — organize characters into named groups with custom border colors
- **Attack alerts** — thumbnail flashes red when a character takes incoming fire
- **Alert events panel** — per-event toggles for attack, warp scramble, decloak, fleet invite, convo request, system change
- **Severity tier system** — Critical/Warning/Info tiers with custom colors, cooldowns, and tray notifications
- **PVE Mode** — filter NPC/rat damage to only alert on player attacks
- **Not logged in indicator** — visual marker (text overlay, border color, dim, or none) for clients at character select
- **Character select cycling** — hotkey to cycle focus through clients at the character select screen
- **Per-event alert sounds** — assign custom WAV/MP3 files with master volume control
- **Session timer** — shows how long each character has been logged in
- **System name overlay** — displays the current solar system on each thumbnail
- **Stats overlay** — real-time DPS, Logi, Mining, and Ratting stat tracking per character in standalone overlay windows
- **Click-through mode** — make thumbnails transparent to mouse clicks with a hotkey
- **Hide/Show thumbnails toggle** — hotkey or tray menu toggle to instantly hide/show all thumbnails
- **Secondary thumbnails (PiP)** — add a second independent live preview for any character with separate size, position, and opacity
- **Click-to-capture hotkeys** — click a hotkey field and press a key combo to assign it
- **Auto-save positions** — thumbnail positions persist automatically after dragging
- **Client position save/restore** — save and restore EVE client window positions
- **FPS limiter** — built-in RTSS profile integration for capping background client FPS
- **Multi-monitor support** — choose which monitor thumbnails appear on
- **First-run setup wizard** — quick guided setup for new users
- **Context-sensitive help** — built-in help panel in settings that updates based on active tab
- **Live clocks** — local time and EVE time (UTC) in the settings header
- **Single-instance enforcement** — prevents running multiple copies
- **Customizable everything** — colors, borders, text, fonts, sizes, opacity, positions

## What It Doesn't Do

- No input broadcasting (sending keys to multiple clients at once)
- No sending individual inputs to background clients
- No game memory reading or client manipulation of any kind

EVE MultiPreview doesn't interact with the game directly. It manages windows using the standard Windows DWM Thumbnail API. Use at your own risk, but it follows the same approach that's been around for years.

---

## Getting Started

1. Download `EVE MultiPreview.exe`
2. Run it — a config file will be created automatically
3. Right-click the tray icon to open settings
4. Set up a profile and configure your hotkeys

If you're migrating from the AHK version or EVE-X-Preview, drop the exe in the same folder as your old config and it'll offer to migrate your settings.

**Windows SmartScreen:** On first run, Windows may show a "Windows protected your PC" warning since the exe isn't code-signed. Click **"More info"** → **"Run anyway"**. This is normal for community-built tools.

---

## Linux Companion (CachyOS / Arch, Steam Proton)

**Version 0.1.0.** A separate Linux app that brings EVE MultiPreview's log-based features to EVE clients running under Steam Proton (or Lutris, Bottles, plain Wine). It reads the same game and chat logs with the same parser as the Windows app.

**What it does**
- **Alerts** for attack, warp scramble/disruption, decloak, fleet invite, convo request, fleet warp, regroup, system change and the mining events, with the same per-event toggles, PvE mode and per-severity cooldowns as the Windows app
- **Desktop notifications** through KDE Plasma's (or any freedesktop) notification service, per severity
- **Alert sounds** through PipeWire (`pw-play`), PulseAudio (`paplay`) or ALSA, with per-event sound files; events without a file fall back to the desktop sound theme (critical and warning only)
- **Alert history** with a pause switch and a *Send test alert* button to check your sound and notification setup
- **Characters table** with each character's current system, damage in/out, reps, mining rate, session bounties and alert count
- **Finds your logs automatically** in `steamapps/compatdata/8500` (native, Flatpak and Snap Steam, every Steam library), `~/.wine`, `~/Games/*` (Lutris) and Bottles prefixes
- **Tray icon**, start on login, single instance (launching it again shows the running window)

**What it doesn't do:** no thumbnails and no client switching or hotkeys. Run it alongside a Linux thumbnail tool such as [EVE Preview Manager](https://developers.eveonline.com/docs/community/eve-preview-manager/). Like the Windows app, it never touches the game: it only reads log files.

**Install (CachyOS / Arch)**
```bash
git clone https://github.com/microplasticsenjoyer/EVE-MultiPreview.git
cd EVE-MultiPreview/packaging/arch
makepkg -si
```
This builds from source with `dotnet-sdk-8.0`, runs the tests and installs `eve-multipreview` (app in `/opt/eve-multipreview`, menu entry under Games). Start it from the application menu or run `eve-multipreview`.

**Run without installing**
```bash
sudo pacman -S dotnet-sdk-8.0
dotnet run --project Linux -c Release
```

**Good to know**
- System names come from the Local chat log, so keep EVE's *Log Chat to File* option on.
- Settings live in `~/.config/eve-multipreview/`. `EVE MultiPreview.json` uses the same format as the Windows app; `linux.json` holds the Linux-only options (log folder override, theme sounds, close to tray).
- Plasma keeps *critical* notifications (attack, scram, decloak) on screen until you dismiss them. Change that per app in System Settings → Notifications → Applications → EVE MultiPreview.
- If your logs aren't found, pick the folder that contains `Gamelogs` and `Chatlogs` in Settings → EVE logs folder.
- Characters appear once their client writes to its logs (log in, jump, undock).

---

## Building from Source

**Prerequisites:**
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (or later)

**Clone and build:**
```bash
git clone https://github.com/your-repo/EveMultiPreview.git
cd EveMultiPreview
```

**Self-contained single-file** (recommended — no runtime install needed for end users):
```bash
dotnet publish -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true -o ./bin/Publish
```
Output: `bin/Publish/EVE MultiPreview.exe` — one file, runs anywhere, no dependencies.

**Framework-dependent** (smaller output, requires .NET 8 Desktop Runtime on the target machine):
```bash
dotnet publish -c Release -r win-x64 --self-contained false -o ./bin/Publish
```

**Linux companion** (self-contained, no .NET needed on the target machine):
```bash
dotnet publish Linux/EveMultiPreview.Linux.csproj -c Release -r linux-x64 --self-contained true -o ./publish-linux
```

**Tests** (log parsing, Proton path discovery, settings round-trip; run on Linux or Windows), plus headless UI tests for the Linux companion (no display needed):
```bash
dotnet test tests/EveMultiPreview.Core.Tests
dotnet test tests/EveMultiPreview.Linux.Tests
```

**Project layout**

| Folder | What it is |
| --- | --- |
| *(repo root)* | The Windows app (WPF). Unchanged layout, builds exactly as before. |
| `Core/` | Cross-platform library. It links the Windows-free source files (log monitor, alert patterns, stats, settings model) where they already live instead of moving them, so upstream changes merge cleanly. WPF-only lines inside those files are fenced with `#if WINDOWS`. |
| `Linux/` | The Linux companion (Avalonia UI). |
| `tests/` | xUnit tests for `Core/` and headless UI tests for `Linux/`. |
| `packaging/` | Arch `PKGBUILD` and the Linux desktop entry. |

The Windows project can also be compiled on Linux to check it still builds: `dotnet build EveMultiPreview.csproj -p:EnableWindowsTargeting=true`.

---

## Controls

| Action | How |
| --- | --- |
| Switch to a client | Left-click its thumbnail |
| Minimize a client | Ctrl + click its thumbnail (changeable in Settings → Thumbnails) |
| Exclude a client from cycling | Shift + click its thumbnail (changeable in Settings → Thumbnails) |
| Close (end) a client | Right-click its thumbnail → Close client |
| Move a thumbnail | Right-click drag |
| Move all thumbnails | Ctrl + right-click drag |
| Resize all thumbnails | Hold both mouse buttons and drag |
| Resize one thumbnail | Ctrl + both mouse buttons and drag |

---

## Credits

**EVE-O Preview** — [Phrynohyas](https://github.com/Phrynohyas/eve-o-preview). Licensed under MIT.

**EVE-X-Preview** — [g0nzo83](https://github.com/g0nzo83) (John Xer in EVE Online). Licensed under MIT.

EVE MultiPreview builds on their work with a full C#/WPF rewrite and additional features.

---

## License

MIT — see [LICENSE](LICENSE) for details.
