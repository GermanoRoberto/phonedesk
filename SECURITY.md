# Política de Segurança — Nuvra Dock

## Versões Suportadas

| Versão | Suportada |
| :--- | :---: |
| `1.0.x` | ✅ |

---

## Modelo de Segurança e Arquitetura de Rede

O **Nuvra Dock** opera **sem nuvem própria, sem conta e sem telemetria**. Todo o controle do computador (atalhos, mídia, volume, hardware e configuração) permanece na sua máquina e na sua rede local.

### Portas e Camadas de Proteção

| Componente | Endereço / Porta | Transporte & Autenticação | Escopo e Proteções |
| :--- | :--- | :--- | :--- |
| **Nuvra Dock Studio** | `127.0.0.1:8765` | HTTP (loopback apenas) | Escuta exclusivamente na máquina local. Valida o header `Host` contra *DNS rebinding* e exige `Origin` + `Sec-Fetch-*` de mesma origem contra CSRF. |
| **Túnel USB (`UsbLink`)** | Loopback via `adb reverse` | **HTTPS / TLS com certificate pinning** + chave de pareamento | Tráfego local sobre o cabo USB; o app Android valida o fingerprint do certificado do agente recebido via ADB. |
| **Wi-Fi & Tailscale (App Android)** | `8766` (configurável em `lan.port`) | **HTTPS / TLS com certificate pinning** + token Bearer secreto | Caminho recomendado para uso sem cabo (LAN ou Tailscale `100.64.0.0/10`). Pareamento via QR Code ou USB; exige token e valida o certificado do PC. |
| **Painel Web LAN (Browser / PWA)** | `0.0.0.0:8770` (configurável em `lan.webPort` e `lan.webBindAddress`) | **HTTP puro** + **token obrigatório por padrão (`webRequireToken: true`)** | Aceita apenas IPs privados (RFC1918, link-local, Tailscale `100.64.0.0/10` e IPv6 ULA) e bloqueia `/settings`. **Atenção:** como trafega em **HTTP puro**, o token pode ser lido por *sniffing* na mesma rede; para tráfego criptografado, use o túnel USB ou o modo Wi-Fi TLS (`8766`). Desativar `webRequireToken` é por conta e risco do usuário. Por padrão faz bind em `0.0.0.0` (incluindo interfaces virtuais como Tailscale, Docker e WSL); defina `lan.webBindAddress` para restringir a uma única interface. |
| **ADB Wi-Fi (`adb tcpip 5555`)** | `5555` no Android | TCP sem TLS (exige chave ADB autorizada) | **Desativado por padrão (`lan.adbWifiAuto: false`, opt-in).** No cabo USB o tráfego `adb reverse` fica restrito à conexão local; já o modo `adb tcpip 5555` mantém a porta de depuração aberta na rede local sem criptografia TLS. Só ative se entender esse trade-off, ou prefira o pareamento Wi-Fi TLS (`8766`). |
| **App Android (`com.nuvradock.app`)** | WebView Kiosk | Sandbox restrito | `allowFileAccess(false)`, `allowContentAccess(false)` e lista branca estrita de origens locais/pareadas. |

---

## Conexões Externas (O que sai da máquina)

O Nuvra Dock não envia dados de telemetria nem depende de servidor próprio, mas realiza requisições de saída para os seguintes serviços quando usados:

| Funcionalidade | Destino | Quando ocorre |
| :--- | :--- | :--- |
| **Clima e alertas** | `api.met.no` (MET Norway / Yr.no), `api.open-meteo.com` (fallback `wttr.in`) | Periódico (padrão: a cada 15 min) com cidade/coordenadas configuradas. |
| **Agenda e Feeds RSS** | URLs `.ics` e RSS configuradas pelo usuário | Apenas se você cadastrar calendários ou feeds. |
| **Verificação de atualizações** | `api.github.com` / `github.com` (`GermanoRoberto/phonedesk`) | Checagem de nova release e download quando você opta por atualizar. |
| **Bootstrap de ADB (opcional)** | `dl.google.com` (`platform-tools` oficial do Google) | Apenas uma vez, se o `adb` ainda não estiver instalado na máquina. |

---

## Verificação de Releases

Cada release em [GitHub Releases](https://github.com/GermanoRoberto/phonedesk/releases/latest) acompanha o arquivo `SHA256SUMS-*.txt` para conferir a integridade dos binários baixados:

- **Windows (PowerShell):** `Get-FileHash .\NuvraDockAgent-*-win-x64.zip -Algorithm SHA256`
- **macOS:** `shasum -a 256 NuvraDockAgent-*.tar.gz`
- **Linux:** `sha256sum NuvraDockAgent-*.tar.gz`

> **Limitação conhecida:** publicar `SHA256SUMS-*.txt` na mesma página de Releases protege contra downloads corrompidos, mas não substitui assinatura criptográfica independente contra comprometimento de conta/release. Assinatura via `minisign` / GitHub Actions Build Attestations está no roadmap para releases assinadas via CI.

---

## Como Reportar Vulnerabilidades

Não abra issues públicas para falhas de segurança.

- **Canal preferencial:** utilize a aba **Security › Report a vulnerability** (*Private Vulnerability Reporting*) do repositório no GitHub, descrevendo passos de reprodução, versão afetada e impacto estimado.
- **Prazo de resposta:** confirmação inicial em até **72 horas**; correções críticas são priorizadas conforme a severidade e coordenadas antes da divulgação pública.

### Fora de Escopo

Os seguintes cenários estão fora do modelo de ameaça do Nuvra Dock:
- Atacante com acesso físico ao smartphone Android já desbloqueado ou com execução de código na própria máquina desktop.
- Ambientes em que o usuário desativou explicitamente `lan.webRequireToken` na porta `8770` ou ativou `lan.adbWifiAuto` (`adb tcpip 5555`) em redes públicas ou não confiáveis.
- Ataques de engenharia social ou instalação de binários obtidos fora das releases oficiais do repositório.
