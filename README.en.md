# Nuvra Dock

[Português](README.md) | **English**

> **Turn any Android smartphone or tablet into an interactive Smart Desk Panel & Stream Deck for Windows, macOS (Apple Silicon, Intel & Hackintosh), and Linux.**  
> **100% local execution** over USB/ADB or your local Wi-Fi network — no cloud, no account, no subscriptions.

![Nuvra Dock Demo](docs/screenshots/demo.gif)

---

## Features

- **Modular Home Screen:** Customizable clock styles and layouts, local weather, and severe weather alerts.
- **Universal Stream Deck:** Launch PC apps, websites, scripts, and shortcuts with automatically extracted native icons.
- **Media & System Volume:** Playback controls, album art, progress bar, and native system volume (SMTC / CoreAudio / PipeWire).
- **Pomodoro & Focus:** Persistent focus/break timer with daily session stats.
- **Live Hardware Telemetry:** Real-time CPU, RAM, GPU (load, temperature, VRAM, watts, clock), storage, and network latency.
- **Calendar & RSS Feeds:** Upcoming `.ics` events and live RSS news feeds.
- **Pure StandBy:** OLED night mode with real screen dimming, working even when the PC is off.
- **Nuvra Dock Studio:** Local web control center (`http://127.0.0.1:8765/`) with live theme preview, custom CSS, and adjustable wallpaper framing.

---

## Platform Support

| Platform | Architectures | Native Capabilities |
| :--- | :--- | :--- |
| **Windows 10 / 11** | `win-x64` | System Tray, SMTC Media, CoreAudio/WASAPI, PerformanceCounters, App Discovery, Auto-Start, Auto-ADB + Wi-Fi Fallback |
| **macOS 12+ & Hackintosh** | `osx-arm64`, `osx-x64` | LaunchAgent, Mach CPU & `vm_stat` RAM, Audio/Media (`osascript`), `.app` Icons (`.icns` via `sips`), Lock Sync, Auto-ADB + Wi-Fi Fallback |
| **Linux** | `linux-x64`, `linux-arm64` | Systemd User, `/proc` Telemetry, PipeWire/PulseAudio (`wpctl`/`pactl`), `.desktop` Icons, Auto-ADB + Wi-Fi Fallback |
| **Android 7.0+ (API 24+)** | Any device | Immersive Fullscreen Kiosk, `FLAG_KEEP_SCREEN_ON`, Pure StandBy with Real Dimming, Hybrid USB + Wi-Fi Fallback |

---

## Installation

> **No manual .NET SDK or ADB setup required.** Release packages are self-contained, embed `NuvraDock.apk`, and configure ADB automatically when needed.

### Option A — Quick One-Line Installer

**Windows 10 / 11 (PowerShell):**
```powershell
irm https://raw.githubusercontent.com/GermanoRoberto/phonedesk/main/install.ps1 | iex
```

**macOS & Linux:**
```bash
curl -fsSL https://raw.githubusercontent.com/GermanoRoberto/phonedesk/main/install.sh | bash
```

### Option B — Manual Setup & Verification (Without Auto-Installer)

1. Download your platform archive and `SHA256SUMS-1.0.5.txt` from **[Releases](https://github.com/GermanoRoberto/phonedesk/releases/latest)**.
2. Verify the SHA-256 checksum before extracting:
   - **Windows (PowerShell):** `Get-FileHash .\NuvraDockAgent-*-win-x64.zip -Algorithm SHA256`
   - **macOS:** `shasum -a 256 NuvraDockAgent-*.tar.gz`
   - **Linux:** `sha256sum NuvraDockAgent-*.tar.gz`
3. **Extract and run for your OS:**
   - **Windows 10 / 11:**
     1. Extract the `.zip` into `%LOCALAPPDATA%\NuvraDock\app`.
     2. Run `NuvraDockAgent.exe` (it runs in the system tray and opens Studio).
     3. Allow **Private Networks** if Windows Firewall prompts.
   - **macOS (Apple Silicon, Intel & Hackintosh):**
     ```bash
     mkdir -p "$HOME/Library/Application Support/NuvraDock/app"
     tar -xzf NuvraDockAgent-*-osx-*.tar.gz -C "$HOME/Library/Application Support/NuvraDock/app"
     xattr -dr com.apple.quarantine "$HOME/Library/Application Support/NuvraDock/app"
     chmod +x "$HOME/Library/Application Support/NuvraDock/app/NuvraDockAgent"
     "$HOME/Library/Application Support/NuvraDock/app/NuvraDockAgent"
     ```
   - **Linux (`x64` / `ARM64`):**
     ```bash
     mkdir -p "$HOME/.local/share/nuvradock/app"
     tar -xzf NuvraDockAgent-*-linux-*.tar.gz -C "$HOME/.local/share/nuvradock/app"
     chmod +x "$HOME/.local/share/nuvradock/app/NuvraDockAgent"
     "$HOME/.local/share/nuvradock/app/NuvraDockAgent"
     ```
4. **Connect your Android device manually (USB or cable-free):**
   - **Via USB:** enable *USB Debugging* on Android and plug it in; the agent installs `NuvraDock.apk` automatically.
   - **Without USB (QR Code):** install `NuvraDock-*.apk` manually on your phone, open `http://127.0.0.1:8765/` on your PC, go to **General › Wi-Fi & Tailscale**, enable Wi-Fi, click **Pair a phone over Wi-Fi**, and scan the QR code.

*Linux optional media dependency:* install `playerctl` (`sudo apt install -y playerctl` / `dnf` / `pacman`). On Linux ARM64, also install `adb` from your distro package manager.

---

## Connecting Your Android Device

1. **Enable USB Debugging (one-time setup):**
   - **Settings › About phone › Software information** → tap **Build number** 7 times.
   - **Settings › Developer options** → enable **USB Debugging**.
2. Connect a data USB cable and tap **Allow** on the USB debugging prompt.
3. `NuvraDockAgent` automatically installs **Nuvra Dock (`com.nuvradock.app`)**, sets up the USB tunnel, and configures Wi-Fi fallback.
4. Open **`http://127.0.0.1:8765/`** on your PC to customize themes, clocks, shortcuts, weather, and Wi-Fi pairing.

---

## Security & Attack Surface

Nuvra Dock is built for **local-only operation**, isolating PC configuration from the network:

- **Studio (`127.0.0.1:8765`):** binds **exclusively to loopback (`127.0.0.1`)**, validates `Host` headers against DNS rebinding, and enforces same-origin `Origin` / `Sec-Fetch-*` checks against CSRF.
- **USB Tunnel (`UsbLink`):** uses TLS with certificate pinning and an app-specific key exchanged over ADB.
- **Wi-Fi TLS & LAN Web (`8770`):** paired Wi-Fi connections use TLS + a secret token; the optional LAN HTTP port (`8770`) only accepts private LAN IPs, blocks `/settings` routes, and enforces `Bearer` token authentication on `/api/*` when enabled.
- **Wi-Fi ADB Notice:** ADB over TCP/IP keeps network debugging active on your phone while enabled. If you prefer not to keep network ADB open, use **QR Code Wi-Fi TLS Pairing** in Studio (`General › Wi-Fi`) and turn off USB/Wireless Debugging in Android Developer Options once the app is installed.

See [SECURITY.md](SECURITY.md) for details and [CHANGELOG.md](CHANGELOG.md) for release notes.

---

## License

MIT License. Originally based on the open-source [PhoneBox](https://github.com/ersinkoc/phonebox) architecture, expanded and restructured as **Nuvra Dock**. See [THIRD-PARTY-NOTICES.txt](agent/NuvraDock.Agent/THIRD-PARTY-NOTICES.txt).
