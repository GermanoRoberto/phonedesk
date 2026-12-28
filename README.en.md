# Nuvra Dock

[Português](README.md) | **English**

> **Your old Android phone becomes a desk panel for your computer:** clock and weather, Stream Deck style shortcuts, music controls, PC performance, calendar and news.  
> Works with **Windows, macOS and Linux**, over a USB cable or Wi-Fi. **No account, no cloud and no data collection.**

![Nuvra Dock going through its screens](docs/screenshots/demo.gif)

**Current version: Nuvra 1.0** ([what changed](CHANGELOG.md)) · [Download](https://github.com/GermanoRoberto/phonedesk/releases/latest) · [Website](https://phonedesk-site.vercel.app/en/)

> The phone panel is currently in Portuguese. The Studio (settings on the computer) opens in your system language, in 21 languages.

---

## What it does

- **Home:** a big clock (11 styles, 4 layouts), today's weather, your next event and what is playing on the PC, all on one screen.
- **Weather:** a sky that changes with the weather and time of day, the next 10 hours, the next 7 days, feels-like, humidity, wind and UV index.
- **Stream Deck:** big, colorful keys that open programs, websites, folders, keyboard shortcuts and macros on the computer. The program's icon is picked up automatically.
- **Media:** album art, progress bar, play/pause, previous and next track, and the PC volume.
- **Performance:** CPU, memory, GPU (load, temperature, VRAM), disk, network and ping with mini charts. In **Game** mode it shows which game is running (Steam, Epic Games, EA, Ubisoft, GOG, Riot, Battle.net and Xbox/Game Pass) and for how long.
- **Pomodoro:** focus and break cycles with today's count.
- **Calendar and news:** events from your calendar (`.ics`) on a timeline and headlines from your RSS feeds.
- **StandBy:** with the PC off or at night it turns into a dark, quiet clock, made for OLED screens.
- **Studio:** the settings hub in your computer's browser (`http://127.0.0.1:8765/`), with a live phone preview.
- **28 themes** with their own identity, a vibrant colors option, a liquid glass effect and a lite mode for slower phones.
- **Updates itself:** the PC agent downloads new versions and installs the phone app over USB or Wi-Fi.

---

## Platform Support

| Platform | Package | What works |
| :--- | :--- | :--- |
| **Windows 10 / 11** | `win-x64` | Everything: tray icon, media, volume, performance with GPU, program and game detection, autostart, Start menu shortcuts |
| **macOS 12+** | `osx-arm64`, `osx-x64` | Media and volume, performance, app icons, autostart |
| **Linux** | `linux-x64`, `linux-arm64` | Media (`playerctl`) and volume (PipeWire/PulseAudio), performance, `.desktop` icons, autostart (systemd) |
| **Android 7.0 or newer** | any device | Fullscreen, screen kept on, StandBy with real dimming, USB cable or Wi-Fi |

---

## The screens

| | |
| :---: | :---: |
| ![Home](docs/screenshots/01-inicio.png) Home | ![Weather](docs/screenshots/02-clima.png) Weather |
| ![Stream Deck](docs/screenshots/03-stream-deck.png) Stream Deck | ![Media](docs/screenshots/04-midia.png) Media |
| ![Performance in Game mode](docs/screenshots/06-desempenho-jogo.png) Performance (Game mode) | ![Pomodoro](docs/screenshots/05-pomodoro.png) Pomodoro |
| ![Calendar and news](docs/screenshots/07-agenda-noticias.png) Calendar and news | ![StandBy](docs/screenshots/08-standby.png) StandBy |

![Studio: editing shortcuts with a phone preview](docs/screenshots/09-studio.png)

---

## Installation

> **No manual .NET SDK or ADB setup required.** Release packages are self-contained, embed `NuvraDock.apk`, and configure ADB automatically when needed.

### Option A: Quick One-Line Installer

**Windows 10 / 11 (PowerShell):**
```powershell
irm https://raw.githubusercontent.com/GermanoRoberto/phonedesk/main/install.ps1 | iex
```
> **Windows 11 Notice (Smart App Control):** because `NuvraDockAgent.exe` is an open-source binary without a paid Authenticode signature, Windows 11 may block it with *"An Application Control policy has blocked this file"*. To run the prebuilt binary, turn off **Smart App Control** under **Windows Security › App & browser control › Smart App Control settings › Off** *(note: on Windows 11, turning Smart App Control off cannot be reversed without reinstalling Windows; if you prefer keeping it enabled, build and run directly from source using the .NET 10 SDK)*.

**macOS & Linux:**
```bash
curl -fsSL https://raw.githubusercontent.com/GermanoRoberto/phonedesk/main/install.sh | bash
```

### Option B: Manual Setup & Verification (Without Auto-Installer)

1. Download your platform archive and `SHA256SUMS-*.txt` from **[Releases (latest)](https://github.com/GermanoRoberto/phonedesk/releases/latest)**.
2. Verify the SHA-256 checksum before extracting *(checksums protect against corrupted downloads; see [SECURITY.md](SECURITY.md) for verification details)*:
   - **Windows (PowerShell):** `Get-FileHash .\NuvraDockAgent-*-win-x64.zip -Algorithm SHA256`
   - **macOS:** `shasum -a 256 NuvraDockAgent-*.tar.gz`
   - **Linux:** `sha256sum NuvraDockAgent-*.tar.gz`
3. **Extract and run for your OS:**
   - **Windows 10 / 11 (PowerShell):**
     ```powershell
     Unblock-File .\NuvraDockAgent-*-win-x64.zip
     New-Item -ItemType Directory -Force -Path "$env:LOCALAPPDATA\NuvraDock\app" | Out-Null
     Expand-Archive -Path .\NuvraDockAgent-*-win-x64.zip -DestinationPath "$env:LOCALAPPDATA\NuvraDock\app" -Force
     Get-ChildItem "$env:LOCALAPPDATA\NuvraDock\app" -Recurse -File | Unblock-File
     Start-Process "$env:LOCALAPPDATA\NuvraDock\app\NuvraDockAgent.exe" -WorkingDirectory "$env:LOCALAPPDATA\NuvraDock\app"
     ```
     - Allow **Private Networks** if Windows Firewall prompts.
     - If Windows 11 blocks the executable with *"An Application Control policy has blocked this file"*, turn off **Smart App Control** under **Windows Security › App & browser control › Smart App Control settings › Off** *(note: on Windows 11 it cannot be re-enabled without reinstalling Windows; alternatively, build and run from source with the `.NET 10 SDK` via `dotnet run --project agent/NuvraDock.Agent`)*.
   - **macOS (Apple Silicon and Intel):**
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
     mkdir -p "$HOME/.local/share/NuvraDock/app"
     tar -xzf NuvraDockAgent-*-linux-*.tar.gz -C "$HOME/.local/share/NuvraDock/app"
     chmod +x "$HOME/.local/share/NuvraDock/app/NuvraDockAgent"
     "$HOME/.local/share/NuvraDock/app/NuvraDockAgent"
     ```
4. **Connect your Android device manually (USB or cable-free):**
   - **Via USB:** enable *USB Debugging* on Android and plug it in; the agent installs `NuvraDock.apk`, forwards port `8770` over `adb reverse`, and hands the token to the app via the `auth_token` intent extra.
   - **Without USB (LAN or Tailscale):** install `NuvraDock-*.apk` manually on your phone, open `http://127.0.0.1:8765/` on your PC, go to **General › Wi-Fi & Tailscale**, click **Pair a phone over Wi-Fi**, and scan the QR code. Works on your local LAN or over **[Tailscale](https://tailscale.com)** (`100.64.0.0/10`) without opening router ports.

*Linux optional media dependency:* install `playerctl` (`sudo apt install -y playerctl` / `dnf` / `pacman`). On Linux ARM64, also install `adb` from your distro package manager.

---

## Updating & Uninstalling

### Updating
The agent checks for new versions on its own. In **Studio › General › Updates** you can update with one click or turn on **automatic updates**; the phone app is updated too, over USB or Wi-Fi. Re-running the installer also updates (it checks `SHA256SUMS-*.txt` and stops on any mismatch).

### Full Uninstall (including autostart removal)
Add `--purge` / `-Purge` only if you also want to delete `config.json` and local keys:

- **Windows (PowerShell):**
  ```powershell
  & "$env:LOCALAPPDATA\NuvraDock\app\NuvraDockAgent.exe" --uninstall
  # or via installer script (removes the Start menu, Desktop and Startup shortcuts, binaries, and ADB):
  .\install.ps1 -Uninstall
  # add -Purge to also delete %APPDATA%\NuvraDock
  ```
- **macOS:**
  ```bash
  "$HOME/Library/Application Support/NuvraDock/app/NuvraDockAgent" --uninstall
  # or via installer script (unloads and removes LaunchAgents/com.nuvradock.agent.plist):
  bash install.sh --uninstall
  # add --purge to also remove settings
  ```
- **Linux:**
  ```bash
  "${XDG_DATA_HOME:-$HOME/.local/share}/NuvraDock/app/NuvraDockAgent" --uninstall
  # or via installer script (disables and removes ~/.config/systemd/user/nuvradock.service):
  bash install.sh --uninstall
  # add --purge to also remove ~/.config/NuvraDock
  ```

---

## Connecting Your Android Device

1. **Enable USB Debugging (one-time setup):**
   - **Settings › About phone › Software information** → tap **Build number** 7 times.
   - **Settings › Developer options** → enable **USB Debugging**.
2. Connect a data USB cable and tap **Allow** on the USB debugging prompt.
3. `NuvraDockAgent` automatically installs **Nuvra Dock (`com.nuvradock.app`)**, sets up `adb reverse` (`127.0.0.1:8770`), and passes the token via intent extra.
4. Open **`http://127.0.0.1:8765/`** on your PC to customize themes, clocks, shortcuts, weather, and wireless access (`General › Wi-Fi & Tailscale`).

---

## Security, Privacy & Attack Surface

Nuvra Dock operates **without a proprietary cloud, accounts, or telemetry**, isolating PC administration from the network:

- **Studio (`127.0.0.1:8765`):** binds **exclusively to loopback (`127.0.0.1`)**, validates `Host` headers against DNS rebinding, and enforces same-origin `Origin` / `Sec-Fetch-*` checks against CSRF. It also requires the **Studio key** (`studio.key` next to `config.json`, readable only by your user): the Nuvra Dock icon opens the Studio signed in; typing the address directly shows a page that asks for the key. On Linux and Windows, connections from another account on the computer are refused.
- **LAN Web Panel & Android App (`8770`, HTTP):** **requires a 256-bit Bearer token by default (`webRequireToken: true`)** on `/api/*` on both LAN and loopback (`adb reverse`); disabling it is at your own risk. Accepts only private IPs (RFC1918, link-local, Tailscale `100.64.0.0/10`, IPv6 ULA), blocks `/settings`, `PUT /api/settings`, `/api/update/*`, and `/api/restart` on every origin (including loopback), and enforces per-IP rate limiting (`429` for 5 minutes after 10 invalid tokens in 60 s, without blocking valid tokens). Binds to `0.0.0.0` by default (including Tailscale/Docker/WSL virtual interfaces); set `lan.webBindAddress` to pin a single interface. **Note:** port `8770` uses **plain HTTP** (no TLS).
- **TLS Listener (`8766`) & `UsbLink`:** the agent exposes HTTPS/TLS (self-signed ECDSA P-256 with certificate pinning and `0600` permissions on Unix) on port `8766` and `UsbLink` for compatible native clients. The current Android WebView app (`com.nuvradock.app`) connects over HTTP `127.0.0.1:8770` through the USB cable (`adb reverse`) and HTTP `8770` with token on the LAN.
- **Known limitation (`?token=` on LAN):** the LAN QR URL still uses `?token=` on initial load (cleared immediately via `history.replaceState`); USB pairing already delivers the token via the `auth_token` intent extra. A future release will replace `?token=` with a one-time pairing code + `HttpOnly` session cookie.
- **Wi-Fi ADB (`adb tcpip 5555`):** **disabled by default (`lan.adbWifiAuto: false`, opt-in)** because `adb tcpip` exposes Android's debugging port on the LAN without TLS (though it still requires an authorized ADB key).
- **Android App (`com.nuvradock.app`):** `allowBackup="false"`, `allowFileAccess(false)`, `allowContentAccess(false)`, `network_security_config.xml` (system CAs only), and strict private IPv4/Tailscale CIDR validation (`127.0.0.1`, `10/8`, `172.16/12`, `192.168/16`, `100.64/10`, `*.local`).

### Outbound Network Requests (What leaves your machine)
- **Default:** weather (`api.met.no`, `api.open-meteo.com`, `geocoding-api.open-meteo.com`, `wttr.in` fallback), update checks (`github.com`, `api.github.com`), and one-time `platform-tools_r37.0.3` ADB download (`dl.google.com`, pinned by SHA-256 computed on 2026-12-02 with SHA-1 verified against Google's `repository2-3.xml`, only if `adb` is missing).
- **Opt-in (only when you enable/configure):** `QuotaMonitor` (disabled by default via `codexBar.enabled: false`; when enabled reads `~/.claude/.credentials.json` or macOS Keychain and queries `api.anthropic.com/api/oauth/usage`), Calendars/RSS (configured URLs), Discord, Spotify, Steam, lyrics (`lrclib.net`), radio logos, and `scrcpy`.

See [SECURITY.md](SECURITY.md) for the full security policy and [CHANGELOG.md](CHANGELOG.md) for release notes.

---

## License

[MIT License](LICENSE). Originally based on the open-source [PhoneBox](https://github.com/ersinkoc/phonebox) architecture, expanded and restructured as **Nuvra Dock**. See [THIRD-PARTY-NOTICES.txt](agent/NuvraDock.Agent/THIRD-PARTY-NOTICES.txt).
