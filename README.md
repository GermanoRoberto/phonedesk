# Nuvra Dock (v1.0.4)

> **Transforme qualquer smartphone ou tablet Android em um Smart Desk Panel & Control Deck interativo para Windows, macOS (Apple Silicon, Intel & Hackintosh) e Linux.**  
> Execução 100% local na sua rede ou via USB/ADB (sem nuvem, sem assinaturas e sem intermediários).

---

## Novidades da Release v1.0.4

- **Instalação 100% Plug-and-Play (Windows, macOS & Linux):**
  - `NuvraDock.apk` agora vai **embutido dentro do próprio executável `NuvraDockAgent`** e também incluso em todos os pacotes `.zip` / `.tar.gz`.
  - **Auto-instalação do ADB (`Android Platform Tools`) oficial do Google:** se a máquina não tiver `adb`, o agente baixa e configura automaticamente em segundo plano — basta conectar o celular!
  - Novos instaladores oficiais de 1 comando: `install.ps1` (Windows) e `install.sh` (macOS & Linux), com validação SHA-256 e inicialização automática.
  - Aviso claro no Studio quando o celular estiver aguardando toque em *"Permitir depuração USB"* (`unauthorized`).
- **Relógios Modulares Corrigidos & Alinhados na Home:**
  - 5 estilos de relógio (**Padrão**, **Placas Flip**, **Vazado Outline**, **Branco Puro**, **Analógico Suíço com segundos**) e 2 layouts (**Com Agenda & Clima** e **Centralizado**) com posicionamento limpo, sem padding duplo e respeitando 100% as cores do tema ativo.
  - Seletor rápido de relógio e layout direto na aba **Temas** com pré-visualização instantânea ao vivo.
- **StandBy Puro com Brilho Real (Online & Sem Computador):**
  - O slider **Brilho do StandBy Puro** (`1%` a `100%`) agora comanda o brilho real tanto no Android quanto na opacidade visual (conforto verdadeiro no escuro em telas OLED e LCD), salvo em `localStorage` para funcionar mesmo quando o computador está desligado.
  - Curva solar noturna agora é opcional e usa o brilho escolhido como teto diurno (nunca ultrapassa o valor configurado).
- **Wi-Fi Direto & Fallback Automático Pós-Reboot:**
  - Link direto e QR Code com token de autenticação prontos no Studio (`Geral › Wi-Fi`) para abrir no navegador ou celular sem cabo USB.
  - O app Android (`com.nuvradock.app` v1.0.4) agora salva automaticamente o fallback Wi-Fi na primeira conexão USB e reconecta sozinho pela rede mesmo se o celular reiniciar fora do cabo.

---

## Compatibilidade de Sistemas

| Plataforma | Arquiteturas | Recursos Nativos Suportados |
| :--- | :--- | :--- |
| **Windows 10 / 11** | `win-x64` | System Tray, SMTC Media, CoreAudio/WASAPI, PerformanceCounters, Descoberta de Programas, Auto-Start, Auto-ADB + Wi-Fi Fallback |
| **macOS 12+ & Hackintosh** | `osx-arm64`, `osx-x64` | LaunchAgent, Mach CPU & `vm_stat` RAM, Áudio/Mídia (`osascript`), Ícones `.app` (`.icns` via `sips`), Lock Sync, Auto-ADB + Wi-Fi Fallback |
| **Linux** | `linux-x64`, `linux-arm64` | Systemd User, `/proc` Telemetry, PipeWire/PulseAudio (`wpctl`/`pactl`), Ícones `.desktop`, Auto-ADB + Wi-Fi Fallback |
| **Android 7.0+ (API 24+)** | Qualquer aparelho | Kiosk Fullscreen Imersivo, `FLAG_KEEP_SCREEN_ON`, StandBy Puro com Dimming Real, Conexão Híbrida USB + Wi-Fi Fallback |

---

## Vitrine de Funcionalidades

### 1. Home — Relógios Modulares, Clima Exato & Alertas Meteorológicos
![Home - Relógio e Clima com Alertas](docs/screenshots/01-standby.png)

### 2. Stream Deck — Gaveta Universal de Programas (Windows, macOS & Linux)
![Stream Deck - Gaveta Padrão](docs/screenshots/02-stream-deck.png)

### 3. Mídia & Controle de Volume
![Controle de Mídia e Volume](docs/screenshots/03-media-volume.png)

### 4. Pomodoro & Foco
![Pomodoro e Foco](docs/screenshots/08-pomodoro.png)

### 5. Telemetria de Hardware em Tempo Real
![Telemetria de Hardware](docs/screenshots/04-hardware.png)

### 6. Agenda & Feeds RSS de Notícias
![Agenda e Feeds RSS](docs/screenshots/05-agenda-feeds.png)

### 7. StandBy Puro (Exclusivo fora do carrossel)
![StandBy Puro](docs/screenshots/09-standby-puro.png)

### 8. Central de Controle (`Nuvra Dock Studio`) & Motor de Temas
![Motor de Temas e Personalização](docs/screenshots/07-themes-studio.png)

---

# Manual Passo a Passo de Instalação

> **Não precisa instalar .NET SDK nem ADB manualmente!** Os pacotes de release já são autocontidos, incluem o `NuvraDock.apk` embutido e configuram o ADB automaticamente.

## Passo 1 — Instalar no Computador

### Windows 10 / 11 (Recomendado — 1 comando no PowerShell)
```powershell
irm https://raw.githubusercontent.com/GermanoRoberto/phonedesk/main/install.ps1 | iex
```
*Instalação manual alternativa:* baixe `NuvraDockAgent-1.0.4-win-x64.zip` na aba [Releases](https://github.com/GermanoRoberto/phonedesk/releases/latest), extraia em `%LOCALAPPDATA%\NuvraDock\app` e execute `NuvraDockAgent.exe`.

### macOS (Apple Silicon, Intel & Hackintosh) e Linux (x64 & ARM64)
```bash
curl -fsSL https://raw.githubusercontent.com/GermanoRoberto/phonedesk/main/install.sh | bash
```
*No Linux (opcional, para controles de mídia):* `sudo apt install -y playerctl` (Ubuntu/Debian), `sudo dnf install -y playerctl` (Fedora) ou `sudo pacman -S playerctl` (Arch). Em Linux ARM64, instale também `adb` pelo gerenciador da distro (`sudo apt install -y adb`).

---

## Passo 2 — Conectar o Celular ou Tablet Android

1. **No Android, ative a Depuração USB** (apenas uma vez):
   - Abra **Configurações › Sobre o telefone › Informações do software** e toque **7 vezes** em **Número da compilação** até ativar o *Modo de desenvolvedor*.
   - Volte em **Configurações › Opções do desenvolvedor** e ligue **Depuração USB**.
2. **Conecte o celular ao computador via cabo USB** (use um cabo de dados, não apenas de energia).
3. **Na tela do celular**, quando aparecer o aviso **"Permitir depuração USB?"**, marque **"Sempre permitir a partir deste computador"** e toque em **Permitir**.
4. **Pronto!** Em poucos segundos o `NuvraDockAgent`:
   - Instala automaticamente o **Nuvra Dock (`com.nuvradock.app`)** no celular (e migra/remove versões antigas do PhoneDesk se existirem).
   - Cria o túnel USB (`127.0.0.1:8770`) e abre o painel em tela cheia.
   - Configura o **Wi-Fi ADB** e salva o **fallback Wi-Fi direto** — depois da primeira conexão, você pode desconectar o cabo USB e deixar o celular direto no carregador de parede!

---

## Passo 3 — Personalizar no Nuvra Dock Studio

Abra no navegador do computador:
- **`http://127.0.0.1:8765/`**

Lá você escolhe temas, estilos de relógio, layout da Home, brilho do StandBy Puro, cidade do clima, atalhos do Stream Deck, calendários ICS, feeds RSS e link/QR Code Wi-Fi.

---

## Licença
Distribuído sob a licença MIT. Baseado inicialmente na arquitetura open-source do [PhoneBox](https://github.com/ersinkoc/phonebox), expandido e reestruturado como **Nuvra Dock**. Veja [THIRD-PARTY-NOTICES.txt](agent/NuvraDock.Agent/THIRD-PARTY-NOTICES.txt) e [SECURITY.md](SECURITY.md).
