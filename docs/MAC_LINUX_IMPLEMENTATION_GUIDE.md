# Nuvra Dock v1.0.8 — Guia de Arquitetura e Compilação (macOS & Linux)

Este documento descreve a arquitetura cross-platform do **Nuvra Dock** (`NuvraDockAgent`) e como compilar a partir do código-fonte no **macOS** (Apple Silicon, Intel e Hackintosh) e **Linux** (x64 e ARM64).

> Para uso normal, **não é necessário compilar**: basta executar o instalador de 1 comando:
> ```bash
> curl -fsSL https://raw.githubusercontent.com/GermanoRoberto/phonedesk/main/install.sh | bash
> ```

---

## 1. Portas & Arquitetura de Rede

| Porta | Interface | Função |
| :--- | :--- | :--- |
| `8765` | `127.0.0.1` (somente local) | **Nuvra Dock Studio** (`settings.html` embutido) e API administrativa |
| `8770` | `0.0.0.0` por padrão, ou a interface de `lan.webBindAddress` (LAN + `adb reverse`) | **Painel Web do Celular** (`index.html`) + APIs do painel, em **HTTP puro**. Exige o token Bearer de 256 bits em `/api/*` **na LAN e também em loopback** (`127.0.0.1` via `adb reverse`); no USB o token chega ao app pelo extra `auth_token` da intent. Rotas administrativas (`/settings`, `PUT /api/settings`, `/api/update/*`, `/api/restart`) são bloqueadas com `403` em qualquer origem, e há rate limit (`429` por 5 min após 10 tokens inválidos em 60 s). Só sobe com `lan.webEnabled`. |
| `8766` | `0.0.0.0` (HTTPS LAN) | API TLS com certificado autoassinado fixado (pinning) e token. Só sobe com `lan.enabled`. |
| porta livre | `127.0.0.1` (TLS) | `UsbLink`: ponta do túnel USB para clientes nativos, com o mesmo certificado fixado. |

---

## 2. Caminhos Oficiais (`AppPaths.cs`)

- **macOS:**
  - Config: `~/Library/Application Support/NuvraDock/config.json`
  - Binário: `~/Library/Application Support/NuvraDock/app/NuvraDockAgent`
  - ADB automático: `~/Library/Application Support/NuvraDock/platform-tools/adb`
  - Log: `~/Library/Application Support/NuvraDock/agent.log`
  - LaunchAgent: `~/Library/LaunchAgents/com.nuvradock.agent.plist`
- **Linux:**
  - Config: `~/.config/NuvraDock/config.json`
  - Binário: `~/.local/share/NuvraDock/app/NuvraDockAgent`
  - ADB automático: `~/.local/share/NuvraDock/platform-tools/adb`
  - Log: `~/.local/share/NuvraDock/agent.log`
  - Systemd User: `~/.config/systemd/user/nuvradock.service`

---

## 3. Compilando do Código-Fonte (.NET 10 SDK)

```bash
git clone https://github.com/GermanoRoberto/phonedesk.git
cd phonedesk

# macOS Apple Silicon (M1/M2/M3/M4)
dotnet publish agent/NuvraDock.Agent/NuvraDock.Agent.csproj -f net10.0 -r osx-arm64 --self-contained -p:PublishSingleFile=true -c Release -o dist/osx-arm64

# macOS Intel / Hackintosh
dotnet publish agent/NuvraDock.Agent/NuvraDock.Agent.csproj -f net10.0 -r osx-x64 --self-contained -p:PublishSingleFile=true -c Release -o dist/osx-x64

# Linux x64
dotnet publish agent/NuvraDock.Agent/NuvraDock.Agent.csproj -f net10.0 -r linux-x64 --self-contained -p:PublishSingleFile=true -c Release -o dist/linux-x64

# Linux ARM64
dotnet publish agent/NuvraDock.Agent/NuvraDock.Agent.csproj -f net10.0 -r linux-arm64 --self-contained -p:PublishSingleFile=true -c Release -o dist/linux-arm64
```

O `settings.html` e os arquivos de `panel/` são embutidos automaticamente no executável no momento do `dotnet publish`. O `NuvraDock.apk` só é embutido se existir na raiz do repositório (`./NuvraDock.apk`) antes do publish; o workflow de release gera esse arquivo a partir de `android/`. Sem ele, o agente compila normalmente, mas não consegue instalar o app no celular sozinho.
