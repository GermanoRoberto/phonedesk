# Nuvra Dock

**Português** | [English](README.en.md)

> **Transforme qualquer smartphone ou tablet Android em um Smart Desk Panel & Stream Deck interativo para Windows, macOS (Apple Silicon, Intel & Hackintosh) e Linux.**  
> **Sem nuvem própria, sem conta e sem telemetria** — operação direta via cabo USB/ADB ou na sua rede local/Tailscale.

![Nuvra Dock Demo](docs/screenshots/demo.gif)

---

## O que o Nuvra Dock faz

- **Home Modular:** Relógios personalizáveis, previsão do tempo local e alertas meteorológicos em tempo real.
- **Stream Deck Universal:** Abra aplicativos, sites, scripts e atalhos do computador com ícones nativos extraídos automaticamente.
- **Mídia & Volume:** Controle de reprodução, capa do álbum, barra de progresso e volume do sistema (SMTC/CoreAudio/PipeWire).
- **Pomodoro & Foco:** Temporizador persistente com ciclos de foco/pausa e estatísticas diárias.
- **Telemetria de Hardware:** CPU, RAM, GPU (uso, temperatura, VRAM, watts, clock), discos e latência de rede em tempo real.
- **Agenda & Feeds RSS:** Próximos compromissos via `.ics` e notícias locais/globais em tempo real.
- **StandBy Puro:** Modo noturno OLED com controle real de brilho, mesmo com o PC desligado.
- **Nuvra Dock Studio:** Central web local (`http://127.0.0.1:8765/`) com motor de temas, pré-visualização ao vivo e papel de parede ajustável.

---

## Compatibilidade

| Plataforma | Arquiteturas | Recursos Nativos Suportados |
| :--- | :--- | :--- |
| **Windows 10 / 11** | `win-x64` | System Tray, SMTC Media, CoreAudio/WASAPI, PerformanceCounters, Descoberta de Programas, Auto-Start, Auto-ADB + Wi-Fi Fallback |
| **macOS 12+ & Hackintosh** | `osx-arm64`, `osx-x64` | LaunchAgent, Mach CPU & `vm_stat` RAM, Áudio/Mídia (`osascript`), Ícones `.app` (`.icns` via `sips`), Lock Sync, Auto-ADB + Wi-Fi Fallback |
| **Linux** | `linux-x64`, `linux-arm64` | Systemd User, `/proc` Telemetry, PipeWire/PulseAudio (`wpctl`/`pactl`), Ícones `.desktop`, Auto-ADB + Wi-Fi Fallback |
| **Android 7.0+ (API 24+)** | Qualquer aparelho | Kiosk Fullscreen Imersivo, `FLAG_KEEP_SCREEN_ON`, StandBy Puro com Dimming Real, Conexão Híbrida USB + Wi-Fi Fallback |

---

## Vitrine de Funcionalidades

### 1. Home — Relógios Modulares, Clima & Alertas
![Home - Relógio e Clima com Alertas](docs/screenshots/01-standby.png)

### 2. Stream Deck — Gaveta Universal de Programas
![Stream Deck - Gaveta Padrão](docs/screenshots/02-stream-deck.png)

### 3. Mídia & Controle de Volume
![Controle de Mídia e Volume](docs/screenshots/03-media-volume.png)

### 4. Pomodoro & Foco
![Pomodoro e Foco](docs/screenshots/08-pomodoro.png)

### 5. Telemetria de Hardware em Tempo Real
![Telemetria de Hardware](docs/screenshots/04-hardware.png)

### 6. Agenda & Feeds RSS
![Agenda e Feeds RSS](docs/screenshots/05-agenda-feeds.png)

### 7. StandBy Puro
![StandBy Puro](docs/screenshots/09-standby-puro.png)

### 8. Nuvra Dock Studio & Motor de Temas
![Motor de Temas e Personalização](docs/screenshots/07-themes-studio.png)

---

## Instalação

> **Não precisa instalar .NET SDK nem ADB manualmente.** Os pacotes de release já são autocontidos, trazem o `NuvraDock.apk` embutido e configuram o ADB quando necessário.

### Opção A — Instalação Rápida (1 comando)

**Windows 10 / 11 (PowerShell):**
```powershell
irm https://raw.githubusercontent.com/GermanoRoberto/phonedesk/main/install.ps1 | iex
```

**macOS & Linux:**
```bash
curl -fsSL https://raw.githubusercontent.com/GermanoRoberto/phonedesk/main/install.sh | bash
```

### Opção B — Instalação e Configuração Manual (Sem Script Automático)

1. Baixe o pacote da sua plataforma e o arquivo `SHA256SUMS-*.txt` na aba **[Releases (última versão)](https://github.com/GermanoRoberto/phonedesk/releases/latest)**.
2. Confira a integridade do download antes de extrair *(o hash protege contra arquivo corrompido; veja a seção de segurança para detalhes)*:
   - **Windows (PowerShell):** `Get-FileHash .\NuvraDockAgent-*-win-x64.zip -Algorithm SHA256`
   - **macOS:** `shasum -a 256 NuvraDockAgent-*.tar.gz`
   - **Linux:** `sha256sum NuvraDockAgent-*.tar.gz`
3. **Extraia e execute conforme o seu sistema:**
   - **Windows 10 / 11:**
     1. Extraia o `.zip` para `%LOCALAPPDATA%\NuvraDock\app`.
     2. Execute `NuvraDockAgent.exe` (ele fica na bandeja do sistema ao lado do relógio e abre o Studio).
     3. Se o Firewall do Windows perguntar, permita acesso em **Redes Privadas**.
   - **macOS (Apple Silicon, Intel & Hackintosh):**
     ```bash
     mkdir -p "$HOME/Library/Application Support/NuvraDock/app"
     tar -xzf NuvraDockAgent-*-osx-*.tar.gz -C "$HOME/Library/Application Support/NuvraDock/app"
     xattr -dr com.apple.quarantine "$HOME/Library/Application Support/NuvraDock/app"
     chmod +x "$HOME/Library/Application Support/NuvraDock/app/NuvraDockAgent"
     "$HOME/Library/Application Support/NuvraDock/app/NuvraDockAgent"
     ```
     > *Por que o `xattr -dr com.apple.quarantine` é necessário?* O binário open-source ainda não possui assinatura/notarização paga da Apple Developer, então o Gatekeeper coloca arquivos baixados manualmente em quarentena. Sempre confira o SHA-256 antes de remover a quarentena.
   - **Linux (`x64` / `ARM64`):**
     ```bash
     mkdir -p "$HOME/.local/share/nuvradock/app"
     tar -xzf NuvraDockAgent-*-linux-*.tar.gz -C "$HOME/.local/share/nuvradock/app"
     chmod +x "$HOME/.local/share/nuvradock/app/NuvraDockAgent"
     "$HOME/.local/share/nuvradock/app/NuvraDockAgent"
     ```
4. **Conectar o celular manualmente (com ou sem cabo USB):**
   - **Pelo cabo USB:** ative a *Depuração USB* no Android e conecte; o agente instala o `NuvraDock.apk` sozinho.
   - **Sem cabo USB (via QR Code / Wi-Fi TLS ou Tailscale):** instale o `NuvraDock-*.apk` manualmente no celular, abra `http://127.0.0.1:8765/` no PC, vá em **Geral › Wi-Fi & Tailscale**, ative a opção de Wi-Fi, clique em **Parear um telefone por Wi-Fi** e escaneie o QR Code. Funciona na mesma rede local ou via **[Tailscale](https://tailscale.com)** (`100.64.0.0/10`) para conectar de outra rede sem abrir portas no roteador.

*No Linux (opcional, para controles de mídia):* instale `playerctl` (`sudo apt install -y playerctl` / `dnf` / `pacman`). Em Linux ARM64, instale também `adb` pela sua distro.

---

## Atualização e Desinstalação

### Atualizar
Abra o Studio (`http://127.0.0.1:8765/`) → **Geral › Atualizações** e clique em atualizar (ou rode novamente o instalador da sua plataforma).

### Desinstalar completamente
- **Windows:**
  1. Feche o `NuvraDockAgent` pela bandeja do sistema (ou `Stop-Process -Name NuvraDockAgent -Force`).
  2. Remova o atalho de inicialização em `%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\NuvraDock.lnk`.
  3. Apague as pastas `%LOCALAPPDATA%\NuvraDock` (binários/ADB) e `%APPDATA%\NuvraDock` (configurações).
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

## Conectar o Celular Android

1. **Ative a Depuração USB (apenas na primeira configuração):**
   - **Configurações › Sobre o telefone › Informações do software** → toque **7 vezes** em **Número da compilação**.
   - **Configurações › Opções do desenvolvedor** → ative **Depuração USB**.
2. Conecte o cabo USB de dados ao computador e toque em **"Permitir"** no aviso de depuração USB.
3. O `NuvraDockAgent` instala automaticamente o app **Nuvra Dock (`com.nuvradock.app`)** e abre o túnel USB TLS.
4. Abra o Studio no navegador do computador em **`http://127.0.0.1:8765/`** para personalizar temas, relógios, atalhos, clima e pareamento Wi-Fi TLS (`Geral › Wi-Fi & Tailscale`).

---

## Segurança, Privacidade e Superfície de Ataque

O Nuvra Dock opera **sem nuvem própria, sem conta e sem telemetria**, isolando a configuração do PC da rede local:

- **Studio (`127.0.0.1:8765`):** escuta **exclusivamente em loopback (`127.0.0.1`)**, valida o header `Host` contra *DNS rebinding* e exige `Origin` / `Sec-Fetch-*` de mesma origem contra CSRF.
- **Túnel USB (`UsbLink`):** opera sobre **HTTPS/TLS com certificate pinning** e chave de pareamento trocada via ADB.
- **Wi-Fi & Tailscale (`8766`, configurável):** caminho recomendado sem cabo; usa **HTTPS/TLS com certificate pinning** + token Bearer secreto, funcionando na LAN ou via Tailscale (`100.64.0.0/10`).
- **Painel Web LAN (`8770`, HTTP):** **exige token por padrão (`webRequireToken: true`)** em `/api/*` (desativar é por conta e risco), aceita apenas IPs privados (RFC1918, link-local, Tailscale e IPv6 ULA) e bloqueia `/settings`. Escuta em `0.0.0.0` por padrão (incluindo interfaces virtuais como Tailscale/Docker/WSL) — use `lan.webBindAddress` para restringir a uma única interface. **Aviso:** a porta `8770` trafega em **HTTP puro** (sem TLS); se precisar de criptografia na rede, utilize o túnel USB ou o Wi-Fi TLS (`8766`).
- **ADB Wi-Fi (`adb tcpip 5555` — opt-in):** vem **desativado por padrão (`lan.adbWifiAuto: false`)** porque o modo `adb tcpip` mantém a porta de depuração aberta na rede local sem TLS (ainda que exija chave ADB autorizada). Para uso sem cabo, prefira o **pareamento Wi-Fi TLS (`8766`)** via QR Code.
- **App Android (`com.nuvradock.app`):** WebView endurecido com `allowFileAccess(false)`, `allowContentAccess(false)` e lista branca estrita de origens locais.

### Conexões Externas (O que sai da máquina)
- **Clima e alertas:** `api.met.no` (MET Norway / Yr.no) e `api.open-meteo.com` (fallback `wttr.in`).
- **Agenda & Feeds RSS:** apenas URLs `.ics` e RSS configuradas por você.
- **Atualizações:** `api.github.com` / `github.com` para verificar releases.
- **ADB automático (opcional):** `dl.google.com` (download único do `platform-tools` oficial do Google, caso `adb` não esteja instalado).

Mais detalhes (incluindo verificação de integridade, fora de escopo e reporte privado de vulnerabilidades) em [SECURITY.md](SECURITY.md). Histórico completo em [CHANGELOG.md](CHANGELOG.md).

---

## Licença

Distribuído sob a licença **MIT**. Baseado inicialmente na arquitetura open-source do [PhoneBox](https://github.com/ersinkoc/phonebox), expandido e reestruturado como **Nuvra Dock**. Veja [THIRD-PARTY-NOTICES.txt](agent/NuvraDock.Agent/THIRD-PARTY-NOTICES.txt).
