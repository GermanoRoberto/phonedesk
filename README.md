# Nuvra Dock

**Português** | [English](README.en.md)

> **Seu celular Android velho vira um painel de mesa para o computador:** relógio e clima, atalhos estilo Stream Deck, controle de música, desempenho do PC, agenda e notícias.  
> Funciona com **Windows, macOS e Linux**, pelo cabo USB ou pelo Wi-Fi. **Sem conta, sem nuvem e sem coleta de dados.**

![Nuvra Dock passando pelas telas](docs/screenshots/demo.gif)

**Versão atual: Nuvra 1.0** ([o que mudou](CHANGELOG.md)) · [Baixar](https://github.com/GermanoRoberto/phonedesk/releases/latest) · [Site](https://phonedesk-site.vercel.app)

---

## O que ele faz

- **Início:** relógio grande (11 estilos, 4 layouts), clima do dia, próximo compromisso e o que está tocando no PC, tudo numa tela só.
- **Clima:** céu que muda com o tempo e a hora, próximas 10 horas, próximos 7 dias, sensação, umidade, vento e índice UV.
- **Stream Deck:** teclas grandes e coloridas que abrem programas, sites, pastas, atalhos de teclado e macros no computador. O ícone do programa vem sozinho.
- **Mídia:** capa do álbum, barra de progresso, play/pausa, faixa anterior e próxima e o volume do PC.
- **Desempenho:** CPU, memória, GPU (uso, temperatura, VRAM), disco, rede e ping com mini-gráficos. No modo **Jogo**, mostra qual jogo está rodando (Steam, Epic Games, EA, Ubisoft, GOG, Riot, Battle.net e Xbox/Game Pass) e há quanto tempo.
- **Pomodoro:** ciclos de foco e pausa com a contagem do dia.
- **Agenda e notícias:** compromissos do seu calendário (`.ics`) em linha do tempo e manchetes dos seus feeds RSS.
- **StandBy:** com o PC desligado ou à noite, vira um relógio escuro e discreto, próprio para tela OLED.
- **Studio:** a central de ajustes no navegador do computador (`http://127.0.0.1:8765/`), no idioma do seu sistema (21 idiomas), com prévia do celular ao vivo.
- **28 temas** com identidade própria, opção de cores vibrantes, efeito vidro líquido e modo leve para celulares mais fracos.
- **Atualiza sozinho:** o agente do PC baixa as versões novas e instala o app no celular pelo cabo ou pelo Wi-Fi.

---

## Compatibilidade

| Plataforma | Pacote | O que funciona |
| :--- | :--- | :--- |
| **Windows 10 / 11** | `win-x64` | Tudo: ícone na bandeja, mídia, volume, desempenho com GPU, detecção de programas e jogos, início automático, atalhos no menu Iniciar |
| **macOS 12+** | `osx-arm64`, `osx-x64` | Mídia e volume, desempenho, ícones dos apps, início automático |
| **Linux** | `linux-x64`, `linux-arm64` | Mídia (`playerctl`) e volume (PipeWire/PulseAudio), desempenho, ícones `.desktop`, início automático (systemd) |
| **Android 7.0 ou mais novo** | qualquer aparelho | Tela cheia, tela sempre acesa, StandBy com brilho reduzido de verdade, cabo USB ou Wi-Fi |

---

## As telas

### Início
![Início: relógio, clima, próximo compromisso e música](docs/screenshots/01-inicio.png)

### Clima
![Clima: previsão por hora e da semana](docs/screenshots/02-clima.png)

### Stream Deck
![Stream Deck: teclas de atalho](docs/screenshots/03-stream-deck.png)

### Mídia
![Mídia: capa, controles e volume](docs/screenshots/04-midia.png)

### Desempenho no modo Jogo
![Desempenho: jogo rodando, GPU, CPU, ping e rede](docs/screenshots/06-desempenho-jogo.png)

### Pomodoro
![Pomodoro](docs/screenshots/05-pomodoro.png)

### Agenda e notícias
![Agenda e notícias](docs/screenshots/07-agenda-noticias.png)

### StandBy
![StandBy noturno](docs/screenshots/08-standby.png)

### Studio (no computador)
![Studio: edição dos atalhos com prévia do celular](docs/screenshots/09-studio.png)

---

## Instalação

> **Não precisa instalar .NET SDK nem ADB manualmente.** Os pacotes de release já são autocontidos, trazem o `NuvraDock.apk` embutido e configuram o ADB quando necessário.

### Opção A: Instalação Rápida (1 comando)

**Windows 10 / 11 (PowerShell):**
```powershell
irm https://raw.githubusercontent.com/GermanoRoberto/phonedesk/main/install.ps1 | iex
```
> **Aviso no Windows 11 (Controle Inteligente de Aplicativos):** como o `NuvraDockAgent.exe` é um executável open-source sem assinatura paga Authenticode, o Windows 11 pode bloquear a execução com *"Uma política de Controle de Aplicativo bloqueou este arquivo"*. Para executar o binário pronto, é necessário desativar o **Controle Inteligente de Aplicativos** em **Segurança do Windows › Controle de Aplicativos e do Navegador › Configurações de Controle Inteligente de Aplicativos › Desativado** *(atenção: no Windows 11 esse recurso só pode ser reativado reinstalando o sistema; se preferir mantê-lo ligado, compile e execute localmente a partir do código-fonte com o .NET 10 SDK)*.

**macOS & Linux:**
```bash
curl -fsSL https://raw.githubusercontent.com/GermanoRoberto/phonedesk/main/install.sh | bash
```

### Opção B: Instalação e Configuração Manual (Sem Script Automático)

1. Baixe o pacote da sua plataforma e o arquivo `SHA256SUMS-*.txt` na aba **[Releases (última versão)](https://github.com/GermanoRoberto/phonedesk/releases/latest)**.
2. Confira a integridade do download antes de extrair *(o hash protege contra download corrompido; veja [SECURITY.md](SECURITY.md) para detalhes)*:
   - **Windows (PowerShell):** `Get-FileHash .\NuvraDockAgent-*-win-x64.zip -Algorithm SHA256`
   - **macOS:** `shasum -a 256 NuvraDockAgent-*.tar.gz`
   - **Linux:** `sha256sum NuvraDockAgent-*.tar.gz`
3. **Extraia e execute conforme o seu sistema:**
   - **Windows 10 / 11 (PowerShell):**
     ```powershell
     Unblock-File .\NuvraDockAgent-*-win-x64.zip
     New-Item -ItemType Directory -Force -Path "$env:LOCALAPPDATA\NuvraDock\app" | Out-Null
     Expand-Archive -Path .\NuvraDockAgent-*-win-x64.zip -DestinationPath "$env:LOCALAPPDATA\NuvraDock\app" -Force
     Get-ChildItem "$env:LOCALAPPDATA\NuvraDock\app" -Recurse -File | Unblock-File
     Start-Process "$env:LOCALAPPDATA\NuvraDock\app\NuvraDockAgent.exe" -WorkingDirectory "$env:LOCALAPPDATA\NuvraDock\app"
     ```
     - Se o Firewall do Windows perguntar, permita acesso em **Redes Privadas**.
     - Se o Windows 11 bloquear o executável com *"Uma política de Controle de Aplicativo bloqueou este arquivo"*, desative o **Controle Inteligente de Aplicativos** em **Segurança do Windows › Controle de Aplicativos e do Navegador › Configurações de Controle Inteligente de Aplicativos › Desativado** *(lembrando que no Windows 11 só pode ser reativado reinstalando o sistema; como alternativa, compile e execute direto do código-fonte com o `.NET 10 SDK` via `dotnet run --project agent/NuvraDock.Agent`)*.
   - **macOS (Apple Silicon e Intel):**
     ```bash
     mkdir -p "$HOME/Library/Application Support/NuvraDock/app"
     tar -xzf NuvraDockAgent-*-osx-*.tar.gz -C "$HOME/Library/Application Support/NuvraDock/app"
     xattr -dr com.apple.quarantine "$HOME/Library/Application Support/NuvraDock/app"
     chmod +x "$HOME/Library/Application Support/NuvraDock/app/NuvraDockAgent"
     "$HOME/Library/Application Support/NuvraDock/app/NuvraDockAgent"
     ```
     > *Por que `xattr -dr com.apple.quarantine` é necessário?* O binário open-source ainda não possui notarização paga da Apple Developer, então o Gatekeeper coloca downloads manuais em quarentena. Sempre confira o SHA-256 antes de remover a quarentena.
   - **Linux (`x64` / `ARM64`):**
     ```bash
     mkdir -p "$HOME/.local/share/NuvraDock/app"
     tar -xzf NuvraDockAgent-*-linux-*.tar.gz -C "$HOME/.local/share/NuvraDock/app"
     chmod +x "$HOME/.local/share/NuvraDock/app/NuvraDockAgent"
     "$HOME/.local/share/NuvraDock/app/NuvraDockAgent"
     ```
4. **Conectar o celular manualmente (com ou sem cabo USB):**
   - **Pelo cabo USB:** ative a *Depuração USB* no Android e conecte; o agente instala o `NuvraDock.apk`, abre o túnel `adb reverse` na porta `8770` e entrega o token ao app pelo extra `auth_token` da intent.
   - **Sem cabo USB (LAN ou Tailscale):** instale o `NuvraDock-*.apk` manualmente no celular, abra `http://127.0.0.1:8765/` no PC, vá em **Geral › Wi-Fi & Tailscale**, clique em **Parear um telefone por Wi-Fi** e escaneie o QR Code. Funciona na mesma rede privada ou via **[Tailscale](https://tailscale.com)** (`100.64.0.0/10`) para acessar de outra rede sem abrir portas no roteador.

*No Linux (opcional, para controles de mídia):* instale `playerctl` (`sudo apt install -y playerctl` / `dnf` / `pacman`). Em Linux ARM64, instale também `adb` pela sua distro.

---

## Atualização e Desinstalação

### Atualizar
O agente procura versões novas sozinho. Em **Studio › Geral › Atualizações** você atualiza com um clique ou liga a **atualização automática**; o app do celular é atualizado junto, pelo cabo ou pelo Wi-Fi. Rodar de novo o instalador também atualiza (ele confere o `SHA256SUMS-*.txt` e para em qualquer divergência).

### Desinstalar completamente (com remoção de autostart)
Use `--purge` / `-Purge` apenas se quiser apagar também `config.json` e chaves locais:

- **Windows (PowerShell):**
  ```powershell
  & "$env:LOCALAPPDATA\NuvraDock\app\NuvraDockAgent.exe" --uninstall
  # ou via script (remove os atalhos do menu Iniciar, da Area de Trabalho e da inicializacao, os binarios e o ADB):
  .\install.ps1 -Uninstall
  # adicione -Purge para apagar tambem %APPDATA%\NuvraDock
  ```
- **macOS:**
  ```bash
  "$HOME/Library/Application Support/NuvraDock/app/NuvraDockAgent" --uninstall
  # ou via script (descarrega e apaga LaunchAgents/com.nuvradock.agent.plist):
  bash install.sh --uninstall
  # adicione --purge para apagar tambem as configuracoes
  ```
- **Linux:**
  ```bash
  "${XDG_DATA_HOME:-$HOME/.local/share}/NuvraDock/app/NuvraDockAgent" --uninstall
  # ou via script (desabilita e apaga ~/.config/systemd/user/nuvradock.service):
  bash install.sh --uninstall
  # adicione --purge para apagar tambem ~/.config/NuvraDock
  ```

---

## Conectar o Celular Android

1. **Ative a Depuração USB (apenas na primeira configuração):**
   - **Configurações › Sobre o telefone › Informações do software** → toque **7 vezes** em **Número da compilação**.
   - **Configurações › Opções do desenvolvedor** → ative **Depuração USB**.
2. Conecte o cabo USB de dados ao computador e toque em **"Permitir"** no aviso de depuração USB.
3. O `NuvraDockAgent` instala automaticamente o app **Nuvra Dock (`com.nuvradock.app`)**, abre o túnel `adb reverse` (`127.0.0.1:8770`) e entrega o token ao app por extra de intent.
4. Abra o Studio no navegador do computador em **`http://127.0.0.1:8765/`** para personalizar temas, relógios, atalhos, clima e acesso sem cabo (`Geral › Wi-Fi & Tailscale`).

---

## Segurança, Privacidade e Superfície de Ataque

O Nuvra Dock funciona **sem nuvem própria, sem conta e sem telemetria**, isolando a administração do PC da rede:

- **Studio (`127.0.0.1:8765`):** faz bind **somente em loopback (`127.0.0.1`)**, valida `Host` contra DNS rebinding e exige `Origin` / `Sec-Fetch-*` de mesma origem contra CSRF. Além disso exige a **chave do Studio** (arquivo `studio.key` ao lado do `config.json`, legível só pelo seu usuário): o ícone do Nuvra Dock abre o Studio já autenticado; se você digitar o endereço direto, a página pede a chave. No Linux e no Windows, conexões de outra conta do computador são recusadas.
- **Painel Web LAN e App Android (`8770`, HTTP):** **exige token Bearer de 256 bits por padrão (`webRequireToken: true`)** em `/api/*` tanto na LAN quanto em loopback (`adb reverse`); desativar é por conta e risco do usuário. Aceita apenas IPs privados (RFC1918, link-local, Tailscale `100.64.0.0/10` e IPv6 ULA), bloqueia `/settings`, `PUT /api/settings`, `/api/update/*` e `/api/restart` em qualquer origem (incluindo loopback) e aplica rate limit (`429` por 5 minutos após 10 tokens inválidos em 60 s, sem bloquear requisições com token válido). Escuta em `0.0.0.0` por padrão (incluindo Tailscale/Docker/WSL), com `lan.webBindAddress` opcional para fixar uma única interface. **Aviso:** a porta `8770` trafega em **HTTP puro** (sem TLS).
- **Listener TLS (`8766`) e `UsbLink`:** o agente expõe HTTPS/TLS (ECDSA P-256 autoassinado com certificate pinning e permissão `0600` em Unix) na porta `8766` e no `UsbLink` para clientes nativos compatíveis. O app WebView atual (`com.nuvradock.app`) utiliza HTTP `127.0.0.1:8770` sobre o cabo USB (`adb reverse`) e HTTP `8770` com token na LAN.
- **Limitação conhecida (`?token=` na LAN):** o QR Code da porta `8770` ainda passa `?token=` na abertura inicial da URL (o painel limpa imediatamente com `history.replaceState`); no USB o token já vai por extra de intent (`auth_token`). Em release futura, o link LAN será migrado para código de pareamento de uso único + cookie `HttpOnly`.
- **ADB Wi-Fi (`adb tcpip 5555`):** **desativado por padrão (`lan.adbWifiAuto: false`, opt-in)** porque mantém a porta de depuração aberta na rede local sem TLS (embora exija chave ADB autorizada).
- **App Android (`com.nuvradock.app`):** `allowBackup="false"`, `allowFileAccess(false)`, `allowContentAccess(false)`, `network_security_config.xml` (CAs do sistema) e validação exata de CIDR privado (`127.0.0.1`, `10/8`, `172.16/12`, `192.168/16`, `100.64/10`, `*.local`).

### Conexões Externas (O que sai da máquina)
- **Padrão:** clima (`api.met.no`, `api.open-meteo.com`, `geocoding-api.open-meteo.com`, fallback `wttr.in`), checagem de updates (`github.com`, `api.github.com`) e download único do ADB `platform-tools_r37.0.3` (`dl.google.com`, pinado por SHA-256 calculado em 2026-12-02 com SHA-1 conferido em `repository2-3.xml`, apenas se `adb` não existir na máquina).
- **Opt-in (só se você ativar/configurar):** `QuotaMonitor` (desativado por padrão em `codexBar.enabled: false`; ao ativar lê `~/.claude/.credentials.json` ou Keychain no macOS e consulta `api.anthropic.com/api/oauth/usage`), Agenda/RSS (URLs cadastradas), Discord, Spotify, Steam, letras (`lrclib.net`), logos de rádio e `scrcpy`.

Detalhes completos (credenciais por integração, verificação de integridade, prazo de resposta de 7 dias, escopo e reporte privado) em [SECURITY.md](SECURITY.md). Histórico em [CHANGELOG.md](CHANGELOG.md).

---

## Licença

Distribuído sob a licença **[MIT](LICENSE)**. Baseado inicialmente na arquitetura open-source do [PhoneBox](https://github.com/ersinkoc/phonebox), expandido e reestruturado como **Nuvra Dock**. Veja [THIRD-PARTY-NOTICES.txt](agent/NuvraDock.Agent/THIRD-PARTY-NOTICES.txt).
