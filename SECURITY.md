# Política de Segurança do Nuvra Dock

## Versões Suportadas

| Versão | Suportada |
| :--- | :---: |
| `1.0.x` | ✅ |

---

## Modelo de Segurança e Arquitetura de Rede

O **Nuvra Dock** funciona **sem nuvem própria, sem conta e sem telemetria**. Todo o controle do computador (atalhos, mídia, volume, hardware e configuração) permanece na sua máquina e na sua rede local.

### Portas, Transporte e Proteções Reais no Código

| Componente | Endereço / Porta | Transporte e Autenticação | Comportamento real implementado |
| :--- | :--- | :--- | :--- |
| **Nuvra Dock Studio** | `127.0.0.1:8765` | HTTP (somente loopback) + **chave do Studio** | Faz bind exclusivamente em `127.0.0.1`. Valida header `Host` contra DNS rebinding e recusa `Origin` / `Sec-Fetch-*` de outro site contra CSRF. Toda requisição precisa da chave aleatória de 256 bits em `<ConfigDir>/studio.key` (`0600` no Unix, ACL do perfil no Windows), levada por cookie `HttpOnly; SameSite=Strict` ou pelo header `X-NuvraDock-Studio`; a bandeja, a barra de menus e uma segunda execução abrem o Studio por um código de uso único (2 min), então a chave não aparece em URL nem em linha de comando. No Linux e no Windows o agente também identifica a conta do SO dona da conexão loopback e recusa outras contas. Exceção: os hooks de agentes de código (`/api/hooks/*/permission`) não exigem a chave, só a mesma conta. |
| **Painel Web / App Android (`8770`)** | `0.0.0.0:8770` (configurável em `lan.webPort` e `lan.webBindAddress`) | **HTTP puro** + **token Bearer de 256 bits obrigatório por padrão (`webRequireToken: true`)** | Aceita apenas IPs privados (loopback, RFC1918, link-local, Tailscale `100.64.0.0/10` e IPv6 ULA). Bloqueia `/settings`, `PUT /api/settings`, `/api/update/*` e `/api/restart` tanto na LAN quanto em loopback (`adb reverse`). Aplica rate limit por IP (`AuthRateLimiter`: HTTP `429` por 5 minutos após 10 falhas em 60 s), sem bloquear requisições que apresentem token válido (evita DoS em loopback). **Aviso:** a porta `8770` trafega em **HTTP puro**; na rede local, o token pode ser interceptado por sniffing. Desativar `webRequireToken` é por conta e risco do usuário. Por padrão faz bind em `0.0.0.0` (incluindo interfaces virtuais como Tailscale, Docker e WSL); use `lan.webBindAddress` para restringir a uma interface específica. |
| **App Android (`com.nuvradock.app`)** | USB (`127.0.0.1:8770` via `adb reverse`) e fallback LAN (`http://<ip>:8770`) | HTTP sobre túnel USB local (cabo) ou HTTP na LAN com token | WebView endurecido com `allowFileAccess(false)`, `allowContentAccess(false)`, `android:allowBackup="false"`, `network_security_config.xml` (trust anchors apenas do sistema) e validação estrita de origens em `isTrustedPanelUrl` (`127.0.0.1`, `localhost`, `10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`, `100.64.0.0/10` e mDNS `*.local` de rótulo único). No USB, o agente entrega o token pelo extra `auth_token` de uma intent para a entrada `.PairEntry`, protegida por `android.permission.DUMP` (só o `adb shell` consegue abri-la); a `MainActivity` exportada ignora `url` e `auth_token` vindos de outros apps. O app só envia o token (header e bridge `getAuthToken`) para `127.0.0.1:8770` ou para o host LAN entregue no pareamento, e só depois que o agente prova que já conhece o token (`GET /api/phonedesk/hello`: HMAC-SHA256 do token sobre um nonce do app e o canal `usb`/`lan`). Dentro do app o painel não grava o token em `localStorage`. **Nota honesta:** o app WebView `com.nuvradock.app` usa HTTP sobre `adb reverse` no cabo USB e HTTP `8770` na LAN (com `cleartextTrafficPermitted="true"` para permitir IPs privados da LAN, pois `network_security_config` não suporta faixas CIDR). |
| **Listener TLS Wi-Fi (`8766`) e `UsbLink`** | `0.0.0.0:8766` (configurável em `lan.port`) e porta loopback efêmera | **HTTPS / TLS (ECDSA P-256 autoassinado com certificate pinning)** + token Bearer de 256 bits | Disponível no agente para clientes nativos compatíveis (chave privada em `<ConfigDir>/lan-cert.pfx` com permissão `0600` no Unix e ACL do perfil no Windows; `config.json` e `.bak` também usam `0600` no Unix). Possui rate limit `429` por IP contra tentativas de token inválido. O `UsbLink` no agente atende o protocolo de provider do cliente nativo legado (`net.oxog.phonebox.deskpanel`); o app atual `com.nuvradock.app` usa a porta `8770`. |
| **ADB Wi-Fi (`adb tcpip 5555`)** | Porta `5555` no Android | TCP sem TLS (exige chave ADB autorizada) | **Desativado por padrão (`lan.adbWifiAuto: false`, opt-in).** No cabo USB, o tráfego `adb reverse` fica restrito ao cabo; já o modo `adb tcpip 5555` passa pela rede local sem TLS. Só habilite se aceitar esse risco em rede confiável. |
| **Stream Deck (`/api/run/{id}`)** | Rotas autenticadas | Whitelist por ID cadastrado | O celular envia apenas o `id` do atalho cadastrado em `config.json`, nunca comandos arbitrários. `/api/action` aceita apenas `lock` ou abertura de 3 URLs locais fixas do Studio. |

### Limitação conhecida: `?token=` na URL de pareamento LAN

No acesso via navegador/QR Code na porta `8770`, o link inicial ainda carrega `?token=<segredo>` na query string (o `index.html` grava o token em `localStorage`, limpa a URL imediatamente com `history.replaceState` e envia `Authorization: Bearer` nos `fetch`). No pareamento USB do `com.nuvradock.app`, o token já é passado pelo extra `auth_token` da intent, sem aparecer na URL.

**Plano para release futura:** substituir `?token=` na URL de pareamento LAN por um código de pareamento de uso único trocado via `POST` por um cookie de sessão `HttpOnly; SameSite=Lax`, eliminando o segredo da URL e do `localStorage` e cobrindo também requisições de imagem (`<img>`/CSS) sem token em query string.

---

## Conexões Externas (O que sai da máquina)

O Nuvra Dock não usa nuvem própria nem envia telemetria. Abaixo estão todas as conexões externas que o agente pode fazer:

### Recursos padrão
| Funcionalidade | Destino | O que envia / Credencial | Quando ocorre |
| :--- | :--- | :--- | :--- |
| **Clima e alertas** | `api.met.no`, `api.open-meteo.com`, `geocoding-api.open-meteo.com` (fallback `wttr.in`) | Cidade/coordenadas configuradas e `User-Agent`; sem credencial. | Periódico (padrão: a cada 15 min). |
| **Verificação de atualizações** | `github.com`, `api.github.com` (`GermanoRoberto/phonedesk`) | Checagem de release e download de `SHA256SUMS`/binários (`User-Agent: NuvraDock/<versão>`). Anônimo por padrão; se houver token GitHub configurado pelo usuário, envia `Bearer` apenas para `api.github.com`. | Checagem periódica e download sob demanda. |
| **Bootstrap de ADB (opcional)** | `dl.google.com` (`platform-tools_r37.0.3-{win,darwin,linux}.zip`) | Download HTTPS único; sem credencial. Verificado contra SHA-256 pinado (calculado em 2026-12-02 após conferir o SHA-1 no `repository2-3.xml` do Google); aborta em qualquer divergência. | Apenas se `adb` não estiver instalado na máquina. |

### Integrações opt-in (desativadas até você configurar/ativar)
| Integração | Destino | O que envia e qual credencial usa |
| :--- | :--- | :--- |
| **Monitor de cotas de IA (`QuotaMonitor`)** | `api.anthropic.com/api/oauth/usage` | **Desativado por padrão (`codexBar.enabled: false`).** Ao ativar, lê somente leitura o token OAuth em `~/.claude/.credentials.json` (ou Keychain no macOS) e envia `GET` com `Authorization: Bearer` para consultar percentual de cota (não envia código nem prompts). |
| **Agenda e Feeds RSS** | URLs `.ics` e RSS cadastradas pelo usuário (fallbacks `rss.uol.com.br` / `g1.globo.com`) | Requisições GET para baixar eventos/notícias configurados. |
| **Discord** | `discord.com/api/oauth2/token`, `cdn.discordapp.com` | Troca OAuth2 usando `ClientId` e `ClientSecret` do usuário + download de avatares/ícones. |
| **Spotify** | `accounts.spotify.com`, `api.spotify.com/v1/*`, `i.scdn.co` | OAuth2 + comandos/estado usando `ClientId` do usuário e `Authorization: Bearer <access_token>` (salvo com `0600` no Unix). |
| **Steam** | `api.steampowered.com` | Consultas de perfil/amigos/status usando `SteamID64` e Steam Web API Key do usuário (`key=` na query, padrão da Steam). |
| **Letras / Rádio / scrcpy (widgets opcionais)** | `lrclib.net`, `opml.radiotime.com`, `de1.api.radio-browser.info`, `github.com/Genymobile/scrcpy` | Somente se os respectivos widgets ou o microfone do celular forem ativados. |

---

## Verificação de Autenticidade das Releases

Cada release em [GitHub Releases](https://github.com/GermanoRoberto/phonedesk/releases/latest) acompanha `SHA256SUMS-*.txt`. Os instaladores `install.ps1` e `install.sh` validam o SHA-256 obrigatoriamente e abortam com código de erro se o arquivo de hashes estiver ausente ou divergir. Para verificação manual:

- **Windows (PowerShell):** `Get-FileHash .\NuvraDockAgent-*-win-x64.zip -Algorithm SHA256`
- **macOS:** `shasum -a 256 NuvraDockAgent-*.tar.gz`
- **Linux:** `sha256sum NuvraDockAgent-*.tar.gz`

> **Limitação conhecida:** publicar `SHA256SUMS-*.txt` na mesma página de Releases protege contra downloads corrompidos, mas não contra comprometimento da própria conta/release no GitHub. Assinatura criptográfica independente (`minisign` ou GitHub Actions Build Attestations) está planejada para releases futuras via CI.

---

## Como Reportar Vulnerabilidades

Não abra issues públicas para vulnerabilidades sensíveis.

- **Canal privado:** utilize **Security › Report a vulnerability** (*Private Vulnerability Reporting*) neste repositório do GitHub, incluindo versão afetada, passos de reprodução e impacto estimado.
- **Prazo de resposta:** confirmação inicial em até **7 dias**, com coordenação da correção antes da divulgação pública.

### Escopo

- **Dentro de escopo:** escalação de privilégio de rede/celular para o PC, bypass de autenticação ou de whitelist de rotas, execução arbitrária de comandos via API, vazamento de credenciais locais e falhas de validação de integridade nos instaladores/updater.
- **Fora de escopo:** atacante com acesso físico ao smartphone desbloqueado ou já com execução local de código no PC; uso com `lan.webRequireToken: false` ou `lan.adbWifiAuto: true` em redes públicas/não confiáveis; binários obtidos fora das releases oficiais.
