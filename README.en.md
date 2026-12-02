# Nuvra Dock

[Português](README.md) | **English**

> **Turn any Android smartphone or tablet into an interactive Smart Desk Panel & Stream Deck for Windows, macOS (Apple Silicon, Intel & Hackintosh), and Linux.**  
> **No proprietary cloud, no account, and no telemetry** — runs directly over USB/ADB or your local Wi-Fi / Tailscale network.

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

1. Download your platform archive and `SHA256SUMS-*.txt` from **[Releases (latest)](https://github.com/GermanoRoberto/phonedesk/releases/latest)**.
2. Verify the SHA-256 checksum before extracting *(checksums protect against corrupted downloads; see [SECURITY.md](SECURITY.md) for verification caveats)*:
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
     > *Why is `xattr -dr com.apple.quarantine` needed?* The open-source binary is not Apple Developer notarized yet, so macOS Gatekeeper quarantines manually downloaded tarballs. Always verify the SHA-256 checksum before clearing quarantine.
   - **Linux (`x64` / `ARM64`):**
     ```bash
     mkdir -p "$HOME/.local/share/nuvradock/app"
     tar -xzf NuvraDockAgent-*-linux-*.tar.gz -C "$HOME/.local/share/nuvradock/app"
     chmod +x "$HOME/.local/share/nuvradock/app/NuvraDockAgent"
     "$HOME/.local/share/nuvradock/app/NuvraDockAgent"
     ```
4. **Connect your Android device manually (USB or cable-free):**
   - **Via USB:** enable *USB Debugging* on Android and plug it in; the agent installs `NuvraDock.apk` automatically.
   - **Without USB (QR Code / Wi-Fi TLS or Tailscale):** install `NuvraDock-*.apk` manually on your phone, open `http://127.0.0.1:8765/` on your PC, go to **General › Wi-Fi & Tailscale**, enable Wi-Fi, click **Pair a phone over Wi-Fi**, and scan the QR code. Works on the same LAN or over **[Tailscale](https://tailscale.com)** (`100.64.0.0/10`) without opening router ports.

*Linux optional media dependency:* install `playerctl` (`sudo apt install -y playerctl` / `dnf` / `pacman`). On Linux ARM64, also install `adb` from your distro package manager.

---

## Updating & Uninstalling

### Updating
Open Studio (`http://127.0.0.1:8765/`) → **General › Updates** and apply the latest release (or re-run your platform installer).

### Full Uninstall
- **Windows:**
  1. Quit `NuvraDockAgent` from the system tray (or `Stop-Process -Name NuvraDockAgent -Force`).
  2. Delete the autostart shortcut `%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\NuvraDock.lnk`.
  3. Delete `%LOCALAPPDATA%\NuvraDock` (binaries/ADB) and `%APPDATA%\NuvraDock` (settings).
- **macOS:**
  ```bash
  launchctl unload "$HOME/Library/LaunchAgents/com.nuvradock.agent.plist" 2>/dev/null || true
  rm -f "$HOME/Library/LaunchAgents/com.nuvradock.agent.plist"
  pkill -f NuvraDockAgent || true
  rm -rf "$HOME/Library/Application Support/NuvraDock"
  ```
- **Linux:**
  ```bash
  systemctl --user disable --now nuvradock.service 2>/dev/null || true
  rm -f "$HOME/.config/systemd/user/nuvradock.service"
  systemctl --user daemon-reload 2>/dev/null || true
  pkill -f NuvraDockAgent || true
  rm -rf "${XDG_DATA_HOME:-$HOME/.local/share}/NuvraDock" "${XDG_CONFIG_HOME:-$HOME/.config}/NuvraDock"
  ```

---

## Connecting Your Android Device

1. **Enable USB Debugging (one-time setup):**
   - **Settings › About phone › Software information** → tap **Build number** 7 times.
   - **Settings › Developer options** → enable **USB Debugging**.
2. Connect a data USB cable and tap **Allow** on the USB debugging prompt.
3. `NuvraDockAgent` automatically installs **Nuvra Dock (`com.nuvradock.app`)** and establishes the USB TLS tunnel.
4. Open **`http://127.0.0.1:8765/`** on your PC to customize themes, clocks, shortcuts, weather, and Wi-Fi TLS pairing (`General › Wi-Fi & Tailscale`).

---

## Security, Privacy & Attack Surface

Nuvra Dock operates **without a proprietary cloud, accounts, or telemetry**, isolating PC configuration from the network:

- **Studio (`127.0.0.1:8765`):** binds **exclusively to loopback (`127.0.0.1`)**, validates `Host` headers against DNS rebinding, and enforces same-origin `Origin` / `Sec-Fetch-*` checks against CSRF.
- **USB Tunnel (`UsbLink`):** uses **HTTPS/TLS with certificate pinning** and an app-specific key exchanged over ADB.
- **Wi-Fi & Tailscale (`8766`, configurable):** recommended wireless mode; uses **HTTPS/TLS with certificate pinning** + secret Bearer token on LAN or over Tailscale (`100.64.0.0/10`).
- **LAN Web Panel (`8770`, HTTP):** **requires a token by default (`webRequireToken: true`)** on `/api/*` (disabling it is at your own risk), accepts only private IPs (RFC1918, link-local, Tailscale, IPv6 ULA), and blocks `/settings`. Binds to `0.0.0.0` by default (including Tailscale/Docker/WSL virtual interfaces) — set `lan.webBindAddress` to pin a single interface. **Note:** port `8770` uses **plain HTTP** (no TLS); for encrypted transport, use USB TLS or Wi-Fi TLS (`8766`).
- **Wi-Fi ADB (`adb tcpip 5555` — opt-in):** **disabled by default (`lan.adbWifiAuto: false`)** because `adb tcpip` exposes Android's debugging port on the local network without TLS (though it still requires an authorized ADB key). Prefer **QR Code Wi-Fi TLS Pairing (`8766`)** for cable-free use.
- **Android App (`com.nuvradock.app`):** hardened WebView with `allowFileAccess(false)`, `allowContentAccess(false)`, and a strict local-origin allowlist.

### Outbound Network Requests (What leaves your machine)
- **Weather & alerts:** `api.met.no` (MET Norway / Yr.no) and `api.open-meteo.com` (`wttr.in` fallback).
- **Calendars & RSS Feeds:** only `.ics` / RSS URLs you explicitly configure.
- **Update checks:** `api.github.com` / `github.com` to check for new releases.
- **Auto-ADB bootstrap (optional):** `dl.google.com` (one-time download of Google's official `platform-tools` if `adb` is missing).

See [SECURITY.md](SECURITY.md) for the full security policy and [CHANGELOG.md](CHANGELOG.md) for release notes.

---

## License

MIT License. Originally based on the open-source [PhoneBox](https://github.com/ersinkoc/phonebox) architecture, expanded and restructured as **Nuvra Dock**. See [THIRD-PARTY-NOTICES.txt](agent/NuvraDock.Agent/THIRD-PARTY-NOTICES.txt).
