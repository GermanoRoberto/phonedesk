# Changelog

Todas as mudanças notáveis do **Nuvra Dock** serão documentadas neste arquivo.

---

## [Não lançado]

### Segurança
- **APK assinado com chave de release privada:** o `release.yml` deixou de assinar o `NuvraDock.apk` com o `android/app/debug.keystore` commitado (senha pública `android`), que permitia a qualquer pessoa gerar APKs com a mesma assinatura. A chave agora vem dos secrets `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS` e `ANDROID_KEY_PASSWORD`, e o `debug.keystore` foi removido do repositório. Veja `docs/ANDROID_SIGNING.md`.

### Atenção ao atualizar
- **Reinstalação única do app Android:** como a assinatura mudou, quem instalou o APK manualmente precisa desinstalar o Nuvra Dock do celular antes de instalar esta versão. Pelo cabo USB o agente faz isso sozinho.

---

## [1.0.7]

### Segurança
- **Bloqueio de rotas administrativas e token obrigatório em loopback na porta `8770` (afeta versões `1.0.1` a `1.0.6`; recomenda-se atualizar):** corrigida a falha presente desde a introdução do `adb reverse tcp:8770` na `1.0.1`, em que conexões em loopback na porta `8770` podiam chamar `PUT /api/settings` e demais rotas administrativas sem restrição. A porta `8770` agora aplica `Lan.AllowedOverLanWeb` (bloqueando `/api/settings`, `/api/update/*` e `/api/restart` com `403`) e exige o token Bearer de 256 bits também em loopback, entregue ao app Android via extra `auth_token` da intent (`am start`).
- **Validação obrigatória de SHA-256 nos instaladores e no `UpdateService`:** removido o `catch` permissivo no `install.ps1`, o fallback silencioso no `install.sh` e alterado `requireSums = true` como padrão em `UpdateService.VerifiedDownloadAsync`. Qualquer falha ao baixar `SHA256SUMS-*.txt`, entrada ausente ou hash divergente aborta a operação.
- **ADB `platform-tools` pinado com SHA-256:** `AdbReverse.cs`, `install.ps1` e `install.sh` agora baixam a versão fixa `platform-tools_r37.0.3` validada por SHA-256 (pinado por hash calculado em 2026-12-02, com SHA-1 conferido no `repository2-3.xml` do Google), abortando em qualquer divergência.
- **Rate limit contra força bruta (`AuthRateLimiter`):** bloqueio HTTP `429` por 5 minutos após 10 falhas de token em 60 s por IP nas portas `8766` e `8770`, permitindo a passagem de requisições com token válido durante o bloqueio para evitar DoS em loopback (`adb reverse`).
- **Privacidade e padrões opt-in:** `lan.adbWifiAuto` (`adb tcpip 5555`) e `codexBar.enabled` (`QuotaMonitor`, que lê `~/.claude/.credentials.json` e consulta `api.anthropic.com/api/oauth/usage`) passam a vir **desativados por padrão**, com aviso explícito no Studio. Adicionada opção `lan.webBindAddress` para restringir o bind da porta `8770` a uma única interface.
- **XSS, CSP e endurecimento do app Android (`com.nuvradock.app`):** substituído `al.innerHTML` por `textContent` no alerta de clima (`index.html`/`panel/index.html`); adicionados headers `Content-Security-Policy` (`frame-src`, `object-src`, `base-uri`, `frame-ancestors`) e `X-Content-Type-Options: nosniff` nas páginas HTML do agente; `android:allowBackup="false"`, `network_security_config.xml` limitando as CAs confiáveis às do sistema (o tráfego cleartext continua permitido pelo SO para suportar IPs privados na LAN), validação de origem confiável dentro de `NuvraDockNative.getAuthToken()` e restrição exata de faixas de IP em `isTrustedPanelUrl` (`127.0.0.1`, `10/8`, `172.16/12`, `192.168/16`, `100.64/10` e `*.local` de rótulo único).

### Atenção ao atualizar
- **Novos padrões em `config.json` existente:** ao atualizar a partir de `1.0.6` ou anterior, um `config.json` que não contenha os campos `lan.adbWifiAuto` nem `codexBar.enabled` assume automaticamente os novos padrões seguros (`false` para ambos).
- **Como reativar se você usava esses recursos:**
  - **ADB Wi-Fi automático (`adb tcpip 5555`):** no Studio (`http://127.0.0.1:8765/`), vá em **Geral › Wi-Fi & Tailscale** e ative *Provisionar `adb tcpip 5555` ao conectar USB* (ou defina `"adbWifiAuto": true` em `lan` no `config.json`).
  - **Monitoramento de cotas de IA (`QuotaMonitor`):** no Studio, vá em **Geral** e ative *Ativar monitoramento de cotas de IA* (ou defina `"enabled": true` em `codexBar` no `config.json`).

### Novidades & Melhorias
- **Desinstalação oficial nas 3 plataformas:** `NuvraDockAgent --uninstall [--purge]`, `install.ps1 -Uninstall [-Purge]` e `install.sh --uninstall [--purge]`, com trava de segurança contra caminhos vazios ou fora das pastas oficiais do Nuvra Dock.
- **Documentação alinhada ao código:** `README.md`, `README.en.md` e `SECURITY.md` atualizados com o comportamento real de cada porta/protocolo, lista completa de conexões externas e integrações opt-in, e registro da limitação conhecida do `?token=` na URL LAN.

---

## [1.0.6]

### Novidades & Melhorias
- **Clima reconciliado (`MET.NO + Open-Meteo`):** consulta paralela ao MET Norway (Yr.no) + Open-Meteo, filtrando ruído numérico de chuvisco (`< 0.15 mm`), exibindo velocidade real do vento (`wind_speed_10m` em vez de rajadas) e removendo falsos alertas de tempestade severa.
- **Papel de parede com redução de zoom (`50%` a `250%`) e enquadramento:** suporte a zoom-out abaixo de `100%` e seletor `Preencher tela (Cover)` / `Inteiro sem corte (Contain)` sincronizado na miniatura do Studio e no celular.
- **Auto-update blindado:** agente instalado prioriza `www/index.html` embutido, limpa arquivos web/APK órfãos na atualização, sobrescreve conflito/downgrade no Android (`versionCode` crescente) e sincroniza todos os 24 temas, 8 relógios e 4 layouts em `General › Display`.

---

## [1.0.5]

### Novidades & Melhorias
- **Temas, Relógios Modulares & Papel de Parede na Home:**
  - Adicionados 16 novos temas prontos no **Nuvra Dock Studio** (total de 24 presets).
  - Novos estilos de relógio (**Empilhado Vertical**, **Editorial Clássico** e **Matriz LED**) e novos layouts da Tela Inicial (**Minimalista Canto** e **Painel Glass**).
  - Correção do artefato de interseção no relógio **Vazado Duo Outline** usando `paint-order: stroke fill`.
  - Papel de parede exclusivo da Tela Inicial com controles ao vivo de **Posição Horizontal/Vertical**, **Zoom**, **Escurecer** e **Desfoque** direto abaixo da pré-visualização.
- **Clima Simplificado, Mais Fiel & Alerta Legível:**
  - Exibição limpa (`Cidade • Condição`) e layout Centralizado com clima no canto superior esquerdo e alerta logo abaixo em pílula translúcida de alto contraste.
  - Fallback automático de clima no `WeatherService` (Open-Meteo `Auto` → `icon_seamless` → consulta leve → `wttr.in`) e nova tentativa automática em `12s` no painel.
- **Documentação, Segurança & Release Multiplataforma:**
  - `README.md` bilíngue (`Português` / `English`), `CHANGELOG.md` dedicado, instruções de verificação `SHA-256`, aviso de segurança sobre ADB Wi-Fi e workflow automático de release para Windows, macOS e Linux.

---

## [1.0.4]

### Novidades
- **Instalação 100% Plug-and-Play (Windows, macOS & Linux):**
  - `NuvraDock.apk` agora vai embutido dentro do próprio executável `NuvraDockAgent` e também incluso nos pacotes `.zip` / `.tar.gz`.
  - **Auto-instalação do ADB (`Android Platform Tools`) oficial do Google:** se a máquina não tiver `adb`, o agente baixa e configura automaticamente em segundo plano.
  - Novos instaladores oficiais de 1 comando: `install.ps1` (Windows) e `install.sh` (macOS & Linux), com validação SHA-256 e inicialização automática.
  - Aviso claro no Studio quando o celular estiver aguardando toque em *"Permitir depuração USB"* (`unauthorized`).
- **Relógios Modulares Corrigidos & Alinhados na Home:**
  - Estilos de relógio (**Padrão**, **Placas Flip**, **Vazado Outline**, **Branco Puro**, **Analógico Suíço com segundos**) e layouts (**Com Agenda & Clima** e **Centralizado**) com posicionamento limpo e respeitando 100% as cores do tema ativo.
  - Seletor rápido de relógio e layout direto na aba **Temas** com pré-visualização ao vivo.
- **StandBy Puro com Brilho Real (Online & Sem Computador):**
  - Slider **Brilho do StandBy Puro** (`1%` a `100%`) comandando o brilho real no Android e a opacidade visual, salvo em `localStorage` para funcionar mesmo com o computador desligado.
  - Curva solar noturna opcional usando o brilho escolhido como teto diurno.
- **Wi-Fi Direto & Fallback Automático Pós-Reboot:**
  - Link direto e QR Code com token de autenticação prontos no Studio (`Geral › Wi-Fi`).
  - O app Android (`com.nuvradock.app` v1.0.4) salva automaticamente o fallback Wi-Fi na primeira conexão USB e reconecta pela rede mesmo após reiniciar o aparelho.
